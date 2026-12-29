// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-009/010. No map list, quest graph or narrative state is shipped or exported.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Character;
using InXile;
using InXile.Inventory;
using InXile.Merchants;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // TSU-014.01/02. The game starts merchants with a destructive reset. Use the
        // same native rolls for missing ordinary stock without clearing buybacks or funds.
        private void World()
        {
            if (GameState.Mode != null && GameState.Mode.Option != null)
            {
                GameOption options = GameState.Mode.Option;
                int old = (int)options.DifficultyDisplayMode;
                if (old >= 0 && old <= 2)
                    Edit(T("checkDisplay"), T("checkModes"), old, 0, 2, (old + 1) % 3,
                        "checkEffect", delegate {
                            return GameState.Mode != null && ReferenceEquals(options, GameState.Mode.Option)
                                && (int)options.DifficultyDisplayMode == old;
                        }, delegate(int value) {
                            if (value < 0 || value > 2) return null;
                            options.DifficultyDisplayMode = (SDK.Toolbox.Tasks.DifficultyDisplayMode)value;
                            return Readback((int)options.DifficultyDisplayMode, value);
                        });
            }
            // Stage data and story progression determine these tiers. They are not a
            // user-settable difficulty mode. Do not rerun stage adjustment or set globals.
            TaskLevelInfo tiers = TaskLevelInfo.Instance;
            if (tiers != null)
                See(T("checkTiers"), N(tiers.VeryEasy) + " / " + N(tiers.Easy) + " / "
                    + N(tiers.Moderate) + " / " + N(tiers.Hard) + " / " + N(tiers.VeryHard)
                    + " · " + T("checkInfo"));

            See(T("refill"), T("refillInfo"));
            foreach (Merchant vendor in UnityEngine.Object.FindObjectsOfType<Merchant>())
            {
                try
                {
                    if (!Nearby(vendor)) continue;
                    string label = T("refill") + " · " + Clean(vendor.MerchantName);
                    VendorPlan plan = InspectVendor(vendor);
                    if (plan == null)
                    {
                        See(label, T("refillLock"));
                        continue;
                    }
                    string detail = T("lines") + " " + N(plan.Entries.Count) + " · "
                        + T("rolls") + " " + N(plan.Groups.Count);
                    Edit(label, detail, 0, 1, 1, 1, "refillEffect",
                        delegate { return plan.Preserved(vendor) && plan.Matches(InspectVendor(vendor)); },
                        delegate(int requested) { return requested == 1 ? Replenish(vendor, plan) : null; });
                }
                catch (Exception) { incomplete = true; }
            }
        }

        // These three private bindings are read-only. A changed native layout
        // disables replenishment, never an attempt to initialize a fresh shop.
        private const BindingFlags VendorFields = BindingFlags.DeclaredOnly | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly FieldInfo VendorOwner = typeof(Merchant).GetField("storeOwnerMob", VendorFields);
        private static readonly FieldInfo VendorStock = typeof(Merchant).GetField("stock", VendorFields);
        private static readonly FieldInfo VendorReady = typeof(Merchant).GetField("initialized", VendorFields);

        // The stock component can be remote from the NPC. Bind to the same explicit
        // owner used by the native merchant label. Never infer ownership by proximity.
        private Mob VisibleVendorOwner(Merchant vendor)
        {
            if (vendor == null || vendor.GetType() != typeof(Merchant) || !vendor.isActiveAndEnabled
                || vendor.gameObject.scene != scene || !vendor.gameObject.activeInHierarchy
                || VendorOwner == null || VendorOwner.FieldType != typeof(Mob)) return null;
            Mob owner = VendorOwner.GetValue(vendor) as Mob;
            if (owner == null || owner is PC || owner.gameObject.scene != scene
                || !owner.gameObject.activeInHierarchy || owner.IsDead() || !owner.IsFogVisible
                || !FogOfWar.PointVisibleInFog(owner.transform.position)
                || string.IsNullOrEmpty(vendor.MerchantName)) return null;
            return owner;
        }

        private bool Nearby(Merchant vendor)
        {
            Mob owner = VisibleVendorOwner(vendor);
            return owner != null && Vector3.Distance(hero.transform.position, owner.transform.position) <= 8f;
        }

        private sealed class VendorPlan
        {
            internal Mob Owner;
            internal DropSet Stock;
            internal ItemManager Manager;
            internal InventoryContents Bag;
            internal CurrencyOwner Wallet;
            internal int Funds, Shins;
            internal readonly Dictionary<int, InventoryItem> Entries = new Dictionary<int, InventoryItem>();
            internal readonly Dictionary<int, int> Quantities = new Dictionary<int, int>();
            internal readonly Dictionary<int, ItemInstance> Originals = new Dictionary<int, ItemInstance>();
            internal readonly List<Drop> Groups = new List<Drop>();
            internal readonly List<ItemTemplate> Templates = new List<ItemTemplate>();
            internal readonly List<int> Limits = new List<int>();

            internal bool Preserved(Merchant vendor)
            {
                if (vendor == null || !ReferenceEquals(Bag, vendor.Inventory)
                    || !ReferenceEquals(Wallet, vendor.Money) || Wallet.Amount != Funds) return false;
                foreach (var pair in Entries)
                {
                    InventoryItem now = Bag.Get(pair.Key);
                    if (!ReferenceEquals(now, pair.Value) || now.Count != Quantities[pair.Key]
                        || !ReferenceEquals(now.Instance, Originals[pair.Key])) return false;
                }
                return true;
            }

            internal bool Matches(VendorPlan next)
            {
                if (next == null || Owner != next.Owner || Stock != next.Stock || Manager != next.Manager
                    || Funds != next.Funds || Shins != next.Shins || !ReferenceEquals(Bag, next.Bag)
                    || !ReferenceEquals(Wallet, next.Wallet) || Entries.Count != next.Entries.Count
                    || Groups.Count != next.Groups.Count || Templates.Count != next.Templates.Count
                    || Limits.Count != next.Limits.Count) return false;
                for (int i = 0; i < Groups.Count; i++)
                    if (!ReferenceEquals(Groups[i], next.Groups[i])) return false;
                for (int i = 0; i < Templates.Count; i++)
                    if (Templates[i] != next.Templates[i]) return false;
                for (int i = 0; i < Limits.Count; i++)
                    if (Limits[i] != next.Limits[i]) return false;
                return true;
            }
        }

        private VendorPlan InspectVendor(Merchant vendor)
        {
            if (!Nearby(vendor) || !Eligible(hero) || CombatInProgress() || VendorReady == null
                || VendorStock == null || VendorOwner == null || VendorReady.FieldType != typeof(bool)
                || VendorStock.FieldType != typeof(DropSet) || VendorOwner.FieldType != typeof(Mob)
                || !(bool)VendorReady.GetValue(vendor) || !MonoBehaviourSingleton<ItemManager>.HasInstance()) return null;
            VendorPlan plan = new VendorPlan {
                Owner = VendorOwner.GetValue(vendor) as Mob, Stock = VendorStock.GetValue(vendor) as DropSet,
                Manager = MonoBehaviourSingleton<ItemManager>.GetInstance(),
                Bag = vendor.Inventory as InventoryContents, Wallet = vendor.Money, Shins = player.shins
            };
            PartyInventory shared = PartyInventory.GetInstance();
            if (plan.Owner == null || plan.Owner is PC || plan.Owner.gameObject.scene != scene
                || !plan.Owner.gameObject.activeInHierarchy || plan.Owner.IsDead() || !plan.Owner.IsFogVisible
                || plan.Stock == null || plan.Manager == null || plan.Bag == null
                || plan.Bag.GetType() != typeof(InventoryContents) || plan.Wallet == null
                || plan.Wallet.Amount < 0 || shared == null || shared.Money == null
                || shared.Money.Amount != plan.Shins || ReferenceEquals(shared.Money, plan.Wallet)
                || ReferenceEquals(shared.QuestItems, plan.Bag) || plan.Bag.NumInventoryItems() > 512) return null;
            plan.Funds = plan.Wallet.Amount;
            foreach (int slot in plan.Bag.SlotsWithItems())
            {
                InventoryItem entry = plan.Bag.Get(slot);
                if (slot < 0 || entry == null || entry.Instance == null || entry.Count < 1
                    || entry.Instance.ItemTemplate == null || plan.Entries.ContainsKey(slot)) return null;
                plan.Entries.Add(slot, entry);
                plan.Quantities.Add(slot, entry.Count);
                plan.Originals.Add(slot, entry.Instance);
            }
            if (plan.Bag.NumInventoryItems() != plan.Entries.Count
                || !InspectDrops(plan, plan.Stock, new HashSet<DropSet>(), 0)
                || plan.Groups.Count == 0 || plan.Bag.MaxSize - (long)plan.Entries.Count < plan.Groups.Count)
                return null;
            return plan;
        }

        private static bool InspectDrops(VendorPlan plan, DropSet stock, HashSet<DropSet> seen, int depth)
        {
            if (stock == null || depth > 8 || !seen.Add(stock) || seen.Count > 64
                || stock.drops == null || stock.children == null
                || stock.drops.Count > 128 || stock.children.Count > 64) return false;
            foreach (Drop group in stock.drops)
            {
                if (group == null || group.dropItems == null || group.dropItems.Count > 32) return false;
                bool ordinary = true, missing = false;
                int offset = plan.Templates.Count;
                foreach (DropItem choice in group.dropItems)
                {
                    if (choice == null || choice.itemTemplate == null || choice.percent < 1 || choice.percent > 100
                        || choice.min < 0 || choice.min > choice.max || choice.max < 1 || choice.max > 99)
                        { ordinary = false; break; }
                    ItemTemplate item = plan.Manager.GetSharedItemTemplate(choice.itemTemplate);
                    if (item == null || !MutableTemplate(item) || item.value <= 0 || string.IsNullOrEmpty(item.name)
                        || plan.Manager.GetItemTemplate(item.name) != item || (!item.CanStack() && choice.max != 1))
                        { ordinary = false; break; }
                    if (!plan.Bag.HasItem(item)) missing = true;
                    plan.Templates.Add(item);
                    plan.Limits.Add(choice.percent);
                    plan.Limits.Add(choice.min);
                    plan.Limits.Add(choice.max);
                }
                if (!ordinary || !missing || plan.Groups.Contains(group))
                {
                    plan.Templates.RemoveRange(offset, plan.Templates.Count - offset);
                    plan.Limits.RemoveRange(offset * 3, plan.Limits.Count - offset * 3);
                    continue;
                }
                plan.Groups.Add(group);
                if (plan.Groups.Count == 32) return true;
            }
            foreach (DropSet child in stock.children)
            {
                if (!InspectDrops(plan, child, seen, depth + 1)) return false;
                if (plan.Groups.Count == 32) break;
            }
            return true;
        }

        private string Replenish(Merchant vendor, VendorPlan plan)
        {
            if (!plan.Preserved(vendor) || player.shins != plan.Shins) return null;
            // All RNG is after review. Collect before modifying the inventory.
            var additions = new Dictionary<ItemTemplate, ItemInstance>();
            foreach (Drop group in plan.Groups)
            {
                var roll = group.GetDroppedItem();
                if (roll == null || roll.Count > 1) return null;
                foreach (ItemInstance entry in roll)
                {
                    if (entry == null || !entry.CanSell() || entry.QuestItem || entry.IsArtifact || entry.IsOddity
                        || !plan.Templates.Contains(entry.ItemTemplate) || !MutableTemplate(entry.ItemTemplate)) return null;
                    ItemInstance_Stackable stack = entry as ItemInstance_Stackable;
                    if (stack != null && (stack.Count <= 0 || stack.Count > 99)) return null;
                    if (!plan.Bag.HasItem(entry.ItemTemplate) && !additions.ContainsKey(entry.ItemTemplate))
                        additions.Add(entry.ItemTemplate, entry);
                }
            }
            if (!MayEdit() || !plan.Preserved(vendor) || !plan.Matches(InspectVendor(vendor))) return null;
            foreach (var pair in additions)
            {
                if (plan.Bag.HasItem(pair.Key) || !plan.Bag.Add(pair.Value) || !plan.Bag.HasItem(pair.Key)) return null;
            }
            if (!plan.Preserved(vendor) || player.shins != plan.Shins
                || plan.Bag.NumInventoryItems() != plan.Entries.Count + additions.Count) return null;
            return additions.Count == 0 ? T("noChange") : T("addedLines") + " " + N(additions.Count);
        }

        private void Map()
        {
            FogOfWar fog = FogOfWar.Instance;
            string here = Clean(GUIUtils.GetSceneDisplayName(scene.name));
            if (fog != null && !fog.Disabled && fog.FogAlphas != null && fog.FogAlphas.Length > 0)
            {
                if (!fog.CompletelyExplored)
                    Edit(T("reveal"), here, 0, 1, 1, 1, "revealEffect", delegate {
                        return fog != null && fog == FogOfWar.Instance && !fog.CompletelyExplored && !fog.Disabled
                            && fog.FogAlphas != null && fog.FogAlphas.Length > 0;
                    }, delegate(int ignored) {
                        fog.RevealAll();
                        return fog.CompletelyExplored ? here : null;
                    });
                else See(T("reveal"), here + " · " + T("completed"));
            }

            if (PointOfInterest.ActivePointsOfInterest != null && fog != null)
            foreach (PointOfInterest place in PointOfInterest.ActivePointsOfInterest)
            {
                try
                {
                    if (!IsLandmark(place, fog)) continue;
                    string title = Clean(place.DBText.GetText());
                    string landmark=Clean(place.name);
                    if (title.Length == 0 || !Match(T("travel") + " · " + title, here+" "+landmark)) continue;
                    Journey trip;
                    if (!writable || !Plan(place, fog, out trip)) See(title, here + " · " + T("visited"),landmark);
                    else
                    {
                        Journey route = trip;
                        Edit(T("travel") + " · " + title, here + " · " + T("visited"), 0, 1, 1, 1,
                            "travelEffect", delegate {
                                Journey check;
                                return Plan(place, fog, out check) && route.Equivalent(check);
                            }, delegate(int ignored) { return route.Move() ? title : null; },landmark);
                    }
                }
                catch (Exception) { incomplete = true; }
            }

            // Visiting a scene does not grant permission to bypass its exits, arrival
            // points, quests or scripted transitions. Cross-scene results are informational.
            WorldMap map = WorldMap.Instance;
            if (map == null || map.LoadedMaps == null || Scenes.Instance == null) return;
            foreach (MapData data in map.LoadedMaps)
            {
                if (data == null || string.IsNullOrEmpty(data.SceneName)
                    || data.Visibility == MapData.VisibilityType.DeveloperOnly || data.IsBeta) continue;
                try
                {
                    MapType type = map.GetMapType(data);
                    if (!ReferenceEquals(map.GetMap(type), data) || !Conditionals.HasPartyVisitedScene(type)) continue;
                    See(Clean(GUIUtils.GetSceneDisplayName(data.SceneName)), T("visited") + " · " + Clean(data.SceneName), data.SceneName);
                }
                catch (Exception) { incomplete = true; }
            }
        }

        private bool IsLandmark(PointOfInterest point, FogOfWar fog)
        {
            return point != null && point.gameObject.scene == scene && point.isActiveAndEnabled && point.DBText != null
                // Native discovery marks visible XP landmarks visited independently of
                // RecordVisited. Require the live discovery result and reject initial flags.
                && point.HasBeenVisited && !point.InitiallyVisited && (point.RecordVisited || point.GivesDiscoveryXp)
                && PointOfInterest.ActivePointsOfInterest.Contains(point) && fog != null && fog == FogOfWar.Instance
                && !fog.Disabled && fog.PointVisible(point.transform.position) && fog.PointRevealed(point.transform.position);
        }

        private sealed class Journey
        {
            internal readonly List<PC> Actors = new List<PC>();
            internal readonly List<Vector3> From = new List<Vector3>();
            internal readonly List<Vector3> To = new List<Vector3>();

            internal bool Equivalent(Journey other)
            {
                if (Actors.Count != other.Actors.Count) return false;
                for (int i = 0; i < Actors.Count; ++i)
                    if (Actors[i] != other.Actors[i] || From[i] != other.From[i] || To[i] != other.To[i]) return false;
                return true;
            }

            internal bool Move()
            {
                for (int i = 0; i < Actors.Count; ++i)
                {
                    PC actor = Actors[i];
                    if (actor == null || actor.transform.position != From[i]) return false;
                    Scripts.TeleportObjectToLocation(actor.gameObject, To[i], false, actor.transform.rotation, 1f);
                }
                for (int i = 0; i < Actors.Count; ++i)
                {
                    PC actor = Actors[i];
                    if (actor == null || !actor.NavMeshAgent.isOnNavMesh
                        || Vector3.Distance(actor.transform.position, To[i]) > 0.25f) return false;
                }
                return true;
            }
        }

        private bool Plan(PointOfInterest point, FogOfWar fog, out Journey plan)
        {
            plan = new Journey();
            // Mobile actor markers are labels, not stable destinations.
            if (!IsLandmark(point, fog) || point.GetComponentInParent<Mob>() != null || CombatInProgress()) return false;
            Vector3 heading = point.transform.position - hero.transform.position;
            heading.y = 0f;
            // Same-scene, short, visible, directly walkable translations only. Stop
            // short of the landmark to avoid occupying its interaction position.
            if (heading.magnitude < 3f || heading.magnitude > 18f) return false;
            Vector3 shift = heading - heading.normalized * 1.5f;
            foreach (PC pc in Characters())
            {
                if (!Eligible(pc)) return false;
                NavMeshAgent agent = pc.NavMeshAgent;
                if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh || agent.hasPath
                    || agent.pathPending || agent.isOnOffMeshLink || agent.radius <= 0f
                    || agent.velocity.sqrMagnitude > 0.0001f) return false;
                Vector3 from = pc.transform.position;
                NavMeshHit end, obstacle;
                if (!NavMesh.SamplePosition(from + shift, out end, 0.6f, agent.areaMask)
                    || !fog.PointVisible(end.position) || !fog.PointRevealed(end.position)
                    || agent.Raycast(end.position, out obstacle)) return false;
                NavMeshPath path = new NavMeshPath();
                if (!agent.CalculatePath(end.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;
                Vector3 delta = end.position - from;
                if (delta.magnitude < 1f || Math.Abs(delta.y) > 0.6f) return false;
                float radius = agent.radius;
                Vector3 bottom = from + Vector3.up * (radius + 0.1f);
                Vector3 top = from + Vector3.up * Math.Max(radius + 0.1f, agent.height - radius);
                // Reject scripted triggers and foreign colliders along the entire route.
                foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radius, delta.normalized,
                    delta.magnitude, ~0, QueryTriggerInteraction.Collide))
                    if (!OwnCollider(hit.collider)) return false;
                foreach (Collider hit in Physics.OverlapCapsule(bottom + delta, top + delta,
                    radius, ~0, QueryTriggerInteraction.Collide))
                    if (!OwnCollider(hit)) return false;
                for (int i = 0; i < plan.Actors.Count; i++)
                    if (Vector3.Distance(end.position, plan.To[i]) < radius + plan.Actors[i].NavMeshAgent.radius)
                        return false;
                plan.Actors.Add(pc);
                plan.From.Add(from);
                plan.To.Add(end.position);
            }
            return plan.Actors.Count == party.GetPartyMemberCount() && plan.Actors.Count > 0;
        }

        private bool OwnCollider(Collider hit)
        {
            if (hit == null || hit.isTrigger) return false;
            PC actor = hit.GetComponentInParent<PC>();
            return actor != null && party.IsInParty(actor);
        }

        private static bool CombatInProgress()
        {
            return InXile.Combat.CombatState.IsInCombatIncludingStartupAndShutdown();
        }

        private void Quests()
        {
            QuestManager journal = QuestManager.Instance;
            if (journal == null || !QuestManager.IsInitialized || QuestManager.StartingQuest)
            {
                incomplete = true;
                return;
            }
            var shown = new HashSet<Quest>();
            foreach (Quest quest in journal.GetActiveQuestList())
            {
                try
                {
                    if (quest == null || !shown.Add(quest) || !quest.IsActive() || quest.IsComplete()) continue;
                    string title = Clean(quest.GetJournalTitle());
                    if (string.IsNullOrEmpty(title)) continue;
                    string state = QuestStatus(quest);
                    string questId = Clean(quest.FilenameStripped);
                    if (!writable || !CanRecheck(journal, quest)) { See(title, state,questId); continue; }
                    int[] states = quest.ActiveStates.ToArray();
                    Edit(title + " · " + T("recheck"), state, 0, 1, 1, 1, "questEffect", delegate {
                        return CanRecheck(journal, quest) && Unchanged(quest, states);
                    }, delegate(int ignored) {
                        // The parameterless path is the native non-forced conditional
                        // evaluator. Never set event flags, mark nodes or choose endings.
                        quest.Advance();
                        if (journal != QuestManager.Instance || quest == null) return null;
                        if (quest.IsComplete() || quest.IsQuestFailed()) return QuestStatus(quest);
                        if (!quest.IsActive()) return null;
                        return Unchanged(quest, states) ? T("noChange") : QuestStatus(quest);
                    },questId);
                }
                catch (Exception) { incomplete = true; }
            }
            foreach (Quest quest in journal.GetCompletedQuestList())
            {
                if (quest == null || !shown.Add(quest)) continue;
                try
                {
                    string title = Clean(quest.GetJournalTitle());
                    if (title.Length > 0) See(title, QuestStatus(quest), Clean(quest.FilenameStripped));
                }
                catch (Exception) { incomplete = true; }
            }
        }

        private static bool Unchanged(Quest quest, int[] states)
        {
            if (quest.ActiveStates == null || quest.ActiveStates.Count != states.Length) return false;
            for (int i = 0; i < states.Length; i++)
                if (quest.ActiveStates[i] != states[i]) return false;
            return true;
        }

        private static bool CanRecheck(QuestManager journal, Quest quest)
        {
            return journal != null && journal == QuestManager.Instance && QuestManager.IsInitialized
                && !QuestManager.StartingQuest && quest != null && quest.IsStarted() && quest.IsActive()
                && !quest.IsComplete() && !quest.IsQuestFailed() && journal.GetEndStateID(quest) < 0
                && journal.GetActiveQuestList().Contains(quest) && quest.ActiveStates.Count > 0
                && new HashSet<int>(quest.ActiveStates).Count == quest.ActiveStates.Count;
        }

        private string QuestStatus(Quest quest)
        {
            if (quest.IsQuestFailed() || quest.IsFailure()) return T("failed");
            if (quest.IsComplete()) return T("completed");
            return T("active") + " · " + T("objectives") + " " + N(quest.ActiveStates.Count);
        }

        private void Globals()
        {
            // The native integer store exposes no writable domain or prerequisite
            // validator. Its setter broadcasts script and quest events. Inspect only.
            GlobalVariables globals = GlobalVariables.Instance;
            if (globals == null) { incomplete = true; return; }
            ICollection keys = globals.GetVariableNames();
            if (keys == null) return;
            var names = new List<string>();
            foreach (string key in keys)
                if (key!=null && key.Trim().Length!=0 && (query.Length == 0 ||
                    key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)) names.Add(key);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            int exact=names.FindIndex(delegate(string key){return String.Equals(key.Trim(),query,StringComparison.OrdinalIgnoreCase);});
            if(exact>0){string first=names[exact];names.RemoveAt(exact);names.Insert(0,first);}
            foreach (string name in names)
            {
                if (overflow) break;
                // Normalize only for display and ordering. The store requires the literal key.
                if (globals.IsValid(name)) Add(new NativeRow(Clean(name.Trim()), N(globals.GetVariable(name)) + " · " + T("globalGuard")),
                    String.Equals(name.Trim(),query,StringComparison.OrdinalIgnoreCase),name);
            }
        }
    }
}
