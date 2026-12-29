// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-011, TSU-016.01–05. All relationships and actor identities are local to the active chart.
using System;
using System.Collections.Generic;
using System.IO;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using Role = CompanionNames.Companions;
using Node = OEIFormats.FlowCharts.FlowChartNode;

namespace TidesMod.CompanionContent
{
    // Existing user-facing preference names, independent of the game's resource keys.
    internal enum Repair
    {
        Comments, JheremComments, StichusComments, StichusObjections, MatkinaIntroduction,
        AligernCallistegeFollowups, LensesOomWitness, OomFirstIntroductions, LazaretDoorComments,
        DamagedPeerlessDroneComments, EnergyShieldComments, GoopRetrievalComments, GreenObeliskComments,
        PeerlessBowComments, ForemanAssistanceComments, StatueMusicComments, BeleazarComments,
        DevourerComments, OteroComments, CasmeenMimeonComments, DeathOfRisComments, PiquoComments,
        KholnVillageDialogue, ErritisStageTwoComments, BloomPatrolComments, CatenaOomReaction
    }

    internal sealed partial class LocalDialogue
    {
        private readonly Dictionary<int, Node> nodes = new Dictionary<int, Node>();
        private readonly Dictionary<Node, List<Node>> incoming = new Dictionary<Node, List<Node>>();
        private readonly Dictionary<Guid, Role> cast = new Dictionary<Guid, Role>();
        private readonly Dictionary<Guid, string> names = new Dictionary<Guid, string>();
        private readonly string file;
        private readonly string subject;
        private readonly ConversationData data;
        private readonly HashSet<Repair> enabled;
        private readonly DialogueEdits edits = new DialogueEdits();
        private readonly Dictionary<Repair, List<Action>> candidates = new Dictionary<Repair, List<Action>>();

        private LocalDialogue(ConversationData source, string filename, HashSet<Repair> settings)
        {
            data = source;
            enabled = settings;
            file = filename.Replace('\\', '/');
            subject = Path.GetFileNameWithoutExtension(file);
        }

        internal static DialogueEdits Discover(ConversationData source, string filename, HashSet<Repair> settings)
        {
            if (source == null || source.ConversationType != ConversationType.Conversation
                || source.Nodes == null || source.Nodes.Count < 2 || source.Nodes.Count > 4096
                || source.CharacterMappings == null || source.CharacterMappings.Count > 256
                || string.IsNullOrEmpty(filename) || settings == null || settings.Count == 0) return null;
            var local = new LocalDialogue(source, filename, settings);
            if (!local.Index()) return null;
            if (local.cast.Count >= 2)
            {
                foreach (Node node in source.Nodes)
                {
                    var bank = node as BankNode;
                    if (bank != null) local.FindBank(bank);
                    else if (node.Links.Count >= 2 && (node is TalkNode || node is ScriptNode))
                        local.FindFork(node);
                }
            }
            if (settings.Contains(Repair.KholnVillageDialogue) && local.Topic(Repair.KholnVillageDialogue))
                local.FindMissingHistory();
            local.FinishGroups();
            return local.Resolve();
        }

