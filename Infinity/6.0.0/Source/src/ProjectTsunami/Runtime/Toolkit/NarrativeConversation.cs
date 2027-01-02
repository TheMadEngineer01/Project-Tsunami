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
using inXile.UI;
using inXile.UI.TTON;
using inXile.UI.ObjectWheel;
using Stopwatch = System.Diagnostics.Stopwatch;
using SkillType = CharacterStats.SkillType;
using SkillValue = CharacterStats.SkillValue;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // E05–E08. Only the result of an already evaluated, single positive player skill
        // predicate can change. Native persistence, speaker checks and every other script run as usual.
        // Never invoke game conditionals, selection methods or scripts in the inspector.
        private static Harmony storyRules, storyMeter;
        private static int storySkillMode, storyHints, storySpoilers;
        private static Player storyActor;
        private static Guid storySession;
        private static int storyFault;
        private static readonly FieldInfo storyPrinter = typeof(ConversationWindow).GetField("_nodePrinter",BindingFlags.NonPublic|BindingFlags.Instance);
        private static readonly FieldInfo storyText = typeof(ConversationWindow).GetField("mainText",BindingFlags.NonPublic|BindingFlags.Instance);
        private static readonly HashSet<FlowChartNode> changedResponses = new HashSet<FlowChartNode>();
        private static FlowChartPlayer storyPlayer;
        private static int changedAtNode = -1;

        private static bool StoryHook(Harmony owner, Type type, string method, string prefix, string postfix, params Type[] parameters)
        {
            MethodInfo source = type.GetMethod(method,BindingFlags.NonPublic | BindingFlags.Public |
                BindingFlags.DeclaredOnly | BindingFlags.Instance,null,parameters,null);
            if (source == null || source.GetMethodBody() == null) return false;
            RuntimePatches.Add(owner,source,prefix == null ? null : new HarmonyMethod(typeof(NativeToolkit),prefix),
                postfix == null ? null : new HarmonyMethod(typeof(NativeToolkit),postfix));
            return true;
        }

        private static void StoryRemove(ref Harmony owner)
        {
            if (owner == null) return;
            try { RuntimePatches.Remove(owner); owner = null; }
            catch (Exception) { storyFault++; }
        }

        private static bool StorySetRule(int value)
        {
            if (value < 0 || value > 2) return false;
            if (value == 0)
            {
                storySkillMode = 0;
                StoryClear();
                StoryRemove(ref storyRules);
                return storyRules == null;
            }
            if (storyRules == null)
            {
                try
                {
                    storyRules = new Harmony("org.jecs.projecttsunami.story.skill");
                    if (!StoryHook(storyRules,typeof(FlowChart),"EvaluateConditional",null,"CheckStorySkill",
                        typeof(FlowChartNode),typeof(ConditionalCall),typeof(FlowChartPlayer))) throw new MissingMethodException();
                }
                catch (Exception)
                {
                    storyFault++;
                    StoryRemove(ref storyRules);
                    return false;
                }
            }
            storySkillMode = value;
            storyActor = GameState.s_playerCharacter;
            storySession = storyActor.SessionID;
            return true;
        }

        private static void StoryClear()
        {
            changedResponses.Clear();
            storyPlayer = null;
            changedAtNode = -1;
        }

        private static bool SingleSkill(FlowChartNode node, ConditionalCall call, out SkillType stat, out SkillValue required)
        {
            stat = default(SkillType);
            required = default(SkillValue);
            if (node == null || node.Conditionals == null || node.Conditionals.Operator != LogicalOperator.And
                || node.Conditionals.Components == null || node.Conditionals.Components.Count != 1
                || call == null || !ReferenceEquals(node.Conditionals.Components[0],call) || call.Not ||
                call.Data == null || call.Data.HasDifficultTaskAttribute || call.Data.Parameters == null) return false;
            var args = call.Data.Parameters;
            if (call.Data.FullName == "Boolean HasSkillValueOrBetter(SkillType, SkillValue)")
            {
                if (args.Count != 2) return false;
            }
            else if (call.Data.FullName != "Boolean IsPlayerSkillValue(SkillType, Operator, SkillValue)"
                || args.Count != 3 || args[1] != "GreaterThanOrEqualTo") return false;
            return StoryEnum(args[0],out stat) && Skill.IsSkillTypeValid(stat)
                && StoryEnum(args[args.Count-1],out required) && required >= SkillValue.Untrained && required <= SkillValue.Specialized;
        }

        private static void CheckStorySkill(FlowChart __instance, FlowChartNode __0, ConditionalCall __1,
            FlowChartPlayer __2, ref bool __result)
        {
            if (__result || storySkillMode == 0 || !(__0 is PlayerResponseNode)) return;
            try
            {
                var response = (PlayerResponseNode)__0;
                var window = ConversationWindow.CurrentWindow;
                if (GameState.ApplicationQuitting || GameState.IsLoading || GameState.Instance == null ||
                    GameState.Instance.TrialOfIron || GameState.Mode == null || GameState.Mode.TrialOfIron ||
                    storyActor == null || storyActor != GameState.s_playerCharacter || storyActor.SessionID != storySession ||
                    storyActor.PC == null || storyActor.PC.IsDead() || __instance == null ||
                    __instance.GetType() != typeof(Conversation) || __2 == null || window == null ||
                    !ReferenceEquals(window.CurrentFlowChartPlayer,__2) || !ReferenceEquals(__2.CurrentFlowChart,__instance)
                    || __2.FlowChartDisplayMode == FlowChartPlayer.DisplayMode.VoiceEvent ||
                    response.IsInContainer || response.RequiredListenerGuid != Guid.Empty ||
                    response.GetSpeakerGuid() != Guid.Empty || response.HasScripts || response.IsQuestionNode ||
                    response.OnEnterScripts.Count != 0 || response.OnExitScripts.Count != 0 || response.OnUpdateScripts.Count != 0 ||
                    !ReferenceEquals(__instance.GetNode(response.NodeID,false),response)) return;
                SkillType skill;
                SkillValue required;
                if (!SingleSkill(response,__1,out skill,out required)) return;
                // No implicit bank, ghost, scripted handoff or alternative path.
                FlowChartNode parent = __instance.GetNode(__2.CurrentNodeID,false);
                if (parent == null || parent.IsInContainer || parent.Links == null) return;
                int matches = 0;
                foreach (var link in parent.Links) if (link.ToNodeID == response.NodeID)
                {
                    if (link.PointsToGhost || link.FromNodeID != parent.NodeID) return;
                    matches++;
                }
                MethodInfo method = ScriptManager.GetMethodInfo(__1);
                if (method == null || method.DeclaringType != typeof(Conditionals) || method.ReturnType != typeof(bool)
                    || !method.IsStatic || matches != 1) return;
                int now = (int)storyActor.PC.GetSkillValue(skill);
                if (!NarrativePolicy.Relax(storySkillMode,now,(int)required,true,true,false,
                    CombatState.IsInCombatIncludingStartupAndShutdown())) return;
                if (!ReferenceEquals(storyPlayer,__2) || changedAtNode != __2.CurrentNodeID)
                {
                    StoryClear();
                    storyPlayer = __2;
                    changedAtNode = __2.CurrentNodeID;
                }
                changedResponses.Add(response);
                __result = true;
            }
            catch (Exception) { storySkillMode = 0; storyFault++; }
        }

        private void StoryToggle(string key, int before, Func<int> read, Action<int> set)
        {
            Edit(T(key),T("session"),before,0,1,1-before,"nView",
                delegate { return read() == before; },
                delegate(int value) { set(value); return Readback(read(),value); });
        }

        private void DialogueInspector()
        {
            StoryToggle("nReveal",storyHints,delegate { return storyHints; },delegate(int v) { storyHints = v; });
            StoryToggle("nSpoilers",storySpoilers,delegate { return storySpoilers; },delegate(int v) { storySpoilers = v; });
            int before = storySkillMode;
            Edit(T("nSkillMode"),"Eligible single dialogue checks only",before,0,2,before == 0 ? 1 : 0,"nSkillWarning",
                delegate { return storySkillMode == before && !Conditionals.IsInConversation(); },
                delegate(int value) { return StorySetRule(value) ? World17Policy.Skill[value] : null; });
            if (storyHints == 0 && storySpoilers == 0 && storySkillMode == 0) return;

            var window = ConversationWindow.CurrentWindow;
            if (window == null || window.CurrentFlowChartPlayer == null || storyPrinter == null) return;
            FlowChartPlayer source = window.CurrentFlowChartPlayer;
            var flow = source.CurrentFlowChart as Conversation;
            var printer = storyPrinter.GetValue(window) as ConversationNodePrinter;
            if (flow == null || printer == null || printer.responseNodeIDs == null) return;
            var shown = new HashSet<int>();
            for (int i=0; i<printer.responseNodeIDs.Count && i<Limit; i++)
            {
                int id = printer.responseNodeIDs[i];
                if (!shown.Add(id)) { incomplete=true; continue; }
                var response = flow.GetNode(id,false) as PlayerResponseNode;
                if (response == null) continue;
                bool added = storyPlayer == source && changedAtNode == source.CurrentNodeID && changedResponses.Contains(response);
                string summary = added ? T("nAdjusted") : T("nShown");
                // The native renderer sets disabled response text color itself. Its cached formatted
                // string is inspected only for this marker and never stored or exported.
                if (printer.responseStrings != null && i<printer.responseStrings.Count && printer.responseStrings[i]!=null && !added)
                {
                    string disabled = Styles.Colors.ConversationResponseDisabled.GetColor().GetHexForColor();
                    if (!string.IsNullOrEmpty(disabled) && printer.responseStrings[i].IndexOf("<color=\"" + disabled +
                        "\">",StringComparison.OrdinalIgnoreCase) >= 0) summary = T("disabled");
                }
                if(storySpoilers==0 && !added && (summary==T("disabled") || printer.responseStrings==null ||
                    i>=printer.responseStrings.Count || String.IsNullOrEmpty(printer.responseStrings[i]))) continue;
                InspectReply(response,"#" + N(i+1) + " · " + summary);
            }
            if (storyHints == 0 || storySpoilers == 0) return;
            FlowChartNode here = flow.GetNode(source.CurrentNodeID,false);
            if (here == null || here.IsInContainer || here.Links == null || here.Links.Count > 256) return;
            int hidden = 0;
            foreach (var link in here.Links)
            {
                if (link == null || link.PointsToGhost || link.FromNodeID != here.NodeID || !shown.Add(link.ToNodeID)) continue;
                var response = flow.GetNode(link.ToNodeID,false) as PlayerResponseNode;
                if (response != null && !response.IsInContainer)
                    InspectReply(response,T("nUnlisted") + " " + N(++hidden));
            }
        }

        private string Requirement(ConditionalCall call)
        {
            if (call == null || call.Data == null || call.Data.Parameters == null || string.IsNullOrEmpty(call.Data.FullName)) return T("unknown");
            string sig = call.Data.FullName;
            int left = sig.IndexOf(' '), right = sig.IndexOf('(');
            if (left < 0 || right <= left+1 || right-left > 60) return T("unknown");
            string name = sig.Substring(left+1,right-left-1);
            if (!NarrativePolicy.Token(name)) return T("unknown");
            string detail = (call.Not ? "¬" : "") + name;
            var args = call.Data.Parameters;
            CharacterStats.Class cls;
            Role who;
            if (sig == "Boolean IsPlayerClass(Class)" && args.Count == 1 && StoryEnum(args[0],out cls))
                detail += " " + cls + " · " + hero.pcClass;
            else if (sig == "Boolean IsInParty(Companions)" && args.Count == 1 && StoryEnum(args[0],out who))
                detail += " " + who + " · " + T(party.CurrentCompanionNames.Contains(who) ? "active" : "nUnlisted");
            else if (storySpoilers != 0 && args.Count <= 3)
            {
                foreach (string arg in args) if (NarrativePolicy.Token(arg) && arg.Length <= 48) detail += " " + arg;
            }
            return detail;
        }

        private void InspectReply(PlayerResponseNode response, string label)
        {
            var parts = new List<string>();
            if (storyHints != 0 && response.Conditionals != null && response.Conditionals.Components != null)
            {
                var checks = response.Conditionals.Components;
                SkillType skill;
                SkillValue target;
                if (checks.Count == 1 && SingleSkill(response,checks[0] as ConditionalCall,out skill,out target))
                {
                    parts.Add(Clean(GUIUtils.GetSkillTypeString(skill)) + " · current " + hero.GetSkillValue(skill) + " · ordinary requirement " + target);
                    if (changedResponses.Contains(response))
                        parts.Add("Adjusted · " + World17Policy.Skill[storySkillMode]);
                }
                else
                {
                    if (checks.Count > 1) parts.Add(T("nMixed")+" · Compound check uses the original rules");
                    for (int i=0; i<Math.Min(checks.Count,4); i++)
                        parts.Add(Requirement(checks[i] as ConditionalCall));
                    if (checks.Count > 4) parts.Add("…");
                }
            }
            if (storySpoilers != 0)
            {
                if (response.OnEnterScripts != null)
                {
                    int count = response.OnEnterScripts.Count;
                    for (int i=0; i<Math.Min(count,5); i++)
                        parts.Add("→ " + EntryEffect(response.OnEnterScripts[i]));
                    if (count > 5) parts.Add("…");
                }
                if (response.IsInContainer || response.OnExitScripts.Count>0 || response.OnUpdateScripts.Count>0
                    || response.Links == null || response.Links.Count > 0)
                    parts.Add(T("nUnknownEffect"));
            }
            See(label,parts.Count == 0 ? T("nNative") : string.Join(" · ",parts.ToArray()));
        }

        private string EntryEffect(ScriptCall call)
        {
            if (call == null || call.Data == null || call.Data.Parameters == null || call.Data.HasDifficultTaskAttribute)
                return T("nUnknownEffect");
            var args = call.Data.Parameters;
            string sig = call.Data.FullName;
            bool gain = sig == "Void RaisePlayerTide(TideType, ChangeValue)";
            TidalStats.TideType tide;
            TidalStats.ChangeValue amount;
            if ((gain || sig == "Void LowerPlayerTide(TideType, ChangeValue)") && args.Count == 2
                && StoryEnum(args[0],out tide) && tide != TidalStats.TideType.None
                && tide != TidalStats.TideType.Count && StoryEnum(args[1],out amount) && amount != TidalStats.ChangeValue.None)
                return T(tide.ToString().ToLowerInvariant()) + " " + (gain ? "↑" : "↓") + " " + amount;
            int value;
            if ((sig == "Void GivePlayerMoney(Int32)" || sig == "Void RemovePlayerMoney(Int32)") && args.Count == 1 &&
                int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out value))
                return T("shins") + (sig.StartsWith("Void Give",StringComparison.Ordinal) ? " +" : " −") + N(value);
            if ((sig == "Void IncrementGlobalValue(String, Int32)" || sig == "Void SetGlobalValue(String, Int32)")
                && args.Count == 2 && NarrativePolicy.Token(args[0]) &&
                int.TryParse(args[1],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value))
                return args[0] + (sig.StartsWith("Void Set",StringComparison.Ordinal) ? " = " : " Δ ") + N(value);
            return T("nUnknownEffect");
        }
    }
}
