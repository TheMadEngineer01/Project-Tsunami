// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-011, TSU-016.01–06. Native task outcomes, party gates and once-ever history are authoritative.
using System;
using System.Collections.Generic;
using System.Globalization;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using Node = OEIFormats.FlowCharts.FlowChartNode;
using Role = CompanionNames.Companions;

namespace TidesMod.CompanionContent
{
    // A witnessed transition, not a new permanent link. A second route can legitimately reuse the first speaker.
    internal sealed class SurgeRoute
    {
        private readonly TalkNode source, lead, response, menu;
        private readonly Guid origin, firstSpeaker, secondSpeaker;
        private readonly List<Node> choices;
        private bool pending;
        internal SurgeRoute(TalkNode source, TalkNode lead, TalkNode response, TalkNode menu, List<Node> choices)
        {
            this.source = source; this.lead = lead; this.response = response; this.menu = menu; this.choices = choices;
            origin = source.SpeakerGuid; firstSpeaker = lead.SpeakerGuid; secondSpeaker = response.SpeakerGuid;
        }

        internal bool Valid(Func<Node, bool> current)
        {
            if (!current(source) || !current(lead) || !current(response) || !current(menu)
                || source.SpeakerGuid != origin || lead.SpeakerGuid != firstSpeaker || response.SpeakerGuid != secondSpeaker
                || !LocalDialogue.SurgeEndpoints(source, lead, response, menu)
                || menu.Links.Count != choices.Count) return false;
            for (int i = 0; i < choices.Count; i++)
                if (!current(choices[i]) || menu.Links[i].ToNodeID != choices[i].NodeID
                    || menu.Links[i].PointsToGhost) return false;
            return true;
        }

        internal bool Transition(Node before, Node after, int current)
        {
            bool accepted = pending && ReferenceEquals(before, lead) && ReferenceEquals(after, response)
                && current == response.NodeID;
            pending = ReferenceEquals(before, source) && ReferenceEquals(after, lead) && current == lead.NodeID;
            return accepted;
        }

        internal Node Select(Node next, int current, Func<Node, bool> eligible)
        {
            return pending && current == lead.NodeID && ReferenceEquals(next, menu) && eligible(response) ? response : next;
        }

        internal bool Defer(List<PlayerResponseNode> actual, int current, Func<Node, bool> eligible)
        {
            if (!pending || actual == null || actual.Count == 0 || actual.Count > choices.Count) return false;
            int cursor = 0;
            foreach (PlayerResponseNode option in actual)
            {
                while (cursor < choices.Count && !ReferenceEquals(option, choices[cursor])) cursor++;
                if (cursor++ >= choices.Count) return false;
            }
            // Queries may be speculative. Let native traversal consume history exactly once.
            return ReferenceEquals(Select(menu, current, eligible), response);
        }
    }

    internal sealed partial class LocalDialogue
    {
        private bool SameHistory(ConditionalCall call, out int number)
        {
            number = -1;
            if (call == null || call.Data.Parameters.Count != 2 || string.IsNullOrEmpty(call.Data.Parameters[0])
                || !int.TryParse(call.Data.Parameters[1], NumberStyles.None, CultureInfo.InvariantCulture, out number)
                || number < 0 || number >= data.NextNodeID) return false;
            string history = call.Data.Parameters[0].Replace('\\', '/');
            int directory = history.IndexOf("/" + Conversation.CONVERSATION_PATH, StringComparison.OrdinalIgnoreCase);
            return directory >= 0 && file.EndsWith(history.Substring(directory), StringComparison.OrdinalIgnoreCase);
        }

        private void FindMissingHistory()
        {
            foreach (Node candidate in data.Nodes)
            {
                var warning = candidate as PlayerResponseNode;
                if (!OnceChoice(warning) || !NoEffects(warning)) continue;
                ConditionalCall history = Predicate(warning, "HasConversationNodeBeenPlayed");
                int missing;
                if (!SameHistory(history, out missing) || nodes.ContainsKey(missing)) continue;
                var gate = Parent(warning) as TalkNode;
                var reply = Only(warning, false) as TalkNode;
                if (gate == null || !gate.IsQuestionNode || !Plain(gate) || !OnEntry(gate, "MereImage")
                    || !NormalLinks(gate) || !NoConditions(gate) || reply == null || !Plain(reply) || reply.IsQuestionNode
                    || !NoEffects(reply) || !NoConditions(reply) || Parent(reply) != warning || Only(reply, true) != gate) continue;

                // Locate the preceding Anamnesis choice, then use its native failure link.
                int index = gate.Links.FindIndex(l => l.ToNodeID == warning.NodeID);
                if (index <= 0 || gate.Links[index].PointsToGhost || gate.Links[index - 1].PointsToGhost) continue;
                var challenge = Target(gate, index - 1) as PlayerResponseNode;
                if (!OnceChoice(challenge) || Parent(challenge) != gate || !NoConditions(challenge)
                    || !OnEntry(challenge, "PerformPlayerOnlyTask") || challenge.Links.Count != 2
                    || !challenge.OnEnterScripts[0].Data.HasDifficultTaskAttribute
                    || !challenge.OnEnterScripts[0].Data.Parameters.Contains(CharacterStats.SkillType.TTON_Anamnesis.ToString())) continue;
                var failure = Outcome(challenge, SuccessType.Failure) as TalkNode;
                if (failure == null || !Plain(failure) || failure.IsQuestionNode || failure.Persistence != PersistenceType.None
                    || Parent(failure) != challenge || Only(failure, true) != gate || !NoEffects(failure) || !NoConditions(failure)
                    || !(Outcome(challenge, SuccessType.Success) is TalkNode)) continue;
                Offer(Repair.KholnVillageDialogue, delegate { edits.History(warning, history, failure); });
            }
        }

