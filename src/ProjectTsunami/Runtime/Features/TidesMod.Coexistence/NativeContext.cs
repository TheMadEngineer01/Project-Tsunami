using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using OEIFormats.FlowCharts;
using UnityEngine;

namespace TidesMod.Coexistence
{
    internal static class NativeContext
    {
        private static FieldInfo chartData, chartFilename, partyInstance, partyMembers, assignedSlot;
        private static FieldInfo conversationInstance, activePlayers;
        private static FieldInfo arrivalConversation, arrivalFilename, historyInitialized, historySessionInitialized, markedAsRead;

        internal static MethodInfo Initialize()
        {
            chartData = RequireField(typeof(FlowChart), "<Data>k__BackingField", typeof(FlowChartData), false);
            chartFilename = RequireField(typeof(FlowChart), "<Filename>k__BackingField", typeof(string), false);
            partyInstance = RequireField(typeof(Party), "instance", typeof(Party), true);
            partyMembers = RequireField(typeof(Party), "partyMembers", typeof(PartyMemberAI[]), false);
            assignedSlot = RequireField(typeof(PartyMemberAI), "AssignedSlot", typeof(int), false);
            conversationInstance = RequireField(typeof(ConversationManager), "s_instance", typeof(ConversationManager), true);
            activePlayers = RequireField(typeof(ConversationManager), "ActiveConversationPlayers", typeof(List<FlowChartPlayer>), false);
            MethodInfo target = typeof(FlowChart).GetMethod("ExecuteScripts", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, new Type[] { typeof(List<ScriptCall>), typeof(FlowChartPlayer) }, null);
            if (target == null || !target.IsFamily || target.IsStatic || target.IsGenericMethod || target.IsVirtual
                || target.ReturnType != typeof(void) || target.GetMethodBody() == null)
                throw new MissingMethodException("Expected protected nonvirtual void FlowChart.ExecuteScripts(List<ScriptCall>, FlowChartPlayer).");
            MethodInfo removal = typeof(Scripts).GetMethod("RemoveFromPartyByName", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly,
                null, new Type[] { typeof(CompanionNames.Companions) }, null);
            if (removal == null || removal.ReturnType != typeof(void) || removal.GetMethodBody() == null)
                throw new MissingMethodException("Expected original public static void Scripts.RemoveFromPartyByName(Companions).");
            return target;
        }

        internal static MethodInfo InitializeArrival()
        {
            Type owner = typeof(OnLoadCircusMinor);
            if (owner.Module != typeof(ConversationManager).Module)
                throw new InvalidOperationException("arrival_native_module_mismatch");
            Assembly game = typeof(FlowChart).Assembly;
            Assembly firstpass = typeof(FlowChart).BaseType.Assembly;
            if (owner.Assembly != game || (typeof(ConversationObject).Assembly != game && typeof(ConversationObject).Assembly != firstpass))
                throw new InvalidOperationException("arrival_types_must_use_existing_resource_pinned_native_assemblies");
            MethodInfo target = owner.GetMethod("OnSceneLoadedAndReadyCalOrAlBreakup",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, new Type[] { typeof(EventInfo_SceneLoadedAndReady) }, null);
            if (target == null || target.DeclaringType != owner || !target.IsPrivate || target.IsStatic
                || target.IsVirtual || target.IsGenericMethod || target.ReturnType != typeof(void) || target.GetMethodBody() == null)
                throw new MissingMethodException("Exact private declared void Circus arrival callback required.");
            FieldInfo conversation = RequireField(owner, "companionBreakupDialog", typeof(ConversationObject), false);
            FieldInfo filename = RequireField(typeof(ConversationObject), "Filename", typeof(string), false);
            FieldInfo initialized = RequireField(typeof(ConversationManager), "initialized", typeof(bool), false);
            FieldInfo session = RequireField(typeof(ConversationManager), "initializedForSession", typeof(bool), false);
            FieldInfo history = RequireField(typeof(ConversationManager), "MarkedAsRead", typeof(Dictionary<string, BitArray>), false);
            if (conversationInstance == null || conversation.Module != target.Module || filename.Module != typeof(ConversationObject).Module
                || initialized.Module != target.Module || session.Module != target.Module || history.Module != target.Module)
                throw new InvalidOperationException("arrival_existing_exact_native_fields_required");
            arrivalConversation = conversation;
            arrivalFilename = filename;
            historyInitialized = initialized;
            historySessionInitialized = session;
            markedAsRead = history;
            return target;
        }

