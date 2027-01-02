// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-001/011/016.01–06. Substitute a local operand at evaluation, never write to the cached graph.
using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using ProjectTsunami.Runtime;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using TidesMod.Coexistence;

namespace TidesMod.ExpandedParty
{
    internal static class OomStoredCapacityPolicy
    {
        private static Harmony harmony;
        private static ModuleLog log;
        private static FieldInfo dataField;
        private static int thread;
        private static bool faulted, observed;
        private const string Predicate = "Boolean IsCompanionReflectionCount(Operator, Int32)";

        internal static void Install(ModuleLog logger)
        {
            log = logger;
            try
            {
                ResourceGuard.Initialize();
                dataField = typeof(FlowChart).GetField("<Data>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                MethodInfo evaluate = typeof(FlowChart).GetMethod("EvaluateConditional", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                    null, new[] { typeof(FlowChartNode), typeof(ConditionalCall), typeof(FlowChartPlayer) }, null);
                if (dataField == null || dataField.FieldType != typeof(FlowChartData)
                    || evaluate == null || evaluate.ReturnType != typeof(bool) || evaluate.GetMethodBody() == null)
                    throw new MissingMethodException("Native conditional interface unavailable.");
                thread = Thread.CurrentThread.ManagedThreadId;
                faulted = observed = false;
                harmony = new Harmony(Plugin.Id + ".oomstoredcapacity");
                RuntimePatches.Add(harmony, evaluate, new HarmonyMethod(typeof(OomStoredCapacityPolicy), "Evaluate"), null);
                log.LogInfo("OOM_STORED_CAPACITY_INSTALLED transient=true");
            }
            catch (Exception error)
            {
                faulted = true;
                if (harmony != null) RuntimePatches.Remove(harmony);
                log.LogError("OOM_STORED_CAPACITY_INSTALL_FAULT " + error.GetType().Name);
            }
        }

        private static void Evaluate(FlowChart __instance, FlowChartNode __0, ref ConditionalCall __1, FlowChartPlayer __2)
        {
            if (faulted || harmony == null || __1 == null || __1.Data == null || __1.Data.FullName != Predicate) return;
            try
            {
                if (Thread.CurrentThread.ManagedThreadId != thread || GameState.IsLoading || __2 == null
                    || __instance == null || __instance.GetType() != typeof(Conversation)
                    || !ReferenceEquals(__2.CurrentFlowChart, __instance) || !ResourceGuard.Local(__instance.Filename)) return;
                int capacity = Plugin.EffectiveCapacity;
                ConditionalCall replacement = Resolve(dataField.GetValue(__instance) as ConversationData, __0, __1, capacity);
                if (replacement == null) return;
                if (!observed) { observed = true; log.LogInfo("OOM_STORED_CAPACITY_APPLIED transient=true"); }
                __1 = replacement;
            }
            catch (Exception e)
            {
                faulted = true;
                log.LogWarning("OOM_STORED_CAPACITY_DECLINED " + e.GetType().Name);
            }
        }

        private static bool Candidate(BankNode bank, out ConditionalCall gate)
        {
            gate = null;
            if (bank == null || bank.GetType() != typeof(BankNode) || bank.Conditionals == null
                || bank.Conditionals.Operator != LogicalOperator.And || bank.Conditionals.Components == null
                || bank.Conditionals.Components.Count != 1) return false;
            gate = bank.Conditionals.Components[0] as ConditionalCall;
            if (gate == null || gate.Not || gate.Operator != LogicalOperator.And || gate.Data == null
                || gate.Data.HasDifficultTaskAttribute || gate.Data.FullName != Predicate || gate.Data.Parameters == null
                || gate.Data.Parameters.Count != 2) return false;
            return gate.Data.Parameters[0] == Conditionals.Operator.GreaterThanOrEqualTo.ToString()
                && gate.Data.Parameters[1] == (NativeCapacity - 1).ToString(CultureInfo.InvariantCulture);
        }

        private const int NativeCapacity = 4;

        internal static ConditionalCall Resolve(ConversationData data, FlowChartNode node, ConditionalCall call, int capacity)
        {
            if (capacity <= NativeCapacity || capacity > 8 || data == null || data.Nodes == null || node == null || call == null) return null;
            Guid speaker = ResourceGuard.Speaker(data, CompanionNames.Companions.Oom);
            if (speaker == Guid.Empty) return null;
            BankNode full = node as BankNode;
            ConditionalCall candidate;
            if (!Candidate(full, out candidate) || !ReferenceEquals(candidate, call) || full.ChildNodeIDs == null
                || full.ChildNodeIDs.Count == 0 || full.Links == null || full.Links.Count != 0
                || !NoEffects(full) || !ReferenceEquals(data.GetNodeByID(full.NodeID), full)) return null;
            int alternatives = 0, parents = 0, gates = 0;
            var unique = new System.Collections.Generic.HashSet<int>();
            foreach (FlowChartNode n in data.Nodes)
            {
                if (n == null || !unique.Add(n.NodeID) || n.Links == null) return null;
                if (Candidate(n as BankNode, out candidate) && ++gates > 1) return null;
                foreach (FlowChartLink link in n.Links)
                {
                    if (link == null) return null;
                    if (link.ToNodeID != full.NodeID) continue;
                    if (++parents > 1 || !(n is BankNode) || !NoEffects(n) || n.Links[0] != link
                        || link.FromNodeID != n.NodeID || link.PointsToGhost || !(link is DialogueLink)) return null;
                    string effect = null;
                    foreach (FlowChartLink other in n.Links)
                    {
                        if (ReferenceEquals(other, link)) continue;
                        if (!(other is DialogueLink) || other.FromNodeID != n.NodeID || other.PointsToGhost) return null;
                        TalkNode next = data.GetNodeByID(other.ToNodeID) as TalkNode;
                        if (!Reply(next, speaker) || next.OnExitScripts == null || next.OnExitScripts.Count != 1) return null;
                        ScriptCall exit = next.OnExitScripts[0];
                        if (exit == null || exit.Data == null || exit.Data.FullName != "Void StartCutscene(Guid)"
                            || exit.Data.Parameters == null || exit.Data.Parameters.Count != 1 || string.IsNullOrEmpty(exit.Data.Parameters[0])) return null;
                        if (effect != null && exit.Data.Parameters[0] != effect) return null;
                        effect = exit.Data.Parameters[0];
                        alternatives++;
                    }
                }
            }
            if (gates != 1 || parents != 1 || alternatives == 0) return null;
            unique.Clear();
            foreach (int id in full.ChildNodeIDs)
            {
                TalkNode reply = data.GetNodeByID(id) as TalkNode;
                if (!unique.Add(id) || !Reply(reply, speaker) || reply.ContainerNodeID != full.NodeID
                    || reply.OnExitScripts == null || reply.OnExitScripts.Count != 0) return null;
            }
            ConditionalCall copy = new ConditionalCall();
            copy.Operator = call.Operator;
            copy.Not = call.Not;
            copy.Data = new ScriptCallData();
            copy.Data.FullName = call.Data.FullName;
            copy.Data.Parameters = new System.Collections.Generic.List<string>(call.Data.Parameters);
            copy.Data.Parameters[1] = (capacity - 1).ToString(CultureInfo.InvariantCulture);
            return copy;
        }

        private static bool NoEffects(FlowChartNode n)
        {
            return n.OnEnterScripts != null && n.OnEnterScripts.Count == 0 && n.OnExitScripts != null
                && n.OnExitScripts.Count == 0 && n.OnUpdateScripts != null && n.OnUpdateScripts.Count == 0;
        }

        private static bool Reply(TalkNode n, Guid speaker)
        {
            return n != null && !n.IsQuestionNode && n.SpeakerGuid == speaker && n.ListenerGuid == SpecialCharacterInstanceID.PlayerGuid
                && n.DisplayType == DisplayType.Conversation && n.PlayType == PlayType.Normal
                && n.Conditionals != null && n.Conditionals.Components != null && n.Conditionals.Components.Count == 0
                && n.Links != null && n.Links.Count == 0;
        }

        internal static void Shutdown(bool restore)
        {
            faulted = true;
            if (harmony != null) { RuntimePatches.Remove(harmony); harmony = null; }
            log = null;
            dataField = null;
        }
    }
}