        private Node Outcome(Node task, SuccessType value)
        {
            if (task == null) return null;
            Node result = null;
            foreach (FlowChartLink link in task.Links)
            {
                if (!PlainLink(link, value) || link.PointsToGhost) continue;
                if (result != null) return null;
                result = nodes[link.ToNodeID];
            }
            return result;
        }

        private static bool Fallback(Node n, Node target)
        {
            return n.Links.Count == 1 && NormalLinks(n) && n.Links[0].FromNodeID == n.NodeID
                && n.Links[0].PointsToGhost && n.Links[0].ToNodeID == target.NodeID;
        }

        internal static bool SurgeEndpoints(TalkNode source, TalkNode lead, TalkNode response, TalkNode menu)
        {
            ConditionalCall gate = Predicate(lead, "IsInParty");
            return Plain(source) && Plain(lead) && Plain(response) && Plain(menu)
                && !source.IsQuestionNode && !lead.IsQuestionNode && !response.IsQuestionNode && menu.IsQuestionNode
                && source.Persistence == PersistenceType.None && menu.Persistence == PersistenceType.None
                && lead.Persistence == PersistenceType.None && response.Persistence == PersistenceType.OnceEver
                && source.SpeakerGuid == menu.SpeakerGuid && response.SpeakerGuid != lead.SpeakerGuid
                && source.Links.Count == 3 && NormalLinks(source) && NormalLinks(menu)
                && !source.Links[0].PointsToGhost && !source.Links[1].PointsToGhost && source.Links[2].PointsToGhost
                && source.Links[0].ToNodeID == lead.NodeID && source.Links[1].ToNodeID == response.NodeID
                && source.Links[2].ToNodeID == menu.NodeID && Fallback(lead, menu) && Fallback(response, menu)
                && NoConditions(source) && NoEffects(lead) && NoEffects(response) && NoConditions(response)
                && gate != null && gate.Data.Parameters.Count == 1 && gate.Data.Parameters[0] == Role.Callistege.ToString()
                && Predicate(menu, "IsGlobalValue") != null && NoEffects(menu);
        }

        private void FindSurge(TalkNode source, List<TalkNode> comments, TalkNode menu)
        {
            if (!Topic(Repair.CatenaOomReaction) || comments.Count != 2 || menu == null
                || !SurgeEndpoints(source, comments[0], comments[1], menu)) return;
            TalkNode lead = comments[0], response = comments[1];
            if (Actor(lead) != Role.Callistege || Actor(response) != Role.Oom || Parent(response) != source
                || incoming[lead].Count != 2 || !HasAction(source, "ShutOffHolograms")) return;
            var setup = Parent(source) as TalkNode;
            var surge = Parent(setup) as PlayerResponseNode;
            if (setup == null || !Plain(setup) || setup.SpeakerGuid != source.SpeakerGuid || Only(setup, false) != source
                || !NoConditions(setup) || !NoEffects(setup) || !OnEntry(surge, "TidalSurge") || Only(surge, false) != setup) return;
            int history;
            if (!SameHistory(Predicate(surge, "HasConversationNodeBeenPlayed"), out history) || !nodes.ContainsKey(history)) return;
            var other = incoming[lead].Find(n => n != source) as TalkNode;
            if (other == null || other.SpeakerGuid != source.SpeakerGuid || !NormalLinks(other)
                || other.Links.Count != 2 || !other.Links.TrueForAll(l => l.PointsToGhost)
                || Target(other, 0) != lead || Target(other, 1) != menu) return;

            var choices = new List<Node>();
            foreach (FlowChartLink link in menu.Links)
            {
                Node option = nodes[link.ToNodeID];
                if (link.PointsToGhost || !(option is PlayerResponseNode)) return;
                choices.Add(option);
            }
            if (choices.Count < 2) return;
            Offer(Repair.CatenaOomReaction, delegate { edits.Surge = new SurgeRoute(source, lead, response, menu, choices); });
        }

        private bool WoundQuestion(PlayerResponseNode entry, TalkNode source, TalkNode menu)
        {
            if (entry == null || entry.Links.Count < 2 || !NormalLinks(entry) || !NoEffects(entry) || !NoConditions(entry)
                || Target(entry, entry.Links.Count - 1) != source || menu.SpeakerGuid != source.SpeakerGuid) return false;
            bool skill = false, global = false;
            for (int i = 0; i < entry.Links.Count - 1; i++)
            {
                var alternate = Target(entry, i) as TalkNode;
                if (alternate == null || alternate.SpeakerGuid != source.SpeakerGuid || Only(alternate, true) != menu
                    || !NoEffects(alternate)) return false;
                if (Predicate(alternate, "IsGlobalValue") != null) global = true;
                else if (Conditions(alternate, "IsPlayerSkillValue"))
                {
                    bool healing = false, nature = false;
                    foreach (ConditionalCall test in alternate.Conditionals.Components)
                    {
                        if (test.Not) return false;
                        healing |= test.Data.Parameters.Contains(CharacterStats.SkillType.TTON_Healing.ToString());
                        nature |= test.Data.Parameters.Contains(CharacterStats.SkillType.TTON_LoreNatural.ToString());
                    }
                    skill = healing && nature;
                }
                else return false;
            }
            return skill && global;
        }
    }
}
