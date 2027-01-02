// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.IO;
using System.Collections.Generic;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using ProjectTsunami.Runtime;
using Node = OEIFormats.FlowCharts.FlowChartNode;

namespace TidesMod.CompanionContent
{
    internal sealed partial class DialogueEdits
    {
        private HashSet<Node> addresses;
        private bool female;
        internal string Address(Node line, string text)
        {
            return addresses != null && line != null && addresses.Contains(line)
                ? WaywardAddress.Correct(text, female) : text;
        }

        // The only extra offer is an existing topic, resolved from this conversation.
        // Journal entries, skill rolls, rewards, and the epilogue remain game-owned.
        internal static DialogueEdits Wayward(ConversationData data, string file, DialogueEdits original)
        {
            if (string.IsNullOrEmpty(file) || data == null || data.ConversationType != ConversationType.Conversation
                || data.Nodes == null || data.Nodes.Count > 4096 || GameState.s_playerCharacter == null) return original;
            try
            {
                string hint = Key(file);
                bool mother = hint.EndsWith("mothertemaz", StringComparison.Ordinal);
                bool ghost = hint.EndsWith("daughtersfathomghostlywoman", StringComparison.Ordinal);
                bool son = hint.EndsWith("piquo", StringComparison.Ordinal);
                if (!mother && !ghost && !son && !hint.EndsWith("lossofself", StringComparison.Ordinal)) return original;
                bool woman = Conditionals.IsPlayerGender(Gender.Female);
                if (!woman && !Conditionals.IsPlayerGender(Gender.Male)) return original;
                if (!mother && woman != son) return original;
                var scope = new WaywardScope(woman);
                foreach (Node n in data.Nodes)
                {
                    if (n == null || n.Links == null || n.Conditionals == null || n.Conditionals.Components == null
                        || n.OnEnterScripts == null || n.OnExitScripts == null || scope.all.ContainsKey(n.NodeID)) return original;
                    scope.all.Add(n.NodeID, n);
                }
                if (mother) scope.Offers();
                else if (ghost) scope.Advice();
                else scope.Child(son);
                var patch = scope.patch;
                if (patch.Count == 0 && patch.addresses == null) return original;
                if (original == null) return patch;
                // An existing companion correction can own other parts of the chart.
                if (patch.reserved.Overlaps(original.reserved) || original.addresses != null) return original;
                foreach (Step change in patch.steps) original.Add(change);
                original.addresses = patch.addresses;
                original.female = woman;
                return original;
            }
            catch (Exception) { return original; } // Unsupported chart. No live changes during discovery.
        }

        private static string Key(string value)
        {
            return Path.GetFileNameWithoutExtension(value.Replace('\\', '/')).Replace("_", "").ToLowerInvariant();
        }

        private sealed class WaywardScope
        {
            internal readonly DialogueEdits patch = new DialogueEdits();
            internal readonly Dictionary<int, Node> all = new Dictionary<int, Node>();
            private readonly string gender, alternative;
            internal WaywardScope(bool woman)
            {
                patch.female = woman;
                gender = woman ? "Female" : "Male";
                alternative = woman ? "Male" : "Female";
            }

            private static int Global(string key) { return GlobalVariables.Instance.GetVariable(key); }

            private static ConditionalCall Test(ConditionalExpression expression, string method)
            {
                ConditionalCall result = null;
                foreach (var item in expression.Components)
                {
                    var call = item as ConditionalCall;
                    if (call == null || call.Not || !LocalDialogue.Api(call.Data, method) || call.Data.HasDifficultTaskAttribute) continue;
                    if (result != null) throw new InvalidDataException();
                    result = call;
                }
                return result;
            }

            private static string Argument(ConditionalCall call)
            {
                return call == null || call.Data.Parameters.Count != 1 ? "" : call.Data.Parameters[0];
            }

            private Node One(Predicate<Node> match)
            {
                Node result = null;
                foreach (var n in all.Values)
                    if (match(n))
                    {
                        if (result != null) throw new InvalidDataException();
                        result = n;
                    }
                return result;
            }

            private static bool Question(Node n)
            {
                var bank = n as BankNode;
                return bank != null && bank.BankNodePlayType == BankNodePlayType.FollowupPlayerQuestion
                    && bank.ChildNodeIDs.Count > 0 && n.Conditionals.Operator == LogicalOperator.And;
            }

