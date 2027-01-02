// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-016.02–06. Each complete exchange must finish before another speaker can be considered.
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
        private void FindEducation(TalkNode source, List<TalkNode> lines, TalkNode fallback)
        {
            if (!Topic(Repair.PiquoComments) || !Named(source, Repair.PiquoComments) || !OnEntry(source, "SetGlobalValue")
                || Actor(lines[0]) != Role.Aligern || Actor(lines[1]) != Role.Callistege
                || !lines.TrueForAll(t => NoConditions(t) && Attitude(t, "AttitudeImprovement"))
                || lines[0].OnEnterScripts[0].Data.Parameters[1] != lines[1].OnEnterScripts[0].Data.Parameters[1]) return;
            var task = Parent(source) as BankNode;
            if (task == null || task.BankNodePlayType != BankNodePlayType.FollowupPlayerQuestion
                || Outcome(task, SuccessType.Success) != source || Outcome(task, SuccessType.Failure) == null
                || !task.ChildNodeIDs.Exists(id => HasAction(nodes[id], "PerformTaskWithModifiers"))
                || !task.ChildNodeIDs.Exists(id => HasAction(nodes[id], "RetryTask"))) return;
            var reply = Only(lines[0], false) as TalkNode;
            if (reply == null || reply == fallback || reply != Only(lines[1], true) || reply.SpeakerGuid != source.SpeakerGuid
                || fallback.SpeakerGuid != source.SpeakerGuid || !NoEffects(reply) || !NoConditions(reply)
                || Only(reply, false) == null || Only(reply, false) != Only(fallback, true)) return;
            Sequence(Repair.PiquoComments, lines);
        }

        private void FindExchanges(TalkNode source, List<TalkNode> lines, TalkNode menu)
        {
            if (Actor(lines[0]) != Role.Callistege || Actor(lines[1]) != Role.Aligern
                || !NoEffects(source) || !lines.TrueForAll(t => NoConditions(t) && NoEffects(t))) return;
            var first = Only(lines[0], false) as TalkNode;
            var second = Only(lines[1], false) as TalkNode;
            if (first == null || second == null || first == second || first.SpeakerGuid != source.SpeakerGuid
                || second.SpeakerGuid != source.SpeakerGuid || Parent(first) != lines[0] || Parent(second) != lines[1]
                || first.IsQuestionNode || second.IsQuestionNode || !Plain(first) || !Plain(second)
                || !NoConditions(first) || !NoConditions(second) || Only(first, true) != menu || Only(second, true) != menu) return;

            Node entry = Parent(source);
            if (Named(source, Repair.OteroComments) && entry is PlayerResponseNode && OnEntry(entry, "RaisePlayerTide")
                && Conditions(entry, "IsGlobalValue") && menu.IsQuestionNode && OnEntry(first, "SetNPCThoughts") && NoEffects(second))
                Offer(Repair.OteroComments, delegate { edits.BeforeReturn(first, lines, 1); });

            if (Named(source, Repair.CasmeenMimeonComments) && entry is TalkNode && ((TalkNode)entry).Persistence == PersistenceType.OnceEver
                && OnEntry(entry, "SetNPCThoughts") && Predicate(entry, "IsGlobalValue") != null
                && NoEffects(first) && OnEntry(second, "SetNPCThoughts"))
                Offer(Repair.CasmeenMimeonComments, delegate { edits.BeforeReturn(first, lines, 1); });
        }

        private TalkNode opening;
        private List<TalkNode> openingLines, adviceLines;
        private bool ambiguous;

        private void FindAdvice(TalkNode source, List<TalkNode> lines)
        {
            if (!Topic(Repair.BeleazarComments) || !Named(source, Repair.BeleazarComments) || lines.Count != 2
                || source.Links.Count != lines.Count + 1 || source.Links[0].PointsToGhost || source.Links[1].PointsToGhost
                || Actor(lines[0]) != Role.Callistege || Actor(lines[1]) != Role.Aligern
                || !lines.TrueForAll(t => t.Persistence == PersistenceType.None && NoConditions(t))) return;
            var menu = Only(lines[1], true) as TalkNode;
            if (menu == null || !menu.IsQuestionNode || menu.SpeakerGuid != source.SpeakerGuid) return;
            if (NoEffects(source) && Target(source, lines.Count) == menu && Parent(lines[0]) == source
                && Parent(lines[1]) == source && OnEntry(lines[0], "SetGlobalValue") && NoEffects(lines[1]))
            {
                var recognition = Only(lines[0], false) as TalkNode;
                if (recognition == null || recognition.SpeakerGuid != source.SpeakerGuid
                    || recognition.IsQuestionNode || !NoConditions(recognition) || !NoEffects(recognition)) return;
                if (opening != null) ambiguous = true;
                opening = source;
                openingLines = lines;
            }
            else if (OnEntry(source, "SetGlobalValue") && Only(lines[0], true) == menu
                && lines.TrueForAll(t => NoEffects(t) && incoming[t].Count == 2))
            {
                var shared = incoming[lines[0]].Find(n => n != source) as TalkNode;
                if (shared == null || shared.SpeakerGuid != source.SpeakerGuid || !OnEntry(shared, "SetGlobalValue")
                    || !NormalLinks(shared) || shared.Links.Count != source.Links.Count) return;
                for (int i = 0; i < shared.Links.Count; i++)
                    if (!shared.Links[i].PointsToGhost || Target(shared, i) != Target(source, i)) return;
                if (adviceLines != null) ambiguous = true;
                adviceLines = lines;
            }
        }

        private void FinishExchange()
        {
            if (ambiguous || opening == null || adviceLines == null || Only(openingLines[1], true) != Only(adviceLines[0], true)) return;
            Offer(Repair.BeleazarComments, delegate {
                // Keep the immediate recognition reply with the intervention that earned it.
                edits.ExchangeFirstTwo(opening);
                openingLines.Reverse();
                edits.Sequence(openingLines);
                edits.Sequence(adviceLines);
            });
        }
    }
}
