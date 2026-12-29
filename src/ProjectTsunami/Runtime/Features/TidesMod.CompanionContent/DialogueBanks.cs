// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-016.02–06. Bank policy changes native selection mode only. The game evaluates each eligible child.
using System;
using System.Collections.Generic;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using Role = CompanionNames.Companions;
using Node = OEIFormats.FlowCharts.FlowChartNode;

namespace TidesMod.CompanionContent
{
    internal sealed partial class LocalDialogue
    {
        private readonly List<BankNode> attitudes = new List<BankNode>();
        private readonly List<BankNode> followups = new List<BankNode>();
        private readonly List<BankNode> lensGroups = new List<BankNode>();
        private readonly List<BankNode> lensFlags = new List<BankNode>();

        private void Cascade(BankNode bank)
        {
            foreach (int id in bank.ChildNodeIDs) edits.Watch((TalkNode)nodes[id]);
            edits.Cascade(bank);
        }

        private bool Attitude(TalkNode talk, string action)
        {
            return OnEntry(talk, action) && talk.OnEnterScripts[0].Data.Parameters.Count == 2
                && talk.OnEnterScripts[0].Data.Parameters[0] == Actor(talk).ToString();
        }

        private static bool SameActors(HashSet<Role> cast, Role a, Role b)
        {
            return cast.Count == 2 && cast.Contains(a) && cast.Contains(b);
        }

        private void FindBank(BankNode bank)
        {
            bool first = bank.BankNodePlayType == BankNodePlayType.PlayFirst;
            if ((!first && bank.BankNodePlayType != BankNodePlayType.FollowupTalkNode)
                || bank.IsInContainer || bank.ChildNodeIDs.Count < 2 || bank.Links.Count == 0
                || !NoEffects(bank) || !NormalLinks(bank) || !incoming[bank].TrueForAll(n => NormalLinks(n))) return;
            var members = new HashSet<Role>();
            var children = new List<TalkNode>();
            foreach (int id in bank.ChildNodeIDs)
            {
                var talk = nodes[id] as TalkNode;
                Role actor = Actor(talk);
                if (actor == Role.Invalid || !members.Add(actor) || talk.IsQuestionNode || !Plain(talk)
                    || talk.Links.Count != 0 || talk.PackageID != bank.PackageID
                    || (talk.Persistence != PersistenceType.None && talk.Persistence != PersistenceType.OnceEver)) return;
                children.Add(talk);
            }

            Node parent = Parent(bank);
            if (!first)
            {
                var questions = parent as BankNode;
                if (questions != null && questions.BankNodePlayType == BankNodePlayType.FollowupPlayerQuestion
                    && SameActors(members, Role.Aligern, Role.Callistege) && NoConditions(bank)
                    && children.TrueForAll(NoConditions) && OneTimeWrite(children[0]) && NoEffects(children[1])
                    && children[0].Persistence == PersistenceType.OnceEver && children[1].Persistence == PersistenceType.None)
                    followups.Add(bank);
                return;
            }

            bool oneShotEntry = parent is ScriptNode && ((ScriptNode)parent).Persistence == PersistenceType.OnceEver;
            if (oneShotEntry && NoEffects(parent) && Only(parent, false) == bank && NoConditions(bank)
                && members.Count == cast.Count && Conditions(parent, "IsInParty")
                && children.TrueForAll(c => NoConditions(c) && c.Persistence == PersistenceType.None)
                && CompleteGroup(parent, members) && bank.Links.Count == 1)
            {
                if (children.TrueForAll(NoEffects) && NoEffects(Target(bank, 0))) lensGroups.Add(bank);
                if (children.TrueForAll(OneTimeWrite) && OneTimeWrite(Target(bank, 0))
                    && UniqueWrites(children)) lensFlags.Add(bank);
                return;
            }

            if (Conditions(bank, "IsInParty") && CompleteGroup(bank, members)
                && Named(parent as TalkNode, Repair.JheremComments) && Parent(parent) is PlayerResponseNode
                && children.TrueForAll(c => c.Persistence == PersistenceType.None && (Gate(c) || NoConditions(c))
                    && (NoEffects(c) || Attitude(c, "AttitudeAbuse") || Attitude(c, "AttitudeImprovement")))
                && children.Exists(c => Attitude(c, "AttitudeAbuse"))
                && bank.Links.Exists(l => Actor(nodes[l.ToNodeID] as TalkNode) == Role.Oom))
            {
                attitudes.Add(bank);
                return;
            }
            if (!NoConditions(bank)) return;

            if (members.Count == cast.Count && children.TrueForAll(c => Gate(c) && NoEffects(c)
                && c.Persistence == PersistenceType.None) && parent is TalkNode
                && ((TalkNode)parent).Persistence == PersistenceType.OnceEver
                && bank.Links.TrueForAll(l => nodes[l.ToNodeID] is PlayerResponseNode))
                Offer(Repair.StichusComments, delegate { Cascade(bank); });

            if (members.Count == cast.Count && children.TrueForAll(c => (Gate(c) || NoConditions(c))
                && Attitude(c, "AttitudeAbuse")) && incoming[bank].Count > 0
                && incoming[bank].TrueForAll(n => n is PlayerResponseNode)
                && bank.Links.Count == 1 && Target(bank, 0).OnExitScripts.Exists(s => s != null && Api(s.Data, "KillCharacter")))
                Offer(Repair.StichusObjections, delegate { Cascade(bank); });

            if (members.Count + 1 == cast.Count && !members.Contains(Role.Matkina) && incoming[bank].Count > 0
                && incoming[bank].TrueForAll(n => Actor(n as TalkNode) == Role.Matkina && Predicate(n, "IsPartySize") != null)
                && Actor(Target(bank, 0) as TalkNode) == Role.Matkina
                && children.Exists(c => Actor(c) == Role.Erritis) && children.TrueForAll(c => NoConditions(c)
                    && c.Persistence == PersistenceType.None && (Actor(c) == Role.Erritis ? OneTimeWrite(c) : NoEffects(c))))
                Offer(Repair.MatkinaIntroduction, delegate { Cascade(bank); });

            // The recognition sequence deliberately retains first-match status.
            if (members.Count + 1 == cast.Count && !members.Contains(Role.Oom)
                && Actor(Target(bank, 0) as TalkNode) == Role.Oom && children.TrueForAll(Introduction)
                && incoming[bank].Exists(n => HasRecognitionPriority(n, bank, members)))
                Offer(Repair.OomFirstIntroductions, delegate { Cascade(bank); });
        }

