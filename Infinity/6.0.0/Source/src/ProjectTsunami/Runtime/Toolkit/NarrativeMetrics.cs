// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Game.Character;
using Game.Character.Advancement;
using InXile;
using InXile.Combat;
using UnityEngine;
using Role = CompanionNames.Companions;

using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using inXile.UI.TTON;
using inXile.UI.ObjectWheel;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // Aggregate only. This diagnostics switch is off by default and resets at the menu.
        private static readonly NarrativeSeries responseMs = new NarrativeSeries();
        private static readonly NarrativeSeries frameMs = new NarrativeSeries();
        private static int storyTiming, storyStarts, storyResponses, storyDrops, storyRepeats, storyCrisis;
        private static bool storyMoved, storyListening;
        private static long storyBegin, storyFrame;
        private static int storyFrameId;
        private static FlowChartPlayer storyTarget;
        private static Player storyCampaign;
        private static bool storyMenuIdle;
        private static readonly Dictionary<Role,int> xpBefore = new Dictionary<Role,int>();
        private static readonly Dictionary<Role,int> xpGains = new Dictionary<Role,int>();
        private static readonly Dictionary<Role,int> xpAtRecall = new Dictionary<Role,int>();
        private static readonly HashSet<Role> deaths = new HashSet<Role>();

        private static Role PartyRole(PC pc)
        {
            var member = pc == null ? null : pc.GetComponent<CompanionInstanceID>();
            return member != null && !pc.IsReflection && member.Guid != Guid.Empty ? member.Companion : Role.Invalid;
        }

        private static void StoryAward(EventInfo_XPGained info)
        {
            try
            {
                if (storyTiming == 0 || info == null || info.Target == null || info.Count <= 0 || GameState.IsLoading) return;
                var role = PartyRole(info.Target);
                if (role == Role.Invalid || info.IsXPFromAutoAdvancement) return;
                int amount;
                xpGains.TryGetValue(role,out amount);
                xpGains[role] = checked(amount+info.Count);
            }
            catch (Exception) { storyFault++; }
        }
        private static void StoryDepart(EventInfo_PartyMemberRemoving info)
        {
            try
            {
                if (storyTiming == 0 || info == null || GameState.IsLoading) return;
                var role = PartyRole(info.pc);
                if (role == Role.Invalid) return;
                xpBefore[role] = info.pc.UnspentXP;
                xpAtRecall.Remove(role);
            }
            catch (Exception) { storyFault++; }
        }
        private static void StoryRecall(EventInfo_PartyMemberAdded info)
        {
            try
            {
                if (storyTiming == 0 || info == null || GameState.IsLoading) return;
                var role = PartyRole(info.pc);
                if (role != Role.Invalid && xpBefore.ContainsKey(role)) xpAtRecall[role] = info.pc.UnspentXP;
            }
            catch (Exception) { storyFault++; }
        }
        private static void StoryDeath(EventInfo_MobDead info)
        {
            try
            {
                if (storyTiming == 0 || info == null || GameState.IsLoading) return;
                Role role = PartyRole(info.mobDead as PC);
                if (role != Role.Invalid) deaths.Add(role);
            }
            catch (Exception) { storyFault++; }
        }
        private static void ListenStory(bool enable)
        {
            if (enable && !storyListening)
            {
                storyListening = true;
                Canvas.willRenderCanvases += StoryCanvas;
                EventInfoBase<EventInfo_XPGained>.Subscribe(StoryAward);
                EventInfoBase<EventInfo_PartyMemberRemoving>.Subscribe(StoryDepart);
                EventInfoBase<EventInfo_PartyMemberAdded>.Subscribe(StoryRecall);
                EventInfoBase<EventInfo_MobDead>.Subscribe(StoryDeath);
            }
            else if (!enable && storyListening)
            {
                Canvas.willRenderCanvases -= StoryCanvas;
                EventInfoBase<EventInfo_XPGained>.Unsubscribe(StoryAward);
                EventInfoBase<EventInfo_PartyMemberRemoving>.Unsubscribe(StoryDepart);
                EventInfoBase<EventInfo_PartyMemberAdded>.Unsubscribe(StoryRecall);
                EventInfoBase<EventInfo_MobDead>.Unsubscribe(StoryDeath);
                storyListening = false;
            }
        }

        private static void ClearSamples()
        {
            meterStart17=Time.realtimeSinceStartup;meterSeconds17=0;
            frameMs.Reset();
            responseMs.Reset();
            storyStarts = storyResponses = storyDrops = storyRepeats = storyCrisis = 0;
            storyFrame = storyBegin = 0;
            storyTarget = null;
            storyMoved = false;
            if(storyMeter==null){
                xpBefore.Clear();xpGains.Clear();xpAtRecall.Clear();deaths.Clear();
            }
        }

        private static bool StoryMeter(bool enable)
        {
            if (!enable)
            {
                if(storyTiming!=0)meterSeconds17=Time.realtimeSinceStartup-meterStart17;
                storyTiming = 0;
                DropPending();
                storyFrame = 0;
                ListenStory(false);
                StoryRemove(ref storyMeter);
                return storyMeter == null;
            }
            if (storyMeter != null || storyText == null || storyPrinter == null) return false;
            try
            {
                storyMeter = new Harmony("org.jecs.projecttsunami.story.meter");
                if (!StoryHook(storyMeter,typeof(ConversationWindow),"MoveConversationToNode","StoryInput",null,typeof(FlowChartNode))
                    || !StoryHook(storyMeter,typeof(ConversationWindow),"NotifyMovedToNode",null,"StoryAdvanced",typeof(FlowChartNode)))
                    throw new MissingMethodException();
                ListenStory(true);
                ClearSamples();
                storyTiming = 1;
                return true;
            }
            catch (Exception) { storyFault++; StoryMeter(false); return false; }
        }

        private static void DropPending()
        {
            if (storyTarget != null) storyDrops++;
            storyTarget = null;
            storyMoved = false;
            storyBegin = 0;
        }

        private static void StoryInput(ConversationWindow __instance, FlowChartNode __0)
        {
            if (storyTiming == 0 || !(__0 is PlayerResponseNode)) return;
            try
            {
                if (__instance == null || __instance != ConversationWindow.CurrentWindow ||
                    __instance.CurrentFlowChartPlayer == null || GameState.IsLoading) return;
                if (storyTarget != null) { storyRepeats++; DropPending(); }
                storyTarget = __instance.CurrentFlowChartPlayer;
                storyBegin = Stopwatch.GetTimestamp();
                storyStarts++;
                if (CombatState.IsInCombatIncludingStartupAndShutdown()) storyCrisis++;
            }
            catch (Exception) { DropPending(); storyFault++; }
        }

        private static void StoryAdvanced(ConversationWindow __instance, FlowChartNode __0)
        {
            if (storyTiming == 0 || storyTarget == null) return;
            try
            {
                if (__instance == null || !ReferenceEquals(__instance.CurrentFlowChartPlayer,storyTarget)) return;
                if (__0 is PlayerResponseNode) storyResponses++;
                else if (__0 is DialogueNode) storyMoved = true;
            }
            catch (Exception) { DropPending(); storyFault++; }
        }

        private static double ElapsedStory(long start,long stop) { return 1000.0 * (stop-start)/Stopwatch.Frequency; }

        private static void StoryCanvas()
        {
            if (storyTiming == 0 || !storyMoved || storyTarget == null) return;
            try
            {
                var window = ConversationWindow.CurrentWindow;
                if (window == null || !window.isActiveAndEnabled || !window.Active ||
                    !ReferenceEquals(storyTarget,window.CurrentFlowChartPlayer)) return;
                var wheel = storyText.GetValue(window) as StringWheel;
                var printer = storyPrinter.GetValue(window) as ConversationNodePrinter;
                if (wheel == null || wheel.IsAnimating || printer == null ||
                    (!window.AbleToContinue && !printer.HasResponses)) return;
                responseMs.Add(ElapsedStory(storyBegin,Stopwatch.GetTimestamp()));
                storyTarget = null;
                storyBegin = 0;
                storyMoved = false;
            }
            catch (Exception) { DropPending(); storyFault++; }
        }

        internal static string NarrativeReport()
        {
            return "choices=" + N(storyStarts) + " executed=" + N(storyResponses) + " crisis=" + N(storyCrisis)
                + " dropped=" + N(storyDrops) + " overlap=" + N(storyRepeats) + " faults=" + N(storyFault)
                + " ready " + responseMs.Summary() + " frames " + frameMs.Summary();
        }

        internal static void NarrativeTick(bool overlayOpen)
        {
            try
            {
                if (GameState.ApplicationQuitting) { NarrativeShutdown(); return; }
                if (storyMenuIdle && GameState.s_playerCharacter == null && storyTiming == 0 && storyRules == null) return;
                storyMenuIdle = false;
                if (GameState.IsLoading || GameState.s_playerCharacter == null || storyCampaign != GameState.s_playerCharacter)
                {
                    if (!ReferenceEquals(storyCampaign, GameState.s_playerCharacter)) {
                        xpBefore.Clear(); xpGains.Clear(); xpAtRecall.Clear(); deaths.Clear();
                    }
                    if (storySkillMode != 0 || storyRules != null) StorySetRule(0);
                    StoryClear();
                    DropPending();
                    ForgetStoryCopy();
                    storyFrame = 0;
                    storyActor = null;
                    storyCampaign = GameState.s_playerCharacter;
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TormentMenu")
                    {
                        if (storyTiming != 0) StoryMeter(false);
                        storyHints = storySpoilers = storyFavoritesOnly = 0;
                        storyMenuIdle = true;
                        ClearSamples();
                    }
                    return;
                }
                if (storyPlayer != null && (ConversationWindow.CurrentWindow == null ||
                    !ReferenceEquals(storyPlayer,ConversationWindow.CurrentWindow.CurrentFlowChartPlayer) ||
                    changedAtNode != storyPlayer.CurrentNodeID)) StoryClear();
                if (storyTiming == 0) return;
                var window = ConversationWindow.CurrentWindow;
                long now = Stopwatch.GetTimestamp();
                if (storyTarget != null && (window == null || !ReferenceEquals(window.CurrentFlowChartPlayer,storyTarget) ||
                    ElapsedStory(storyBegin,now) > 30000)) DropPending();
                if (overlayOpen || window == null || !window.isActiveAndEnabled || !window.Active)
                {
                    storyFrame = 0;
                    if (overlayOpen) DropPending();
                    return;
                }
                int current = Time.frameCount;
                if (current == storyFrameId) return;
                if (storyFrame > 0 && current == storyFrameId+1) frameMs.Add(ElapsedStory(storyFrame,now));
                storyFrame = now;
                storyFrameId = current;
            }
            catch (Exception) { storyFault++; NarrativeShutdown(); }
        }

        internal static void NarrativeShutdown()
        {
            StorySetRule(0);
            StoryMeter(false);
            StoryClear();
            ClearSamples();
            ForgetStoryCopy();
            storySkillMode = storyHints = storySpoilers = storyFavoritesOnly = 0;
            storyActor = storyCampaign = null;
            storySession = Guid.Empty;
            storySettings = null;
        }

        private void StoryDiagnostics()
        {
            if(!history17){
            See("Observation window", (storyTiming==0?"Stopped · "+meterSeconds17.ToString("0.0")+" s":"Running · "+(Time.realtimeSinceStartup-meterStart17).ToString("0.0")+" s")+
                " · milliseconds · starts / replies / dropped / overlapping. Interrupted or overlapping replies can leave incomplete samples.");
            int prior = storyTiming;
            Edit(T("nMeter"),T("nMetricHint"),prior,0,1,1-prior,"nMetricHint",
                delegate { return prior == storyTiming; },
                delegate(int requested) { return StoryMeter(requested != 0) ? N(requested) : null; });
            See(T("nResponse"),responseMs.Summary());
            See(T("nFrames"),frameMs.Summary());
            See(T("nCounts"),N(storyStarts) + " / " + N(storyResponses) + " / " + N(storyDrops) + " / " + N(storyRepeats)
                + " · " + T("nFault") + " " + N(storyFault));
            return;}
            See("Party history","Deaths and reserve XP are observed while measurement is enabled. An absence is unconfirmed. Reserve, observed death and quest failure are independent. Use a separate earlier save for recovery.");
            See(T("nRecovery"),T("nDeathGuard"));
            var present = new HashSet<Role>(party.CurrentCompanionNames);
            var stored = new HashSet<Role>(party.StoredCompanions);
            foreach (Role role in Enum.GetValues(typeof(Role)))
            {
                if (role == Role.Invalid || role.ToString().EndsWith("_Reflection",StringComparison.Ordinal)) continue;
                bool here = present.Contains(role), away = stored.Contains(role);
                string state = here && away ? T("unknown") : here ? T("active") : away ? T("nStored") : T("nUnobserved");
                string detail = deaths.Contains(role) ? T("nDead") : T("nNative");
                if (xpGains.ContainsKey(role)) detail += " · XP +" + N(xpGains[role]);
                if (xpBefore.ContainsKey(role)) detail += " · " + T("xp") + " " + N(xpBefore[role]) + " → "
                    + (xpAtRecall.ContainsKey(role) ? N(xpAtRecall[role]) : "—");
                See(role + " · " + state,detail);
            }
            if (QuestManager.Instance == null || !QuestManager.IsInitialized) return;
            var complete = QuestManager.Instance.GetCompletedQuestList();
            if (complete == null) return;
            foreach (Quest quest in complete)
                if (quest != null && (quest.IsFailure() || quest.IsQuestFailed()))
                    See(Clean(quest.GetJournalTitle()),T("failed") + " · " + T("nUnobserved"));
        }
    }
}