            // Replace the expression on just this participant. Never patch IsPlayerGender globally.
            private void Change(Node node, ConditionalExpression group, ConditionalCall check, bool offer)
            {
                var before = node.Conditionals;
                var after = (ConditionalExpression)before.Clone();
                var branch = ReferenceEquals(group, before) ? after :
                    (ConditionalExpression)after.Components[before.Components.IndexOf(group)];
                int i = group.Components.IndexOf(check);
                var local = (ConditionalCall)branch.Components[i];
                if (ReferenceEquals(group.Components, branch.Components) || ReferenceEquals(check.Data.Parameters, local.Data.Parameters))
                    throw new InvalidDataException();
                if (offer) branch.Components.RemoveAt(i);
                else local.Data.Parameters[0] = gender;
                patch.Add(new Step {
                    Subject = node,
                    Before = delegate { return ReferenceEquals(node.Conditionals, before) && ReferenceEquals(group.Components[i], check); },
                    After = delegate { return ReferenceEquals(node.Conditionals, after); },
                    Set = delegate { node.Conditionals = after; },
                    Restore = delegate { if (ReferenceEquals(node.Conditionals, after)) node.Conditionals = before; }
                });
            }

            internal void Child(bool son)
            {
                string topic = son ? "questwaywardson" : "questwaywarddaughter";
                Node n = One(x => Question(x) && Key(Argument(Test(x.Conditionals, "IsQuestActive"))) == topic
                    && Argument(Test(x.Conditionals, "IsPlayerGender")) == alternative);
                if (n == null || !Conditionals.IsQuestActive(Argument(Test(n.Conditionals, "IsQuestActive")))) return;
                Change(n, n.Conditionals, Test(n.Conditionals, "IsPlayerGender"), false);
            }

            // Keep every other part of the disjunction and all Ashen Imitation conditions intact.
            internal void Advice()
            {
                Node grant = One(x => x.OnEnterScripts.Exists(c => LocalDialogue.Api(c.Data, "TriggerQuestAddendum")
                        && Key(c.Data.Parameters[0]) == "questwaywarddaughter")
                    && x.OnEnterScripts.Exists(c => LocalDialogue.Api(c.Data, "StartQuest")
                        && Key(c.Data.Parameters[0]) == "questashenimitation"));
                if (grant == null || !Conditionals.IsQuestActive(grant.OnEnterScripts.Find(
                    c => LocalDialogue.Api(c.Data, "TriggerQuestAddendum")).Data.Parameters[0])) return;
                foreach (Node n in all.Values)
                {
                    if (!(n is TalkNode) || n.Conditionals.Operator != LogicalOperator.And || n.Conditionals.Components.Count != 2) continue;
                    var or = n.Conditionals.Components[0] as ConditionalExpression;
                    if (or == null || or.Operator != LogicalOperator.Or || or.Components.Count != 2) continue;
                    var test = Test(or, "IsPlayerGender");
                    var check = Test(or, "IsGlobalValue");
                    if (Argument(test) == alternative && check != null && check.Data.Parameters[0] == "Quest_LossOfSelf_Resolution")
                        Change(n, or, test, false);
                }
                if (patch.Count > 1) throw new InvalidDataException();
            }


            private bool Links(Node n, Node to)
            {
                return n.Links.Exists(edge => edge.ToNodeID == to.NodeID && edge.FromNodeID == n.NodeID);
            }

            private Node Bank(string title, out string path)
            {
                var n = One(x => Question(x) && x.Conditionals.Components.Count == 1
                    && Key(Argument(Test(x.Conditionals, "IsQuestActive"))) == title);
                path = null;
                if (n == null || n.Links.Count != 1) return null;
                var answer = all[n.Links[0].ToNodeID] as BankNode;
                if (answer == null || answer.BankNodePlayType != BankNodePlayType.FollowupTalkNode || answer.Links.Count != 1) return null;
                var grant = all[answer.Links[0].ToNodeID] as TalkNode;
                if (grant == null || grant.OnEnterScripts.Count != 1 || !LocalDialogue.Api(grant.OnEnterScripts[0].Data, "StartQuest")) return null;
                path = Argument(Test(n.Conditionals, "IsQuestActive"));
                return path == grant.OnEnterScripts[0].Data.Parameters[0] ? n : null;
            }