        private bool Index()
        {
            var roles = new HashSet<Role>();
            foreach (ConversationData.CharacterMapping map in data.CharacterMappings)
            {
                if (map == null || map.Guid == Guid.Empty || names.ContainsKey(map.Guid)
                    || string.IsNullOrEmpty(map.InstanceTag)) return false;
                names.Add(map.Guid, map.InstanceTag);
                // The native speaker vector is not in enumeration order. Never index it by actor ID.
                if (Array.IndexOf(CompanionSpeakers.s_companionSpeakers, map.Guid.ToString()) < 0) continue;
                string tag = map.InstanceTag;
                if (tag.StartsWith("Companion_", StringComparison.OrdinalIgnoreCase)
                    || tag.StartsWith("NPC_", StringComparison.OrdinalIgnoreCase))
                    tag = tag.Substring(tag.IndexOf('_') + 1);
                if (!Enum.IsDefined(typeof(Role), tag)) return false;
                Role actor = (Role)Enum.Parse(typeof(Role), tag);
                if (actor == Role.Invalid || !roles.Add(actor)) return false;
                cast.Add(map.Guid, actor);
            }

            var lists = new HashSet<List<FlowChartLink>>();
            var children = new HashSet<int>();
            foreach (Node node in data.Nodes)
            {
                if (node == null || node.NodeID < 0 || node.NodeID >= data.NextNodeID || nodes.ContainsKey(node.NodeID)
                    || node.Links == null || node.Links.Count > 256 || !lists.Add(node.Links)
                    || node.Conditionals == null || node.Conditionals.Components == null
                    || node.OnEnterScripts == null || node.OnExitScripts == null || node.OnUpdateScripts == null) return false;
                nodes.Add(node.NodeID, node);
                incoming.Add(node, new List<Node>());
            }
            var targets = new HashSet<int>();
            foreach (Node node in data.Nodes)
            {
                targets.Clear();
                foreach (FlowChartLink edge in node.Links)
                {
                    Node target;
                    if (edge == null || edge.GetType() != typeof(DialogueLink) || edge.FromNodeID != node.NodeID
                        || !targets.Add(edge.ToNodeID) || !nodes.TryGetValue(edge.ToNodeID, out target)
                        || target.IsInContainer) return false;
                    incoming[target].Add(node);
                }
                BankNode bank = node as BankNode;
                if (bank == null) continue;
                if (bank.ChildNodeIDs == null || bank.ChildNodeIDs.Count > 256) return false;
                foreach (int id in bank.ChildNodeIDs)
                {
                    Node child;
                    if (!children.Add(id) || !nodes.TryGetValue(id, out child) || child.ContainerNodeID != node.NodeID)
                        return false;
                }
            }
            foreach (Node node in data.Nodes)
                if (node.IsInContainer != children.Contains(node.NodeID)) return false;
            return true;
        }

