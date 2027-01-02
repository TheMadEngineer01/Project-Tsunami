// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-011, TSU-016.02–06. Discover compatible reaction suffixes, preserving native order and all fallbacks.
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
        private void FindFork(Node node)
        {
            if (node.IsInContainer || !Plain(node) || !NormalLinks(node)) return;
            var source = node as TalkNode;
            if (source != null && source.IsQuestionNode) return;
            var lines = new List<TalkNode>();
            var seen = new HashSet<Role>();
            for (int i = 0; i < node.Links.Count; i++)
            {
                var next = Target(node, i) as TalkNode;
                Role actor = Actor(next);
                if (actor == Role.Invalid || next.IsQuestionNode || actor == Actor(source)) break;
                if (next.PackageID != node.PackageID || !seen.Add(actor) || !Plain(next) || !NormalLinks(next)) return;
                lines.Add(next);
            }

            if (lines.Count < 2 || incoming[node].Count == 0) return;
            if (source != null && NoConditions(source))
            {
                FindAssistance(source, lines);
                FindAdvice(source, lines);
            }
            for (int i = 0; i < lines.Count; i++) if (node.Links[i].PointsToGhost) return;
            Node fallback = Target(node, lines.Count);
            TalkNode menu = fallback as TalkNode;
            if (source != null && node.Links.Count == lines.Count + 1 && menu != null && menu.IsQuestionNode)
                FindSurge(source, lines, menu);
            if (!lines.TrueForAll(t => Parent(t) == node)) return;
            if (node is ScriptNode)
            {
                if (Conditions(node, "IsInParty") && NoEffects(node) && node.Links.Count == lines.Count + 1
                    && node.Links[lines.Count].PointsToGhost) FindGesture(lines);
                return;
            }
            if (source == null || !NoConditions(source) || !lines.TrueForAll(t => t.Persistence == PersistenceType.None)) return;
            PlayerResponseNode choice = Parent(source) as PlayerResponseNode;
            if (node.Links.Count == lines.Count)
            {
                if (lines.Count == cast.Count && lines.TrueForAll(t => NoConditions(t) && t.Links.Count == 0 && OnExit(t, "SetFXState"))
                    && HasAction(source, "SetFXState") && HasAction(source, "AudioEvent2D")
                    && OnEntry(choice, "ConsumeAction") && Only(choice, false) == source && SameAnimation(lines))
                    Sequence(Repair.StatueMusicComments, lines);
                return;
            }

            if (node.Links.Count != lines.Count + 1 || menu == null) return;
            if (lines.Count == 2)
            {
                FindExchanges(source, lines, menu);
                FindEducation(source, lines, menu);
            }
            if (Topic(Repair.PeerlessBowComments) && lines.Count == cast.Count
                && OnEntry(source, "PlayAnimation") && HasAction(choice, "RaisePlayerTide") && HasAction(choice, "LowerPlayerTide")
                && Only(choice, false) == source && lines.TrueForAll(c => NoConditions(c) && (NoEffects(c) || OnEntry(c, "SetNPCThoughts"))))
            {
                var continuation = Only(lines[0], false) as TalkNode;
                if (continuation != null && continuation != menu && continuation.SpeakerGuid == source.SpeakerGuid
                    && lines.TrueForAll(t => Only(t, t != lines[0]) == continuation))
                    Sequence(Repair.PeerlessBowComments, lines);
            }

            if (!menu.IsQuestionNode || !source.Links[lines.Count].PointsToGhost || !Plain(menu)
                || !lines.TrueForAll(t => Only(t, true) == menu)) return;

            if (source.Persistence == PersistenceType.OnceEver && Parent(source) is TalkNode
                && NoEffects(source) && Named(source, Repair.DeathOfRisComments)
                && OnEntry(lines[0], "AIBehaviorFaceAway") && Gate(lines[0])
                && lines.TrueForAll(t => t == lines[0] || (NoEffects(t) && NoConditions(t))))
                Sequence(Repair.DeathOfRisComments, lines);

            if (source.Persistence != PersistenceType.None) return;
            if (OnEntry(source, "DamagePlayerStatPool") && OnceChoice(choice) && HasAction(choice, "RaisePlayerTide")
                && Only(choice, false) == source && lines.TrueForAll(t => NoEffects(t) && (NoConditions(t) || Gate(t)))
                && lines.Count == cast.Count && lines.Exists(Gate)) Sequence(Repair.EnergyShieldComments, lines);

            if (HasAction(source, "GivePlayerDropset") && OnceChoice(choice) && OnEntry(choice, "PerformTaskWithModifiers")
                && Outcome(choice, SuccessType.Success) == source && lines.Count == cast.Count
                && lines.TrueForAll(t => NoConditions(t) && OnExit(t, "FocusOnObject")))
                Sequence(Repair.GoopRetrievalComments, lines);

            if (!NoEffects(source) || !lines.TrueForAll(NoEffects)) return;

            if (lines.Count == cast.Count && incoming[source].Count > 1 && lines.TrueForAll(NoConditions)
                && incoming[source].TrueForAll(n => n is TalkNode && n.Links.Count == 1 && NoEffects(n) && NoConditions(n))
                && source.SpeakerGuid == Guid.Empty) Sequence(Repair.DamagedPeerlessDroneComments, lines);

            if (!OnceChoice(choice)) return;
            if (Predicate(choice, "HasConversationNodeBeenPlayed") != null && Only(choice, false) == source
                && NoEffects(choice) && Gate(lines[0]) && lines.TrueForAll(c => c == lines[0] || NoConditions(c))
                && source.SpeakerGuid == menu.SpeakerGuid)
                Sequence(Repair.DevourerComments, lines);
            if (Parent(choice) != menu || !NoEffects(choice) || !NoConditions(choice)
                || !NoConditions(menu) || !NoEffects(menu) || source.SpeakerGuid != menu.SpeakerGuid) return;

            if (Actor(source) == Role.Erritis && Only(choice, false) == source && lines.TrueForAll(NoConditions)
                && menu.Links.TrueForAll(l => nodes[l.ToNodeID] is PlayerResponseNode))
                Sequence(Repair.ErritisStageTwoComments, lines);
            if (SameActors(seen, Role.Aligern, Role.Callistege) && Actor(lines[0]) == Role.Callistege)
            {
                if (source.SpeakerGuid == Guid.Empty && Only(choice, false) == source
                    && Predicate(lines[0], "IsGlobalValue") != null && NoConditions(lines[1]))
                    Sequence(Repair.LazaretDoorComments, lines);
                if (source.SpeakerGuid != Guid.Empty && lines.TrueForAll(NoConditions) && WoundQuestion(choice, source, menu))
                    Sequence(Repair.BloomPatrolComments, lines);
            }
        }

        private static bool SameAnimation(List<TalkNode> lines)
        {
            var reference = lines[0].OnExitScripts[0].Data.Parameters;
            return reference.Count == 2 && lines.TrueForAll(t => {
                var values = t.OnExitScripts[0].Data.Parameters;
                return values.Count == 2 && values[0] == reference[0] && values[1] == reference[1];
            });
        }

        private void Sequence(Repair key, List<TalkNode> lines)
        {
            Offer(key, delegate { edits.Sequence(lines); });
        }

        private void FindGesture(List<TalkNode> lines)
        {
            if (!Topic(Repair.GreenObeliskComments) || lines.Count != cast.Count || Actor(lines[0]) != Role.Erritis
                || !lines.TrueForAll(t => t.Persistence == PersistenceType.OnceEver && NoEffects(t)
                    && (NoConditions(t) || Gate(t)))) return;
            var menu = Only(lines[1], true) as TalkNode;
            if (menu == null || !menu.IsQuestionNode || !lines.TrueForAll(t => t == lines[0] || Only(t, true) == menu)) return;
            var gesture = Only(lines[0], false) as TalkNode;
            var question = Only(gesture, false) as TalkNode;
            if (!OnEntry(gesture, "FocusOnObject") || Parent(gesture) != lines[0] || Actor(question) != Role.Erritis
                || Parent(question) != gesture || !NoEffects(question) || !NoConditions(question)
                || !NormalLinks(question) || question.Links.Count < 2) return;

            var endings = new List<TalkNode>();
            foreach (FlowChartLink edge in question.Links)
            {
                var choice = nodes[edge.ToNodeID] as PlayerResponseNode;
                var ending = Only(choice, false) as TalkNode;
                if (choice == null || Parent(choice) != question || Actor(ending) != Role.Erritis
                    || Parent(ending) != choice || !NoEffects(ending) || !NoConditions(ending)
                    || Only(ending, true) != menu || !(OnEntry(choice, "AttitudeImprovement") || OnEntry(choice, "RaisePlayerTide"))) return;
                endings.Add(ending);
            }
            Offer(Repair.GreenObeliskComments, delegate {
                // Only after a real choice and its reply. Never connect the question directly to the next speaker.
                var suffix = lines.GetRange(1, lines.Count - 1);
                foreach (TalkNode ending in endings) edits.BeforeReturn(ending, suffix, 0);
                edits.Sequence(suffix);
            });
        }

        private void FindAssistance(TalkNode source, List<TalkNode> lines)
        {
            if (!Topic(Repair.ForemanAssistanceComments) || lines.Count != 2 || !OnEntry(source, "AudioEvent2D")
                || source.Persistence != PersistenceType.OnceEver || Actor(lines[0]) != Role.Aligern || Actor(lines[1]) != Role.Callistege
                || !lines.TrueForAll(t => Gate(t) && OneTimeWrite(t) && t.Persistence == PersistenceType.OnceEver
                    && t.Links.Count > 1 && t.Links.TrueForAll(l => l.PointsToGhost)
                    && incoming[t].Count == 2 && incoming[t].TrueForAll(n => OnEntry(n, "AudioEvent2D") && Parent(n) == Parent(source)))
                || !UniqueWrites(lines)) return;
            var task = Parent(source) as BankNode;
            var continuation = Target(lines[0], 0) as BankNode;
            if (task == null || Predicate(task, "IsQuestActive") == null || continuation == null
                || continuation.BankNodePlayType != BankNodePlayType.PlayAll || lines[0].Links.Count != lines[1].Links.Count) return;
            for (int i = 0; i < lines[0].Links.Count; i++) if (Target(lines[0], i) != Target(lines[1], i)) return;
            foreach (Node origin in incoming[lines[0]])
                if (Target(origin, 1) != lines[1] || Target(origin, 2) != continuation) return;
            Sequence(Repair.ForemanAssistanceComments, lines);
        }
    }
}