            private void Offer(Node bank)
            {
                Node reply = all[bank.Links[0].ToNodeID];
                var old = reply.Links;
                var hidden = old[0] as DialogueLink;
                if (hidden == null || !hidden.PointsToGhost ||
                    hidden.QuestionNodeTextDisplay != DialogueLink.QuestionNodeDisplayType.ShowNever)
                    throw new InvalidDataException();
                var visible = (DialogueLink)hidden.Clone();
                if (ReferenceEquals(hidden, visible)) throw new InvalidDataException();
                // A repeat topic normally skips the grant line and its OnEnter. Present
                // the original offer on first acceptance so the journal starts natively.
                visible.QuestionNodeTextDisplay = DialogueLink.QuestionNodeDisplayType.ShowAlways;
                var shown = new List<FlowChartLink> { visible };
                patch.Add(new Step {
                    Subject = reply, Before = Match(reply, old), After = Match(reply, shown),
                    Set = delegate { reply.Links = shown; },
                    Restore = delegate {
                        if (!ReferenceEquals(reply.Links, shown)) return;
                        if (shown.Count == 1 && ReferenceEquals(shown[0], visible)) reply.Links = old;
                        else {
                            int index = shown.IndexOf(visible);
                            if (index >= 0) shown[index] = hidden;
                        }
                    }
                });
                Change(bank, bank.Conditionals, Test(bank.Conditionals, "IsQuestActive"), true);
            }

            internal void Offers()
            {
                string boy, girl;
                Node son = Bank("questwaywardson", out boy), daughter = Bank("questwaywarddaughter", out girl);
                if (son == null || daughter == null) return;
                bool enabled = NativeToolkit.AllowBothWayward;
                if (!enabled && !Conditionals.IsQuestStarted(patch.female ? boy : girl)) return;
                var opening = One(x => x is TalkNode && x.Conditionals.Components.Count == 1
                    && Argument(Test(x.Conditionals, "IsPlayerGender")) == gender && x.Links.Count > 1) as TalkNode;
                var hub = One(x => x is TalkNode && Links(x, son) && Links(x, daughter)) as TalkNode;
                if (opening == null || hub == null || opening.SpeakerGuid != hub.SpeakerGuid) return;
                patch.addresses = new HashSet<Node>();
                foreach (Node n in all.Values)
                {
                    var speaker = n as TalkNode;
                    if (speaker == null || speaker.SpeakerGuid != hub.SpeakerGuid || Test(n.Conditionals, "IsPlayerGender") != null) continue;
                    var state = n.Conditionals.Components.Count == 1 ? Test(n.Conditionals, "IsGlobalValue") : null;
                    if (n.OnEnterScripts.Exists(c => LocalDialogue.Api(c.Data, "StartQuest"))
                        || (state != null && state.Data.Parameters[0].StartsWith("Quest_Wayward", StringComparison.Ordinal))
                        || n == hub || (n.Links.Count == 0 && n.Conditionals.Components.Count == 0)
                        || Links(n,hub)) patch.addresses.Add(n);
                }
                // Keep native special greetings and late-game departures. Never resurrect a failed or completed quest.
                if (!enabled || Global("G_CurrentStage") != 2 || Global("Quest_WaywardDaughter_MotherTemazDied") != 0
                    || Global("a2201_FallingHouses_MotherTemaz") != 0) return;
                bool offerSon = !Conditionals.IsQuestStarted(boy) && Global("Quest_WaywardSon_Resolved") == 0
                    && Global("Quest_WaywardSon_State") == 0;
                bool offerDaughter = !Conditionals.IsQuestStarted(girl) && Global("Quest_WaywardDaughter_Resolved") == 0
                    && Global("Quest_WaywardDaughter_State") == 0 && Global("a2201_LossOfSelf_Dead") == 0
                    && Global("a2332_MachineShutDown") == 0 && Global("a2201_LossOfSelf_TalkedToHerAfterTurningOffMachine") == 0;
                if (offerSon) Offer(son);
                if (offerDaughter) Offer(daughter);
                if (!(patch.female ? offerSon : offerDaughter)) return;
                var other = patch.female ? son : daughter;
                if (Links(opening,other)) return;
                var links = new List<FlowChartLink> { new DialogueLink {
                    FromNodeID = opening.NodeID, ToNodeID = other.NodeID, RandomWeight = 1,
                    QuestionNodeTextDisplay = DialogueLink.QuestionNodeDisplayType.ShowNever,
                    TypeOfSuccess = SuccessType.None, PointsToGhost = false
                } };
                links.AddRange(opening.Links);
                patch.ReplaceLinks(opening, links);
            }
        }
    }
}
