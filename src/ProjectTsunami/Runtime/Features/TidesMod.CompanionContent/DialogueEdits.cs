// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-016.03–05. Only mutate at entry, never amend a shared link or condition list in place.
using System;
using System.Collections.Generic;
using System.Globalization;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using Node = OEIFormats.FlowCharts.FlowChartNode;

namespace TidesMod.CompanionContent
{
    internal sealed partial class DialogueEdits
    {
        private sealed class Step
        {
            internal Node Subject;
            internal Func<bool> Before, After;
            internal Action Set, Restore;
        }
        internal readonly List<Repair> Keys = new List<Repair>();
        private readonly List<Step> steps = new List<Step>();
        private readonly HashSet<Node> reserved = new HashSet<Node>();
        private readonly Dictionary<TalkNode, Func<bool>> participants = new Dictionary<TalkNode, Func<bool>>();
        internal SurgeRoute Surge;
        internal int Count { get { return steps.Count; } }
        private int written;
        private bool committed, released;

        private void Add(Step step)
        {
            if (committed || released || !reserved.Add(step.Subject)) throw new InvalidOperationException();
            steps.Add(step);
        }

        // Include read-only participants such as the last speaker. A live lookup by number
        // alone cannot detect a replacement node or an actor change on the same object.
        internal void Watch(TalkNode talk)
        {
            if (talk == null || participants.ContainsKey(talk)) return;
            var speaker = talk.SpeakerGuid;
            var listener = talk.ListenerGuid;
            var persistence = talk.Persistence;
            var conditions = talk.Conditionals;
            var enter = talk.OnEnterScripts;
            var exit = talk.OnExitScripts;
            var update = talk.OnUpdateScripts;
            int identity = talk.NodeID;
            int onEnter = enter == null ? 0 : enter.Count, onExit = exit == null ? 0 : exit.Count;
            int onUpdate = update == null ? 0 : update.Count;
            participants.Add(talk, delegate {
                return talk.NodeID == identity && talk.SpeakerGuid == speaker && talk.ListenerGuid == listener
                    && talk.Persistence == persistence && ReferenceEquals(talk.Conditionals, conditions)
                    && ReferenceEquals(talk.OnEnterScripts, enter) && (enter == null || onEnter == enter.Count)
                    && ReferenceEquals(talk.OnExitScripts, exit) && (exit == null || onExit == exit.Count)
                    && ReferenceEquals(talk.OnUpdateScripts, update) && (update == null || onUpdate == update.Count);
            });
        }

        private bool Present(Func<Node, bool> current)
        {
            foreach (var participant in participants)
                if (!current(participant.Key) || !participant.Value()) return false;
            return true;
        }

        internal void Cascade(BankNode bank)
        {
            BankNodePlayType original = bank.BankNodePlayType;
            List<int> members = bank.ChildNodeIDs;
            int[] order = members.ToArray();
            Func<bool> unchanged = delegate {
                if (!ReferenceEquals(bank.ChildNodeIDs, members) || members.Count != order.Length) return false;
                for (int i = 0; i < order.Length; i++) if (order[i] != members[i]) return false;
                return true;
            };
            Add(new Step {
                Subject = bank,
                Before = delegate { return unchanged() && bank.BankNodePlayType == original; },
                After = delegate { return unchanged() && bank.BankNodePlayType == BankNodePlayType.PlayAll; },
                Set = delegate { bank.BankNodePlayType = BankNodePlayType.PlayAll; },
                Restore = delegate { if (bank.BankNodePlayType == BankNodePlayType.PlayAll) bank.BankNodePlayType = original; }
            });
        }

        internal void History(PlayerResponseNode response, ConditionalCall history, TalkNode failure)
        {
            Watch(failure);
            var original = response.Conditionals;
            var changed = (ConditionalExpression)original.Clone();
            var call = (ConditionalCall)changed.Components[0];
            if (ReferenceEquals(history, call) || ReferenceEquals(history.Data, call.Data)
                || ReferenceEquals(history.Data.Parameters, call.Data.Parameters)) throw new InvalidOperationException();
            string missing = history.Data.Parameters[1];
            string scope = history.Data.Parameters[0];
            string reference = failure.NodeID.ToString(CultureInfo.InvariantCulture);
            call.Data.Parameters[1] = reference;
            Func<bool> owned = delegate {
                return ReferenceEquals(response.Conditionals, changed) && changed.Components.Count == 1
                    && ReferenceEquals(changed.Components[0], call) && !call.Not && call.Data.Parameters.Count == 2
                    && call.Data.Parameters[0] == scope && call.Data.Parameters[1] == reference;
            };
            Add(new Step {
                Subject = response,
                Before = delegate { return ReferenceEquals(response.Conditionals, original)
                    && ReferenceEquals(original.Components[0], history) && history.Data.Parameters[1] == missing; },
                After = owned,
                Set = delegate { response.Conditionals = changed; },
                Restore = delegate {
                    if (owned()) response.Conditionals = original;
                    else if (ReferenceEquals(response.Conditionals, changed) && call.Data.Parameters.Count == 2
                        && call.Data.Parameters[0] == scope && call.Data.Parameters[1] == reference)
                        call.Data.Parameters[1] = missing;
                }
            });
        }