        internal static bool HasResolvedCircusArrival(OnLoadCircusMinor owner, out string witness)
        {
            witness = null;
            if (owner == null || owner.GetType() != typeof(OnLoadCircusMinor) || !owner.enabled
                || owner.gameObject == null || !owner.gameObject.activeInHierarchy) return false;
            GameObject ownerObject = owner.gameObject;
            object conversation = arrivalConversation.GetValue(owner);
            if (conversation == null || conversation.GetType() != typeof(ConversationObject)) return false;
            string filename = arrivalFilename.GetValue(conversation) as string;
            if (string.IsNullOrEmpty(filename)) return false;
            string path = new ConversationLoader().FixConversationPath(filename);
            if (!ResourceGuard.Local(path)) return false;
            string historyKey = Path.GetFileName(path).ToLowerInvariant();
            ConversationManager manager = conversationInstance.GetValue(null) as ConversationManager;
            if (manager == null || manager.GetType() != typeof(ConversationManager)
                || !(bool)historyInitialized.GetValue(manager) || !(bool)historySessionInitialized.GetValue(manager)) return false;
            RequireUniqueActive(manager, typeof(ConversationManager), "arrival_conversation_manager");
            Dictionary<string, BitArray> history = markedAsRead.GetValue(manager) as Dictionary<string, BitArray>;
            if (history == null || history.GetType() != typeof(Dictionary<string, BitArray>)) return false;
            BitArray bits;
            if (!history.TryGetValue(historyKey, out bits) || bits == null) return false;
            // TSU-016.02/.04. Read only this live scene callback's resource, with no
            // conversation manager registration, dialogue playback or retained cache.
            var chart = TormentConversationData.Load(path);
            if (!CoexistencePolicy.Resolved(chart, bits)) return false;
            RequireBothCompanions();
            BitArray again;
            if (owner == null || !owner.enabled || !object.ReferenceEquals(owner.gameObject, ownerObject)
                || !ownerObject.activeInHierarchy || !object.ReferenceEquals(arrivalConversation.GetValue(owner), conversation)
                || !string.Equals(arrivalFilename.GetValue(conversation) as string, filename, StringComparison.Ordinal)
                || !object.ReferenceEquals(conversationInstance.GetValue(null), manager)
                || !(bool)historyInitialized.GetValue(manager) || !(bool)historySessionInitialized.GetValue(manager)
                || !object.ReferenceEquals(markedAsRead.GetValue(manager), history)
                || !history.TryGetValue(historyKey, out again) || !object.ReferenceEquals(again, bits)
                || !CoexistencePolicy.Resolved(chart, again)) return false;
            witness = "verified-native-transition";
            return true;
        }

        private static FieldInfo RequireField(Type owner, string name, Type type, bool isStatic)
        {
            FieldInfo field = owner.GetField(name, BindingFlags.DeclaredOnly | BindingFlags.NonPublic | BindingFlags.Public
                | (isStatic ? BindingFlags.Static : BindingFlags.Instance));
            if (field == null || field.FieldType != type || field.IsStatic != isStatic)
                throw new MissingFieldException(owner.FullName, name);
            return field;
        }

        internal static bool IsCandidate(FlowChart chart, FlowChartPlayer player, List<ScriptCall> calls)
        {
            if (chart == null || chart.GetType() != typeof(Conversation) || player == null
                || calls == null || calls.Count != 1 || !CoexistencePolicy.IsRemoval(calls[0])
                || !ResourceGuard.Local((string)chartFilename.GetValue(chart))) return false;
            FlowChartData data = chartData.GetValue(chart) as FlowChartData;
            if (data == null || data.Nodes == null) return false;
            for (int i = 0; i < data.Nodes.Count; i++)
            {
                FlowChartNode node = data.Nodes[i];
                if (node != null && node.NodeID == player.CurrentNodeID && object.ReferenceEquals(calls, node.OnExitScripts)) return true;
            }
            return false;
        }