        // A human-readable subject is a hint only. A match still requires a unique native behavior.
        // Do not store a game filename, scene catalogue, external ID, translated text or game data hash.
        private bool Topic(Repair repair)
        {
            string title = (repair == Repair.Comments ? Repair.LensesOomWitness : repair).ToString();
            // Compound titles describe the scene as well as the interaction. Use its subject noun.
            if (repair == Repair.BloomPatrolComments) title = "Patrol";
            if (repair == Repair.DamagedPeerlessDroneComments) title = "Drone";
            int end = 1;
            while (end < title.Length && char.IsLower(title[end])) end++;
            return subject.IndexOf(title.Substring(0, end), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool Named(TalkNode talk, Repair repair)
        {
            string name;
            if (talk == null || !names.TryGetValue(talk.SpeakerGuid, out name)) return false;
            string compact = name.Replace(" ", "").Replace("-", "").Replace("_", "");
            string label = repair.ToString();
            return compact.Length >= 4 && label.IndexOf(compact, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Offer(Repair key, Action prepare)
        {
            if (!enabled.Contains(key) || !Topic(key)) return;
            List<Action> matches;
            if (!candidates.TryGetValue(key, out matches)) candidates.Add(key, matches = new List<Action>());
            matches.Add(prepare);
        }

        private DialogueEdits Resolve()
        {
            foreach (KeyValuePair<Repair, List<Action>> pair in candidates)
            {
                if (pair.Value.Count != 1) return null;
                pair.Value[0]();
                edits.Keys.Add(pair.Key);
            }
            return edits.Keys.Count == 0 ? null : edits;
        }

        private Role Actor(TalkNode talk)
        {
            Role actor;
            return talk != null && cast.TryGetValue(talk.SpeakerGuid, out actor) ? actor : Role.Invalid;
        }

        private Node Target(Node source, int index)
        {
            return source != null && index >= 0 && index < source.Links.Count
                ? nodes[source.Links[index].ToNodeID] : null;
        }

        private Node Parent(Node target)
        {
            return target != null && incoming[target].Count == 1 ? incoming[target][0] : null;
        }

        private static bool Plain(Node node)
        {
            var talk = node as TalkNode;
            var dialogue = node as DialogueNode;
            if (dialogue == null || dialogue.IsTempText || dialogue.NotSkippable || dialogue.NoPlayRandomWeight != 0
                || dialogue.PlayType != PlayType.Normal || dialogue.DisplayType != DisplayType.Conversation) return false;
            return talk == null || (talk.ListenerGuid == SpecialCharacterInstanceID.PlayerGuid
                && talk.AdditionalSpeaker1Guid == Guid.Empty && talk.AdditionalSpeaker2Guid == Guid.Empty
                && talk.AdditionalSpeaker3Guid == Guid.Empty && string.IsNullOrEmpty(talk.ActorDirection));
        }

        private static bool PlainLink(FlowChartLink edge, SuccessType outcome)
        {
            var link = edge as DialogueLink;
            return link != null && link.GetType() == typeof(DialogueLink) && link.RandomWeight == 1
                && link.QuestionNodeTextDisplay == DialogueLink.QuestionNodeDisplayType.ShowNever
                && link.TypeOfSuccess == outcome;
        }

        private static bool NormalLinks(Node node)
        {
            if (node == null) return false;
            foreach (FlowChartLink edge in node.Links) if (!PlainLink(edge, SuccessType.None)) return false;
            return true;
        }

        private Node Only(Node source, bool ghost)
        {
            return source != null && source.Links.Count == 1 && source.Links[0].PointsToGhost == ghost
                && NormalLinks(source) ? Target(source, 0) : null;
        }

        private static bool NoConditions(Node node)
        {
            return node != null && node.Conditionals.Operator == LogicalOperator.And && node.Conditionals.Components.Count == 0;
        }

        private static bool NoEffects(Node node)
        {
            return node != null && node.OnUpdateScripts.Count == 0 && node.OnEnterScripts.Count == 0 && node.OnExitScripts.Count == 0;
        }

        // Compare callable API names with native, in-memory metadata. Never invoke a predicate during discovery.
        internal static bool Api(ScriptCallData call, string method)
        {
            if (call == null || call.Parameters == null || string.IsNullOrEmpty(call.FullName)) return false;
            int split = call.FullName.IndexOf(' '), open = call.FullName.IndexOf('(');
            if (split < 1 || open != split + method.Length + 1 || !call.FullName.EndsWith(")", StringComparison.Ordinal)
                || string.CompareOrdinal(call.FullName, split + 1, method, 0, method.Length) != 0) return false;
            int count = call.FullName.Length == open + 2 ? 0 : 1;
            for (int i = open + 1; i < call.FullName.Length; i++) if (call.FullName[i] == ',') count++;
            return count == call.Parameters.Count;
        }

        private static bool Script(List<ScriptCall> scripts, string method)
        {
            return scripts.Count == 1 && scripts[0] != null && Api(scripts[0].Data, method);
        }

        private static bool OnEntry(Node node, string method)
        {
            return node != null && node.OnUpdateScripts.Count == 0 && node.OnExitScripts.Count == 0
                && Script(node.OnEnterScripts, method);
        }

        private static bool OnExit(Node node, string method)
        {
            return node != null && node.OnUpdateScripts.Count == 0 && node.OnEnterScripts.Count == 0
                && Script(node.OnExitScripts, method);
        }

        private static bool HasAction(Node node, string method)
        {
            if (node != null)
                foreach (ScriptCall call in node.OnEnterScripts) if (call != null && Api(call.Data, method)) return true;
            return false;
        }

        private static ConditionalCall Predicate(Node node, string method)
        {
            if (node == null || node.Conditionals.Operator != LogicalOperator.And || node.Conditionals.Components.Count != 1) return null;
            var call = node.Conditionals.Components[0] as ConditionalCall;
            return call != null && !call.Not && Api(call.Data, method) && !call.Data.HasDifficultTaskAttribute ? call : null;
        }

        private static bool Conditions(Node node, string method)
        {
            if (node == null || node.Conditionals.Components.Count == 0) return false;
            foreach (ExpressionComponent item in node.Conditionals.Components)
            {
                var call = item as ConditionalCall;
                if (call == null || !Api(call.Data, method)) return false;
            }
            return true;
        }

        private bool Gate(TalkNode talk)
        {
            ConditionalCall call = Predicate(talk, "IsInParty");
            return call != null && call.Data.Parameters.Count == 1 && call.Data.Parameters[0] == Actor(talk).ToString();
        }

        private static bool OnceChoice(PlayerResponseNode response)
        {
            return response != null && !response.IsInContainer && response.Persistence == PersistenceType.OnceEver
                && response.RequiredListenerGuid == Guid.Empty && Plain(response) && !response.IsQuestionNode;
        }

        private static bool OneTimeWrite(Node node)
        {
            return OnEntry(node, "SetGlobalValue") && node.OnEnterScripts[0].Data.Parameters.Count == 2
                && node.OnEnterScripts[0].Data.Parameters[1] == "1";
        }
    }
}