        internal void Sequence(List<TalkNode> sequence)
        {
            for (int i = 0; i + 1 < sequence.Count; i++) BeforeReturn(sequence[i], sequence, i + 1);
        }

        internal void BeforeReturn(Node source, List<TalkNode> sequence, int start)
        {
            Watch(source as TalkNode);
            var replacement = new List<FlowChartLink>();
            var seen = new HashSet<int>();
            foreach (FlowChartLink native in source.Links) seen.Add(native.ToNodeID);
            for (int i = start; i < sequence.Count; i++)
            {
                TalkNode target = sequence[i];
                Watch(target);
                if (source.NodeID == target.NodeID || !seen.Add(target.NodeID)) throw new InvalidOperationException();
                replacement.Add(new DialogueLink {
                    FromNodeID = source.NodeID, ToNodeID = target.NodeID, RandomWeight = 1,
                    QuestionNodeTextDisplay = DialogueLink.QuestionNodeDisplayType.ShowNever,
                    TypeOfSuccess = SuccessType.None, PointsToGhost = false
                });
            }
            replacement.AddRange(source.Links);
            ReplaceLinks(source, replacement);
        }

        internal void ExchangeFirstTwo(Node source)
        {
            Watch(source as TalkNode);
            var replacement = new List<FlowChartLink>(source.Links);
            replacement[0] = source.Links[1];
            replacement[1] = source.Links[0];
            ReplaceLinks(source, replacement);
        }

        private static Func<bool> Match(Node owner, List<FlowChartLink> list)
        {
            var snapshot = list.ToArray();
            int[] destinations = list.ConvertAll<int>(delegate(FlowChartLink link) { return link.ToNodeID; }).ToArray();
            return delegate {
                if (!ReferenceEquals(owner.Links, list) || list.Count != snapshot.Length) return false;
                for (int i = 0; i < snapshot.Length; i++)
                    if (!ReferenceEquals(list[i], snapshot[i]) || list[i].FromNodeID != owner.NodeID
                        || list[i].ToNodeID != destinations[i]) return false;
                return true;
            };
        }

        private void ReplaceLinks(Node source, List<FlowChartLink> replacement)
        {
            List<FlowChartLink> original = source.Links;
            var owned = Match(source, replacement);
            var introduced = replacement.GetRange(0, replacement.Count - original.Count);
            var first = replacement[0];
            var second = replacement.Count > 1 ? replacement[1] : null;
            Add(new Step {
                Subject = source, Before = Match(source, original), After = owned,
                Set = delegate { source.Links = replacement; },
                Restore = delegate {
                    if (!ReferenceEquals(source.Links, replacement)) return;
                    if (owned()) { source.Links = original; return; }
                    // Another writer changed our list. Undo only our own additions or swap.
                    if (introduced.Count != 0)
                        replacement.RemoveAll(item => introduced.Exists(added => ReferenceEquals(added, item)));
                    else if (replacement.Count >= 2 && ReferenceEquals(replacement[0], first)
                        && ReferenceEquals(replacement[1], second)) { replacement[0] = second; replacement[1] = first; }
                }
            });
        }

        internal bool Apply(Func<Node, bool> current)
        {
            if (released) return false;
            if (committed) return Valid(current);
            try
            {
                if (!Present(current)) return false;
                foreach (Step step in steps)
                    if (!current(step.Subject) || !step.Before()) return false;
                if (Surge != null && !Surge.Valid(current)) return false;
                foreach (Step step in steps)
                {
                    written++;
                    step.Set();
                    if (!current(step.Subject) || !step.After()) return false;
                }
                committed = true;
                return true;
            }
            finally { if (!committed) Release(); }
        }

        internal bool Valid(Func<Node, bool> current)
        {
            if (!committed || released || !Present(current)) return false;
            foreach (Step step in steps)
                if (!current(step.Subject) || !step.After()) return false;
            return Surge == null || Surge.Valid(current);
        }

        internal bool Release()
        {
            if (released) return true;
            released = true;
            bool clean = true;
            while (written > 0)
            {
                Step step = steps[--written];
                try { step.Restore(); if (!step.Before()) clean = false; }
                catch (Exception) { clean = false; }
            }
            steps.Clear();
            reserved.Clear();
            participants.Clear();
            Surge = null;
            return clean;
        }
    }
}
