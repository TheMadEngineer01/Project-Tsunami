// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-011, TSU-016.01–06. No authored node numbers, no graph mutation.
using System;
using System.Collections;
using System.Collections.Generic;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;

namespace TidesMod.Coexistence
{
    internal static class CoexistencePolicy
    {
        private const string Removal = "Void RemoveFromPartyByName(Companions)";

        internal static bool IsRemoval(ScriptCall call)
        {
            return call != null && call.Data != null && call.Data.FullName == Removal;
        }

        private static bool Removes(ScriptCall call, CompanionNames.Companions companion)
        {
            return IsRemoval(call) && call.GetType() == typeof(ScriptCall) && call.Data.GetType() == typeof(ScriptCallData)
                && !call.Data.HasDifficultTaskAttribute && call.Data.Parameters != null && call.Data.Parameters.Count == 1
                && call.Data.Parameters[0] == companion.ToString();
        }

        // The pair must speak for themselves, each can dismiss only the other.
        // An independent option to dismiss both is a required negative control.
        internal static bool Resolve(ConversationData data, out TalkNode first, out TalkNode second)
        {
            first = second = null;
            if (data == null || data.Nodes == null) return false;
            Guid a = ResourceGuard.Speaker(data, CompanionNames.Companions.Aligern);
            Guid b = ResourceGuard.Speaker(data, CompanionNames.Companions.Callistege);
            if (a == Guid.Empty || b == Guid.Empty || a == b) return false;
            bool both = false;
            HashSet<int> ids = new HashSet<int>();
            foreach (FlowChartNode n in data.Nodes)
            {
                if (n == null || !ids.Add(n.NodeID) || n.OnExitScripts == null) return false;
                List<ScriptCall> calls = n.OnExitScripts;
                if (!calls.Exists(IsRemoval)) continue;
                TalkNode talk = n as TalkNode;
                if (talk == null || talk.GetType() != typeof(TalkNode) || talk.IsQuestionNode
                    || talk.SpeakerGuid != a && talk.SpeakerGuid != b || talk.ListenerGuid != SpecialCharacterInstanceID.PlayerGuid
                    || talk.Persistence != PersistenceType.None || talk.PlayType != PlayType.Normal
                    || talk.DisplayType != DisplayType.Conversation || talk.ContainerNodeID != -1 || talk.IsTempText
                    || talk.Conditionals == null || talk.Conditionals.Components == null || talk.Conditionals.Components.Count != 0
                    || talk.OnEnterScripts == null || talk.OnEnterScripts.Count != 0 || talk.OnUpdateScripts == null
                    || talk.OnUpdateScripts.Count != 0 || talk.Links == null || talk.Links.Count == 0) return false;
                foreach (FlowChartLink edge in talk.Links)
                    if (!(edge is DialogueLink) || edge.FromNodeID != n.NodeID || edge.PointsToGhost
                        || edge.ToNodeID == n.NodeID || data.GetNodeByID(edge.ToNodeID) == null) return false;
                if (calls.Count == 1 && talk.SpeakerGuid == a && Removes(calls[0], CompanionNames.Companions.Callistege))
                { if (first != null) return false; first = talk; }
                else if (calls.Count == 1 && talk.SpeakerGuid == b && Removes(calls[0], CompanionNames.Companions.Aligern))
                { if (second != null) return false; second = talk; }
                else if (calls.Count == 2 && !both && calls.Exists(c => Removes(c, CompanionNames.Companions.Aligern))
                    && calls.Exists(c => Removes(c, CompanionNames.Companions.Callistege))) both = true;
                else return false;
            }
            return both && first != null && second != null;
        }

        internal static bool TryMatch(FlowChartData data, int current, List<ScriptCall> calls)
        {
            TalkNode first, second;
            if (calls == null || calls.Count != 1 || !IsRemoval(calls[0])
                || !Resolve(data as ConversationData, out first, out second)) return false;
            TalkNode selected = first.NodeID == current ? first : second.NodeID == current ? second : null;
            if (selected == null || !ReferenceEquals(calls, selected.OnExitScripts)) return false;
            foreach (FlowChartNode node in data.Nodes)
            {
                if (!Independent(node.OnEnterScripts, calls) || !Independent(node.OnUpdateScripts, calls)
                    || node != selected && !Independent(node.OnExitScripts, calls)) return false;
            }
            return true;
        }

        private static bool Independent(List<ScriptCall> scripts, List<ScriptCall> selected)
        {
            if (scripts == null || ReferenceEquals(scripts, selected)) return false;
            foreach (ScriptCall other in scripts)
                if (other == null || other.Data == null || ReferenceEquals(other, selected[0])
                    || ReferenceEquals(other.Data, selected[0].Data)
                    || ReferenceEquals(other.Data.Parameters, selected[0].Data.Parameters)) return false;
            return true;
        }

        internal static bool Resolved(ConversationData data, BitArray history)
        {
            TalkNode a, b;
            if (history == null || !Resolve(data, out a, out b)) return false;
            bool readA = Read(history, a), readB = Read(history, b);
            if (readA == readB) return false;
            TalkNode chosen = readA ? a : b;
            if (!TryMatch(data, chosen.NodeID, chosen.OnExitScripts)) return false;
            // Only a subsequent spoken line on this choice proves exit dispatch.
            HashSet<int> seen = new HashSet<int>();
            // A native redirect may point at the same terminal talk as a direct edge.
            HashSet<int> direct = new HashSet<int>(), redirects = new HashSet<int>();
            bool witness = false;
            foreach (FlowChartLink edge in chosen.Links)
            {
                FlowChartNode next = data.GetNodeByID(edge.ToNodeID);
                bool redirected = false;
                int remaining = 8;
                while (next is ScriptNode)
                {
                    if (remaining-- == 0 || !seen.Add(next.NodeID) || next.Links == null || next.Links.Count != 1
                        || next.Links[0] == null || next.Links[0].FromNodeID != next.NodeID) return false;
                    redirected |= next.Links[0].PointsToGhost;
                    next = data.GetNodeByID(next.Links[0].ToNodeID);
                }
                if (!(next is TalkNode) || next == a || next == b || next.Links == null || next.Links.Count != 0) return false;
                (redirected ? redirects : direct).Add(next.NodeID);
                witness |= Read(history, next);
            }
            return witness && redirects.IsSubsetOf(direct);
        }

        private static bool Read(BitArray history, FlowChartNode node)
        {
            return node.NodeID >= 0 && node.NodeID < history.Length && history[node.NodeID];
        }
    }
}
