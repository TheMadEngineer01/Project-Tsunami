// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-011, TSU-016.01–07. Session-scoped discovery on the game thread, after the local loader has resolved its cache.
using ProjectTsunami.Runtime;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;
using UnityEngine.SceneManagement;
using Node = OEIFormats.FlowCharts.FlowChartNode;
using Stopwatch = System.Diagnostics.Stopwatch;
using LocalResource = TidesMod.Coexistence.ResourceGuard;

namespace TidesMod.CompanionContent
{
    internal sealed class Plugin : RuntimeModule
    {
        internal override string ModuleId { get { return Id; } }
        public const string Id = "org.jecs.tidesmod.companioncontent";
        private static Plugin instance;
        private readonly HashSet<Repair> enabled = new HashSet<Repair>();
        private bool banterEnabled, installed, quitting, banterFaulted, unpatched, ownershipAwakeStarted, ownershipStopped;
        private bool dialogueFaulted;
        private float randomMultiplier, idleMultiplier;
        private int mainThread;
        private Harmony harmony;
        private FieldInfo[] timingFields;
        private FieldInfo dataField, banterInstanceField;
        private readonly BanterSession timing = new BanterSession();
        private Conversation chart;
        private string resource;
        private FlowChartPlayer player;
        private ConversationData active;
        private DialogueEdits edits;
        private Scene scene;
        private int sampled;
        private long elapsedTicks;