        private static bool CompleteGroup(Node entry, HashSet<Role> members)
        {
            var waiting = new HashSet<Role>(members);
            foreach (ConditionalCall call in entry.Conditionals.Components)
            {
                if (call.Not || call.Operator != LogicalOperator.Or || call.Data.Parameters.Count != 1
                    || !Enum.IsDefined(typeof(Role), call.Data.Parameters[0])
                    || !waiting.Remove((Role)Enum.Parse(typeof(Role), call.Data.Parameters[0]))) return false;
            }
            return waiting.Count == 0;
        }

        private static bool UniqueWrites(List<TalkNode> talks)
        {
            var defined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TalkNode talk in talks)
                if (!defined.Add(talk.OnEnterScripts[0].Data.Parameters[0])) return false;
            return true;
        }

        private bool Introduction(TalkNode child)
        {
            if (child.Persistence != PersistenceType.None || child.Conditionals.Components.Count != 2
                || child.Conditionals.Operator != LogicalOperator.And || !(NoEffects(child) || OnEntry(child, "SetNPCThoughts")))
                return false;
            bool stored = false, unseen = false;
            foreach (ExpressionComponent part in child.Conditionals.Components)
            {
                var test = part as ConditionalCall;
                if (test == null || test.Not || test.Operator != LogicalOperator.And) return false;
                if (Api(test.Data, "IsCompanionStored") && test.Data.Parameters.Count == 1
                    && test.Data.Parameters[0] == Actor(child).ToString()) stored = true;
                if (Api(test.Data, "IsGlobalValue") && test.Data.Parameters.Count == 3
                    && test.Data.Parameters[1] == "EqualTo" && test.Data.Parameters[2] == "0") unseen = true;
            }
            return stored && unseen;
        }

        private bool HasRecognitionPriority(Node entry, BankNode intro, HashSet<Role> group)
        {
            BankNode earlier = Target(entry, 0) as BankNode;
            if (earlier == null || earlier == intro || earlier.BankNodePlayType != BankNodePlayType.PlayFirst
                || NoConditions(earlier) || earlier.ChildNodeIDs.Count != group.Count
                || earlier.Links.Count != 1 || intro.Links.Count != 1 || !incoming[intro].Contains(Target(earlier, 0))) return false;
            var remaining = new HashSet<Role>(group);
            foreach (int id in earlier.ChildNodeIDs)
            {
                var child = nodes[id] as TalkNode;
                if (!remaining.Remove(Actor(child)) || Predicate(child, "IsCompanionStored") == null) return false;
            }
            return remaining.Count == 0;
        }

        private void FinishGroups()
        {
            if (lensGroups.Count == 1 && lensFlags.Count == 1)
            {
                Offer(Repair.Comments, delegate { Cascade(lensGroups[0]); });
                Offer(Repair.LensesOomWitness, delegate { Cascade(lensFlags[0]); });
            }
            if (followups.Count == 2 && Parent(Parent(followups[0])) != null
                && Parent(Parent(followups[0])) == Parent(Parent(followups[1]))
                && Actor(nodes[followups[0].ChildNodeIDs[0]] as TalkNode) != Actor(nodes[followups[1].ChildNodeIDs[0]] as TalkNode))
                Offer(Repair.AligernCallistegeFollowups, delegate { foreach (BankNode item in followups) Cascade(item); });

            if (attitudes.Count > 1)
            {
                Node topic = Parent(Parent(Parent(attitudes[0])));
                var responses = new HashSet<Node>();
                foreach (BankNode group in attitudes) responses.Add(Parent(Parent(group)));
                if (topic != null && topic.Links.Count == responses.Count && responses.Count == attitudes.Count
                    && topic.Links.TrueForAll(l => responses.Contains(nodes[l.ToNodeID])))
                    Offer(Repair.JheremComments, delegate { foreach (BankNode item in attitudes) Cascade(item); });
            }
            FinishExchange();
        }
    }
}