        internal static FlowChartData RequireBoundChart(FlowChart chart, FlowChartPlayer player)
        {
            if (!object.ReferenceEquals(player.CurrentFlowChart, chart))
                throw new InvalidOperationException("stale_or_different_player_chart");
            ConversationManager manager = conversationInstance.GetValue(null) as ConversationManager;
            RequireUniqueActive(manager, typeof(ConversationManager), "conversation_manager");
            List<FlowChartPlayer> players = activePlayers.GetValue(manager) as List<FlowChartPlayer>;
            if (players == null) throw new InvalidOperationException("active_player_list_unavailable");
            int matches = 0;
            for (int i = 0; i < players.Count; i++)
                if (object.ReferenceEquals(players[i], player)) matches++;
            if (matches != 1) throw new InvalidOperationException("player_not_uniquely_registered");
            FlowChartData data = chartData.GetValue(chart) as FlowChartData;
            if (data == null) throw new InvalidOperationException("loaded_chart_data_unavailable");
            return data;
        }

        internal static void RequireBothCompanions()
        {
            if (GameState.IsLoading) throw new InvalidOperationException("game_loading");
            Party party = partyInstance.GetValue(null) as Party;
            RequireUniqueActive(party, typeof(Party), "party");
            Player player = GameState.s_playerCharacter;
            if (player == null || !player.gameObject.activeInHierarchy) throw new InvalidOperationException("player_unavailable");
            PartyMemberAI[] members = partyMembers.GetValue(party) as PartyMemberAI[];
            if (members == null || members.Length != 24) throw new InvalidOperationException("party_slots_unavailable");
            int playerCount = 0, aligernCount = 0, callistegeCount = 0;
            HashSet<PartyMemberAI> distinct = new HashSet<PartyMemberAI>();
            for (int slot = 0; slot < members.Length; slot++)
            {
                PartyMemberAI member = members[slot];
                if (member == null) continue;
                if (!distinct.Add(member) || !member.gameObject.activeInHierarchy || !member.addedToParty
                    || (int)assignedSlot.GetValue(member) != slot) throw new InvalidOperationException("inconsistent_live_party_slot_" + slot);
                if (member.gameObject == player.gameObject) playerCount++;
                CompanionInstanceID identity = member.GetComponent<CompanionInstanceID>();
                if (identity == null) continue;
                if (identity.Companion == CompanionNames.Companions.Aligern)
                {
                    if (!string.Equals(identity.UniqueID, CompanionInstanceID.GetGuidFromCompanionType(identity.Companion).ToString(), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("aligern_identity_mismatch");
                    aligernCount++;
                }
                if (identity.Companion == CompanionNames.Companions.Callistege)
                {
                    if (!string.Equals(identity.UniqueID, CompanionInstanceID.GetGuidFromCompanionType(identity.Companion).ToString(), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("callistege_identity_mismatch");
                    callistegeCount++;
                }
            }
            if (playerCount != 1 || aligernCount != 1 || callistegeCount != 1)
                throw new InvalidOperationException("both_original_companions_and_player_not_uniquely_active");
        }

        private static void RequireUniqueActive(Component expected, Type type, string label)
        {
            if (expected == null || !expected.gameObject.activeInHierarchy) throw new InvalidOperationException(label + "_instance_unavailable");
            UnityEngine.Object[] loaded = Resources.FindObjectsOfTypeAll(type);
            int count = 0;
            for (int i = 0; i < loaded.Length; i++)
            {
                Component component = loaded[i] as Component;
                if (component == null || !component.gameObject.activeInHierarchy) continue;
                if (!object.ReferenceEquals(component, expected)) throw new InvalidOperationException(label + "_active_instance_ambiguous");
                count++;
            }
            if (count != 1) throw new InvalidOperationException(label + "_instance_binding_failed");
        }
    }
}