        internal override void Initialize()
        {
            if (ownershipAwakeStarted || ownershipStopped || instance != null)
            {
                if (ReferenceEquals(instance, this)) Stop();
                Logger.LogError("COMPANION_CONTENT_OWNERSHIP_LIFECYCLE_CLOSED");
                return;
            }
            ownershipAwakeStarted = true;
            instance = this;
            // Preserve the shipping profile, the previous four absent-key defaults, and each user's overrides.
            foreach (Repair key in Enum.GetValues(typeof(Repair)))
            {
                bool fallback = key == Repair.KholnVillageDialogue || key == Repair.ErritisStageTwoComments
                    || key == Repair.CatenaOomReaction || key == Repair.BloomPatrolComments;
                if (Config.Bind(key.ToString(), "Enabled", fallback, "Restart the game to apply.").Value) enabled.Add(key);
            }
            banterEnabled = Config.Bind("Banter", "Enabled", false, "Use bounded native scheduling.").Value;
            randomMultiplier = Config.Bind("Banter", "RandomIntervalMultiplier", 0.75f, "Native random interval scale.").Value;
            idleMultiplier = Config.Bind("Banter", "IdleThresholdMultiplier", 1f, "Native idle threshold scale.").Value;
            Logger.LogInfo("COMPANION_CONTENT_LOADED banter=" + banterEnabled
                + " kholnVillageDialogue=" + enabled.Contains(Repair.KholnVillageDialogue)
                + " erritisStageTwoComments=" + enabled.Contains(Repair.ErritisStageTwoComments)
                + " bloomPatrolComments=" + enabled.Contains(Repair.BloomPatrolComments)
                + " catenaOomReaction=" + enabled.Contains(Repair.CatenaOomReaction)
                + " configRestartRequired=true");
            try
            {
                LocalResource.Initialize();
                harmony = new Harmony(Id);
                if (banterEnabled)
                {
                    string[] names = { "minRandomBanterInterval", "maxRandomBanterInterval", "minIdleBanterTime", "minBanterCheckInterval", "maxBanterCheckInterval", "minTimeBetweenBanters" };
                    timingFields = new FieldInfo[names.Length];
                    for (int i = 0; i < names.Length; i++)
                    {
                        FieldInfo field = typeof(Banter).GetField(names[i], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (field == null || field.FieldType != typeof(float) || !field.IsPrivate || !field.IsDefined(typeof(SerializeField), false))
                            throw new MissingFieldException("Native serialized banter field changed: " + names[i]);
                        timingFields[i] = field;
                    }
                    banterInstanceField = typeof(Banter).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (banterInstanceField == null || banterInstanceField.FieldType != typeof(Banter)) throw new MissingFieldException("Banter.Instance backing field");
                    // Validate multipliers before installing any hook, without touching Unity's clock.
                    BanterPolicy.Plan(new BanterSettings(600, 900, 300, 1, 2, 60), randomMultiplier, idleMultiplier);
                    MethodInfo awake = RequireMethod(typeof(Banter), "Awake", Type.EmptyTypes);
                    MethodInfo destroy = RequireMethod(typeof(Banter), "OnDestroy", Type.EmptyTypes);
                    RuntimePatches.Add(harmony, destroy, new HarmonyMethod(typeof(Plugin), "BanterDestroyPrefix"), null);
                    RuntimePatches.Add(harmony, awake, new HarmonyMethod(typeof(Plugin), "BanterAwakePrefix"), null);
                }
                InstallDialogue(); // The Wayward preference is switchable in play.
                installed = true;
                Logger.LogInfo("COMPANION_CONTENT_INSTALLED discovery=local");
            }
            catch (Exception)
            {
                ownershipStopped = true;
                Logger.LogError("COMPANION_CONTENT_INSTALL_FAULT");
                Unpatch();
            }
        }

        private void InstallDialogue()
        {
            dataField = typeof(FlowChart).GetField("<Data>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (dataField == null || dataField.FieldType != typeof(FlowChartData)) throw new MissingFieldException();
            Hook(typeof(Conversation), "StartFlowChart", typeof(void), "DialogueStartPrefix", null, typeof(FlowChartPlayer));
            Hook(typeof(Conversation), "GetNodeText", typeof(string), null, "WaywardTextPostfix",
                typeof(FlowChartPlayer), typeof(Node));
            Hook(typeof(Conversation), "OnUnload", typeof(void), "UnloadPrefix", null);
            Hook(typeof(ConversationManager), "EndConversation", typeof(void), "EndPrefix", null, typeof(FlowChartPlayer));
            Hook(typeof(ConversationManager), "EndAllActiveConversations", typeof(void), "ResetPrefix", null);
            Hook(typeof(Conversation), "TransitionToNode", typeof(void), null, "TransitionPostfix",
                typeof(Node), typeof(Node), typeof(FlowChartPlayer));
            if (enabled.Contains(Repair.CatenaOomReaction))
            {
                Hook(typeof(FlowChart), "GetNextNode", typeof(Node), null, "NextPostfix", typeof(FlowChartPlayer));
                Hook(typeof(Conversation), "GetResponseNodes", typeof(List<PlayerResponseNode>), null, "ResponsesPostfix",
                    typeof(FlowChartPlayer), typeof(bool));
                Logger.LogInfo("CATENA_OOM_REACTION_INSTALLED");
            }
            if (enabled.Contains(Repair.KholnVillageDialogue)) Logger.LogInfo("KHOLN_VILLAGE_DIALOGUE_INSTALLED");
            if (enabled.Contains(Repair.ErritisStageTwoComments)) Logger.LogInfo("ERRITIS_STAGE_TWO_COMMENTS_INSTALLED");
            if (enabled.Contains(Repair.BloomPatrolComments)) Logger.LogInfo("BLOOM_PATROL_COMMENTS_INSTALLED");
        }

        private void Hook(Type type, string name, Type returns, string before, string after, params Type[] types)
        {
            MethodInfo target = type.GetMethod(name, BindingFlags.Instance | BindingFlags.DeclaredOnly
                | BindingFlags.Public | BindingFlags.NonPublic, null, types, null);
            if (target == null || target.ReturnType != returns || target.GetMethodBody() == null) throw new MissingMethodException();
            RuntimePatches.Add(harmony, target, before == null ? null : new HarmonyMethod(typeof(Plugin), before),
                after == null ? null : new HarmonyMethod(typeof(Plugin), after));
        }

        internal override void Tick()
        {
            if (!installed || quitting || ownershipStopped) return;
            if (mainThread == 0)
            {
                mainThread = Thread.CurrentThread.ManagedThreadId;
                Logger.LogInfo("COMPANION_CONTENT_UPDATE_OWNERSHIP_BOUND");
            }
            if (edits != null && CanRun(true, false))
            {
                try { if (!Context()) Release(); }
                catch (Exception) { Fault(); }
            }
        }

        private static MethodInfo RequireMethod(Type owner, string name, Type[] parameters)
        {
            MethodInfo method = owner.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, parameters, null);
            if (method == null || method.ReturnType != typeof(void) || method.GetMethodBody() == null) throw new MissingMethodException(owner.FullName, name);
            return method;
        }
        private bool CanRun(bool enabled, bool faulted)
        { return installed && enabled && !faulted && !quitting && !ownershipStopped && mainThread > 0 && Thread.CurrentThread.ManagedThreadId == mainThread; }

        private static void BanterAwakePrefix(Banter __instance)
        {
            Plugin current = instance;
            if (current == null || !current.CanRun(current.banterEnabled, current.banterFaulted)) return;
            try
            {
                Banter stored = (Banter)current.banterInstanceField.GetValue(null);
                // Preserve native duplicate-owner rejection. Unity object semantics match native Awake here.
                if (stored != null && stored != __instance) return;
                FieldInfo[] f = current.timingFields;
                BanterSettings original = new BanterSettings((float)f[0].GetValue(__instance), (float)f[1].GetValue(__instance),
                    (float)f[2].GetValue(__instance), (float)f[3].GetValue(__instance), (float)f[4].GetValue(__instance), (float)f[5].GetValue(__instance));
                bool applied = current.timing.Apply(__instance, original, current.randomMultiplier, current.idleMultiplier,
                    current.installed, current.quitting, delegate(BanterSettings value) {
                        f[0].SetValue(__instance, value.RandomMin); f[1].SetValue(__instance, value.RandomMax); f[2].SetValue(__instance, value.Idle);
                    });
                if (applied)
                {
                    BanterSettings planned = BanterPolicy.Plan(original, current.randomMultiplier, current.idleMultiplier);
                    current.Logger.LogInfo("BANTER_NATIVE_TIMING_APPLIED original=" + Describe(original) + " planned=" + Describe(planned)
                        + " applyOnce=true nativeSpacingUnchanged=true nativeCheckCadenceUnchanged=true noDeadlineOrQueueWrite=true");
                }
            }
            catch (Exception)
            { current.banterFaulted = true; current.Logger.LogError("BANTER_TIMING_FAULT originalNativeAwakeAllowed=true restorationBestEffort=true nativeWriteAtomicityUnproven=true restartRequired=true"); }
        }
        private static void BanterDestroyPrefix(Banter __instance)
        {
            Plugin current = instance;
            // Destruction releases only managed ownership, even after an isolated timing fault.
            if (current != null && current.CanRun(current.banterEnabled, false)) current.timing.Release(__instance);
        }
        private static string Describe(BanterSettings s)
        {
            return string.Join(",", new[] { s.RandomMin.ToString("R", CultureInfo.InvariantCulture), s.RandomMax.ToString("R", CultureInfo.InvariantCulture),
                s.Idle.ToString("R", CultureInfo.InvariantCulture), s.CheckMin.ToString("R", CultureInfo.InvariantCulture), s.CheckMax.ToString("R", CultureInfo.InvariantCulture), s.Spacing.ToString("R", CultureInfo.InvariantCulture) });
        }
        private bool Context()
        {
            if (chart == null || player == null || !ReferenceEquals(player.CurrentFlowChart, chart)
                || !string.Equals(chart.Filename, resource, StringComparison.Ordinal)
                || GameState.IsLoading || !scene.Equals(SceneManager.GetActiveScene())) return false;
            var owner = ConversationManager.Instance;
            return owner != null && owner.IsConversationActive(player) && ReferenceEquals(dataField.GetValue(chart), active);
        }

        private bool Current(Node node)
        {
            return node != null && ReferenceEquals(chart.GetNode(node.NodeID, false), node);
        }

        private bool Owns(FlowChart target, FlowChartPlayer subject)
        {
            return edits != null && ReferenceEquals(chart, target) && ReferenceEquals(player, subject)
                && CanRun(true, dialogueFaulted);
        }

        private static void DialogueStartPrefix(Conversation __instance, FlowChartPlayer __0)
        {
            var owner = instance;
            if (owner == null || !owner.CanRun(true, owner.dialogueFaulted) || __instance == null || __0 == null
                || __instance.GetType() != typeof(Conversation) || __0.FlowChartDisplayMode == FlowChartPlayer.DisplayMode.VoiceEvent
                || !ReferenceEquals(__0.CurrentFlowChart, __instance)) return;
            try { owner.Open(__instance, __0); }
            catch (Exception) { owner.Fault(); }
        }

        private void Open(Conversation target, FlowChartPlayer subject)
        {
            if (GameState.IsLoading || !LocalResource.Local(target.Filename)) return;
            if (edits != null)
            {
                if (Context())
                {
                    // An unrelated ambient chart can open while the foreground chart is active.
                    // Only a second owner of our same data would invalidate the current plan.
                    if (!edits.Valid(Current) || (!Owns(target, subject)
                        && ReferenceEquals(dataField.GetValue(target), active))) Release();
                    return;
                }
                Release();
                if (dialogueFaulted) return;
            }
            long start = Stopwatch.GetTimestamp();
            ConversationData data = dataField.GetValue(target) as ConversationData;
            var plan = LocalDialogue.Discover(data, target.Filename, enabled);
            plan = DialogueEdits.Wayward(data, target.Filename, plan);
            long duration = Stopwatch.GetTimestamp() - start;
            sampled++;
            elapsedTicks += duration;
            if (plan == null) return;
            chart = target;
            resource = target.Filename;
            player = subject;
            active = data;
            edits = plan;
            scene = SceneManager.GetActiveScene();
            if (!Context() || !Current(chart.GetNode(subject.CurrentNodeID, false)) || !edits.Apply(Current))
            {
                Release();
                Logger.LogWarning("TSUNAMI_DIALOGUE declined=stale");
                return;
            }
            foreach (Repair key in edits.Keys)
                Logger.LogInfo("TSUNAMI_DIALOGUE active=" + key + " ticks=" + duration.ToString(CultureInfo.InvariantCulture));
        }

        private static void WaywardTextPostfix(Conversation __instance, FlowChartPlayer __0, Node __1, ref string __result)
        {
            var owner = instance;
            if (owner == null || !owner.Owns(__instance, __0)) return;
            try { __result = owner.edits.Address(__1, __result); }
            catch (Exception) { /* Keep the original display text if a language provider fails. */ }
        }

        private static void TransitionPostfix(Conversation __instance, Node __0, Node __1, FlowChartPlayer __2)
        {
            var owner = instance;
            if (owner == null || !owner.Owns(__instance, __2)) return;
            try
            {
                if (!owner.Context() || !owner.edits.Valid(owner.Current))
                {
                    owner.Release();
                    return;
                }
                SurgeRoute surge = owner.edits.Surge;
                if (surge != null && surge.Transition(__0, __1, __2.CurrentNodeID))
                    owner.Logger.LogInfo("TSUNAMI_DIALOGUE entered=" + Repair.CatenaOomReaction);
            }
            catch (Exception) { owner.Fault(); }
        }

        private bool Eligible(Node node)
        {
            return chart.PassesConditionalsEx(node, player);
        }

        private static void NextPostfix(FlowChart __instance, FlowChartPlayer __0, ref Node __result)
        {
            var owner = instance;
            if (owner == null || !owner.Owns(__instance, __0) || owner.edits.Surge == null) return;
            try
            {
                if (!owner.Context() || !owner.edits.Valid(owner.Current)) { owner.Release(); return; }
                __result = owner.edits.Surge.Select(__result, __0.CurrentNodeID, owner.Eligible);
            }
            catch (Exception) { owner.Fault(); }
        }

        private static void ResponsesPostfix(Conversation __instance, FlowChartPlayer __0, ref List<PlayerResponseNode> __result)
        {
            var owner = instance;
            if (owner == null || !owner.Owns(__instance, __0) || owner.edits.Surge == null) return;
            try
            {
                if (!owner.Context() || !owner.edits.Valid(owner.Current)) { owner.Release(); return; }
                if (owner.edits.Surge.Defer(__result, __0.CurrentNodeID, owner.Eligible)) __result = new List<PlayerResponseNode>();
            }
            catch (Exception) { owner.Fault(); }
        }

        private static void EndPrefix(FlowChartPlayer __0)
        {
            var owner = instance;
            if (owner != null && owner.CanRun(true, false) && ReferenceEquals(owner.player, __0)) owner.Release();
        }

        private static void UnloadPrefix(Conversation __instance)
        {
            var owner = instance;
            if (owner != null && owner.CanRun(true, false) && ReferenceEquals(owner.chart, __instance)) owner.Release();
        }

        private static void ResetPrefix()
        {
            var owner = instance;
            if (owner != null && owner.CanRun(true, false)) owner.Release();
        }

        private void Fault()
        {
            dialogueFaulted = true;
            Release();
            Logger.LogWarning("TSUNAMI_DIALOGUE declined=unsupported restartRequired=true");
        }

        private void Release()
        {
            var previous = edits;
            edits = null;
            player = null;
            chart = null;
            resource = null;
            active = null;
            if (previous != null && !previous.Release())
            {
                dialogueFaulted = true;
                Logger.LogWarning("TSUNAMI_DIALOGUE declined=ownershipChanged restartRequired=true");
            }
        }

        internal override void ApplicationQuit()
        {
            quitting = true;
            Stop();
        }

        internal override void Stop()
        {
            ownershipStopped = true;
            installed = false;
            Release();
            Unpatch();
            if (ReferenceEquals(instance, this))
            {
                instance = null;
                if (sampled != 0)
                    Logger.LogInfo("TSUNAMI_DIALOGUE samples=" + sampled + " totalTicks=" + elapsedTicks
                        + " frequency=" + Stopwatch.Frequency);
            }
        }

        private void Unpatch()
        {
            timing.Clear();
            if (unpatched || harmony == null) return;
            try { RuntimePatches.Remove(harmony); unpatched = true; Logger.LogInfo("COMPANION_CONTENT_UNPATCHED"); }
            catch (Exception) { Logger.LogError("COMPANION_CONTENT_UNPATCH_FAULT"); }
        }
    }
}
