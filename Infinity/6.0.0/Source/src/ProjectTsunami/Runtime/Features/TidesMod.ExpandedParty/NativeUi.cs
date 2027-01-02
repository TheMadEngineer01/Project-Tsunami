using System;
using System.Collections.Generic;
using System.Reflection;
using ProjectTsunami.Runtime;
using HarmonyLib;
using InXile.SaveLoad;
using inXile.UI.TTON;
using UnityEngine;

namespace TidesMod.ExpandedParty
{
    // UI support and cap policy ship in one assembly so a missing UI dependency
    // cannot independently leave the larger recruitment cap installed.
    public static class NativeUi
    {
        private static ModuleLog log;
        private static bool installed;
        private static bool faulted;
        private static bool applicationQuitting;
        private static bool templateReady;
        private static bool hudReady;
        private static float nextPreflight;
        private static string lastReason = "not installed";
        private static string templateReason = "not observed";
        private static int capacity = 4;
        private static PartyElement hud;
        private static readonly List<ExplorationPortraitElement> extraHudPortraits = new List<ExplorationPortraitElement>();
        private static FieldInfo cachedPortraits;
        private static FieldInfo inactiveContainer;

        public static bool UiTargetsReady { get { return !applicationQuitting && installed && !faulted && templateReady; } }
        public static bool HudReady { get { return !applicationQuitting && installed && !faulted && hudReady && hud != null && IsRuntimeUi(hud); } }
        public static bool CanExpand { get { return UiTargetsReady && HudReady && NativeUiLayout.RequiredProfilesReady; } }
        public static string ReadinessReason { get { return lastReason; } }
        internal static int Capacity { get { return capacity; } }

        internal static bool Install(Harmony harmony, int maximumActivePartySize, ModuleLog logger)
        {
            if (applicationQuitting) throw new InvalidOperationException("NativeUi cannot install during application quit.");
            if (harmony == null || logger == null) throw new ArgumentNullException("harmony/logger");
            if (maximumActivePartySize < 5 || maximumActivePartySize > 8) throw new ArgumentOutOfRangeException("maximumActivePartySize");
            if (installed) throw new InvalidOperationException("NativeUi is already installed.");
            log = logger;
            capacity = maximumActivePartySize;
            faulted = false;
            templateReady = false;
            hudReady = false;
            if (!NativeUiLayout.SupportsCapacity(capacity))
            {
                SetReason("capacity " + capacity + " has no prepared bounded R05 profile");
                Info("UI_PROFILE_UNSUPPORTED maximum=" + capacity + " supportedRange=5..8 hooksInstalled=false capClosed=true");
                return false;
            }
            try
            {
                NativeUiWidgets.VerifyMetadata();
                cachedPortraits = NativeUiWidgets.NeedField(typeof(PartyElement), "cachedPortraits", typeof(Stack<ExplorationPortraitElement>));
                inactiveContainer = NativeUiWidgets.NeedField(typeof(PartyElement), "inactivePortraitContainer", typeof(RectTransform));
                Patch(harmony, typeof(PartyElement), "PrecachePortraitElements", Type.EmptyTypes, null, "PoolInitialized");
                Patch(harmony, typeof(PartyElement), "Add", new Type[] { typeof(PartyMemberAI) }, "HudAdding", "HudChanged");
                Patch(harmony, typeof(PartyElement), "Remove", new Type[] { typeof(PartyMemberAI) }, null, "HudChanged");
                Patch(harmony, typeof(PartyElement), "RefreshList", Type.EmptyTypes, "HudRefreshing", "HudChanged");
                Patch(harmony, typeof(PortraitPanelElement), "InitializePartyMemberList", Type.EmptyTypes, "PanelInitializing", "PanelInitialized");
                Patch(harmony, typeof(PortraitPanelElement), "SetSelectedCharacter", new Type[] { typeof(Game.Character.PC), typeof(int) }, null, "PanelSelectionChanged");
                Patch(harmony, typeof(EffortUsageWindow), "RebuildCharacterPortraits", Type.EmptyTypes, "EffortInitializing", null);
                Patch(harmony, typeof(EffortUsageWindow), "OnPortraitClicked", new Type[] { typeof(int) }, null, "EffortSelectionChanged");
                Patch(harmony, typeof(MoveItemWindow), "InitCharacterButtons", Type.EmptyTypes, "RecipientsInitializing", null);
                Patch(harmony, typeof(TradeWindow), "PopulateData", new Type[] { typeof(InXile.Merchants.Trade) }, "TradeInitializing", null);
                Patch(harmony, typeof(TradeWindow), "OnPortraitClicked", new Type[] { typeof(int) }, null, "TradeSelectionChanged");
                Patch(harmony, typeof(LootWindow), "Initialize", new Type[] { typeof(PartyMemberAI), typeof(InXile.Inventory.ISlottedInventory), typeof(GameObject) }, "LootInitializing", null);
                Patch(harmony, typeof(LootWindow), "ClickPCButton", new Type[] { typeof(int) }, "LootSelectingPC", "LootSelectionChanged");
                Patch(harmony, typeof(LootWindow), "SelectInitialPC", Type.EmptyTypes, "LootSelectingInitialPC", null);
                Patch(harmony, typeof(LootWindow), "ClickItemSlot", new Type[] { typeof(int), typeof(InXile.Inventory.ISlottedInventory) }, "LootItemAction", null);
                Patch(harmony, typeof(LootWindow), "ClickLootAll", Type.EmptyTypes, "LootAllAction", null);
                Patch(harmony, typeof(LootWindow), "OnItemRightClicked", new Type[] { typeof(InXile.Inventory.InventoryItem) }, "LootItemInfoAction", null);
                Patch(harmony, typeof(SaveGameEntry), "SetPortraitSprites", new Type[] { typeof(HeaderFileSaveData) }, "SaveRowInitializing", null);
                Patch(harmony, typeof(inXile.UI.UIManager), "Update", Type.EmptyTypes, null, "UiUpdated");
                installed = true;
                SetReason("hooks installed; awaiting loaded-template callback preflight and measured live HUD layout");
                Info("UI_TARGET_HOOKS_INSTALLED count=19 maximum=" + capacity + " capReady=false assetMutation=false newMerchantLootEffortSelectorsRequireQualification=true combatUnqualified=true");
                return true;
            }
            catch (Exception error)
            {
                Fault("installation", error);
                // Plugin owns UnpatchSelf so all feature patches share one rollback.
                return false;
            }
        }

        private static void Patch(Harmony harmony, Type type, string name, Type[] arguments, string prefix, string postfix)
        {
            MethodInfo target = AccessTools.DeclaredMethod(type, name, arguments);
            if (target == null || target.IsStatic || target.ReturnType != typeof(void) || target.GetMethodBody() == null)
                throw new MissingMethodException("Expected managed instance void " + type.FullName + "." + name);
            RuntimePatches.Add(harmony, target, prefix == null ? null : new HarmonyMethod(typeof(NativeUi), prefix),
                postfix == null ? null : new HarmonyMethod(typeof(NativeUi), postfix));
            Info("UI_TARGET_PATCHED " + type.FullName + "." + name + " prefix=" + prefix + " postfix=" + postfix);
        }

        // Normal native lifecycle establishes runtime provenance. The camera-backed
        // UI root is also checked because scene.IsValid incorrectly labels the live
        // persistent UI as asset-like in this Unity 5.4 build.
        internal static bool IsRuntimeUi(Component owner)
        {
            if (owner == null) return false;
            for (Transform current = owner.transform; current != null; current = current.parent)
            {
                if (current.name != "inXile.UI") continue;
                Canvas canvas = current.GetComponent<Canvas>();
                return canvas != null && canvas.worldCamera != null && current.gameObject.activeInHierarchy;
            }
            return false;
        }

        private static void PoolInitialized(PartyElement __instance)
        {
            if (faulted) return;
            try
            {
                if (!IsRuntimeUi(__instance)) throw new InvalidOperationException("Native PartyElement lifecycle did not establish runtime hierarchy.");
                Stack<ExplorationPortraitElement> pool = (Stack<ExplorationPortraitElement>)cachedPortraits.GetValue(__instance);
                RectTransform inactive = (RectTransform)inactiveContainer.GetValue(__instance);
                if (pool == null || inactive == null || pool.Count != 4)
                    throw new InvalidOperationException("Expected exactly four native precached portraits before extension.");
                for (int i = 4; i < capacity; i++)
                {
                    ExplorationPortraitElement portrait = Elements.SpawnElement(Elements.ElementTypes.ExplorationPortrait) as ExplorationPortraitElement;
                    if (portrait == null) throw new InvalidOperationException("Native portrait spawn returned no ExplorationPortraitElement.");
                    extraHudPortraits.Add(portrait);
                    portrait.SetParentCanvas(inactive);
                    portrait.gameObject.SetActive(false);
                    pool.Push(portrait);
                }
                hud = __instance;
                Info("UI_HUD_POOL_PREPARED instance=" + hud.GetInstanceID() + " pooled=" + pool.Count + " nativeWidget=true");
                UpdateHud();
            }
            catch (Exception error) { Fault("HUD precache", error); }
        }

        private static void HudChanged(PartyElement __instance)
        {
            if (faulted || !installed || __instance != hud) return;
            try { UpdateHud(); }
            catch (Exception error) { Fault("HUD refresh", error); }
        }

        private static bool HudAdding(PartyElement __instance, PartyMemberAI member)
        {
            if (member == null) return true;
            try
            {
                int limit = installed && !faulted ? capacity : 4;
                if (!RosterFits(limit, false, false)) throw new InvalidOperationException("HUD Add roster exceeds prepared capacity " + limit);
                Stack<ExplorationPortraitElement> pool = cachedPortraits == null ? null : cachedPortraits.GetValue(__instance) as Stack<ExplorationPortraitElement>;
                if (pool == null || pool.Count == 0) throw new InvalidOperationException("HUD Add has no prepared native portrait available.");
                return true;
            }
            catch (Exception error) { return InitializationFailed("HUD Add before pool dereference", error, false); }
        }

        private static bool HudRefreshing(PartyElement __instance)
        {
            try
            {
                int limit = installed && !faulted ? capacity : 4;
                if (!RosterFits(limit, false, false)) throw new InvalidOperationException("HUD Refresh roster exceeds prepared capacity " + limit);
                Stack<ExplorationPortraitElement> pool = cachedPortraits == null ? null : cachedPortraits.GetValue(__instance) as Stack<ExplorationPortraitElement>;
                int available = pool == null ? 0 : pool.Count + __instance.PortraitElements.Count;
                if (available < PartyCount()) throw new InvalidOperationException("HUD Refresh has fewer pooled/active portraits than actors.");
                return true;
            }
            catch (Exception error) { return InitializationFailed("HUD Refresh before enumeration", error, false); }
        }

        private static void UpdateHud()
        {
            hudReady = false;
            if (hud == null || !IsRuntimeUi(hud)) { SetReason("awaiting active runtime HUD"); return; }
            string reason;
            hudReady = NativeUiLayout.PrepareHud(hud, capacity, out reason);
            if (!hudReady) SetReason(reason + (templateReady ? string.Empty : "; callback templates=" + templateReason));
            else SetReason(templateReady ? "bounded capacity-" + capacity + " callback/profile preflight and live HUD ready; merchant/loot/effort selector successor and gameplay qualification pending; combat unqualified" : "HUD prepared; awaiting callback templates");
        }

        private static void UiUpdated()
        {
            if (!installed || faulted || Time.realtimeSinceStartup < nextPreflight) return;
            nextPreflight = Time.realtimeSinceStartup + 1f;
            try
            {
                if (!templateReady)
                {
                    string reason;
                    templateReady = NativeUiWidgets.PreflightLoadedTemplates(out reason);
                    templateReason = reason;
                    if (templateReady) Info("UI_CALLBACK_TEMPLATE_PREFLIGHT_READY readOnly=true " + reason);
                }
                if (hud != null) UpdateHud();
                else SetReason("awaiting active runtime HUD; callback templates=" + templateReason);
            }
            catch (Exception error) { Fault("UI readiness observation", error); }
        }

        private static bool PanelInitializing(PortraitPanelElement __instance)
        {
            bool originalSafe = RosterFits(4, false, false);
            if (!installed || faulted) return originalSafe;
            try
            {
                if (!RosterFits(capacity, false, false)) throw new InvalidOperationException("Shared panel roster exceeds prepared capacity.");
                NativeUiWidgets.EnsurePanel(__instance); return true;
            }
            catch (Exception error) { return InitializationFailed("shared portrait panel", error, originalSafe); }
        }

        private static bool EffortInitializing(EffortUsageWindow __instance)
        {
            bool originalSafe = false;
            try
            {
                int performers = NativeUiWidgets.PerformerCount(__instance);
                originalSafe = performers <= 4;
                if (!installed || faulted) return originalSafe;
                if (performers > capacity) throw new InvalidOperationException("Allowed effort performers exceed prepared capacity: " + performers);
                NativeUiWidgets.EnsureEffort(__instance); return true;
            }
            catch (Exception error) { return InitializationFailed("effort selector", error, originalSafe); }
        }

        private static void PanelInitialized(PortraitPanelElement __instance)
        {
            try { NativeUiLayout.RefreshSharedStrip(__instance); }
            catch (Exception error) { Fault("shared portrait strip refresh", error); }
        }

        private static void PanelSelectionChanged(PortraitPanelElement __instance, Game.Character.PC character)
        {
            try { NativeUiLayout.ScrollSharedSelection(__instance, character); }
            catch (Exception error) { Fault("shared portrait selection scroll", error); }
        }

        private static bool RecipientsInitializing(MoveItemWindow __instance)
        {
            bool originalSafe = RosterFits(4, true, false);
            if (!installed || faulted) return originalSafe;
            try
            {
                if (!RosterFits(capacity, true, false)) throw new InvalidOperationException("Recipient slots exceed capacity or use an unsupported sparse layout.");
                NativeUiWidgets.EnsureRecipients(__instance); return true;
            }
            catch (Exception error) { return InitializationFailed("item recipient selector", error, originalSafe); }
        }

        private static bool SaveRowInitializing(SaveGameEntry __instance, HeaderFileSaveData header)
        {
            bool originalSafe = header != null && (header.Companions == null || header.Companions.Count <= 3);
            if (!installed || faulted) return originalSafe;
            try
            {
                if (header == null) throw new InvalidOperationException("Missing save header.");
                if (header.Companions != null && header.Companions.Count > capacity - 1)
                    throw new InvalidOperationException("Save header companion count exceeds prepared display capacity: " + header.Companions.Count);
                NativeUiWidgets.EnsureSaveRow(__instance); return true;
            }
            catch (Exception error) { return InitializationFailed("save-row portraits", error, originalSafe); }
        }

        private static bool TradeInitializing(TradeWindow __instance)
        {
            bool originalSafe = RosterFits(4, false, true);
            if (!installed || faulted) return originalSafe;
            try
            {
                if (!RosterFits(capacity, false, true)) throw new InvalidOperationException("Living merchant party exceeds prepared capacity.");
                NativeUiWidgets.EnsureTrade(__instance); return true;
            }
            catch (Exception error) { return InitializationFailed("merchant portrait selector", error, originalSafe); }
        }

        private static bool LootInitializing(LootWindow __instance, PartyMemberAI __0, InXile.Inventory.ISlottedInventory __1)
        {
            if (__instance != null) combatLootOwners.Remove(__instance.GetInstanceID());
            bool originalSafe = RosterFits(4, true, false);
            if (!installed || faulted)
            {
                if (!originalSafe) BlockLootActions(__instance);
                return originalSafe;
            }
            try
            {
                if (!RosterFits(capacity, true, false)) throw new InvalidOperationException("Loot slots exceed prepared capacity or use an unsupported sparse layout.");
                CombatLootOwner combatOwner = null;
                if (PartyCount() > 4 && InXile.Combat.CombatState.IsInCombatExcludingStartupAndShutdown())
                    combatOwner = CaptureCombatLoot(__instance, __0, __1);
                NativeUiWidgets.EnsureLoot(__instance);
                if (combatOwner != null)
                {
                    combatOwner.Buttons = (MaskedPCButton[])NativeUiWidgets.NeedField(typeof(LootWindow), "PCButtons", typeof(MaskedPCButton[])).GetValue(__instance);
                    if (combatOwner.Buttons == null || combatOwner.Buttons.Length != capacity)
                        throw new InvalidOperationException("Combat loot prepared button array is unavailable.");
                    combatOwner.ButtonOrder = (MaskedPCButton[])combatOwner.Buttons.Clone();
                    combatLootOwners.Add(__instance.GetInstanceID(), combatOwner);
                    Info("UI_COMBAT_LOOT_OWNER_BOUND slot=" + combatOwner.Slot + " round=" + combatOwner.RoundNumber
                        + " nativeCurrentActorOnly=true nativeInitializerAndTransfersRetained=true runtimeQualification=false");
                }
                return true;
            }
            catch (Exception error)
            {
                if (!originalSafe) BlockLootActions(__instance);
                return InitializationFailed("loot portrait selector", error, originalSafe);
            }
        }

        // Only a window initialized for a packed expanded combat roster is
        // owned here. Four-member and noncombat callbacks retain native paths.
        private sealed class CombatLootOwner
        {
            internal LootWindow Window;
            internal Party Party;
            internal PartyMemberAI[] Members;
            internal PartyMemberAI[] Roster;
            internal InXile.Combat.CombatManager Manager;
            internal Combat.Combatant Combatant;
            internal InXile.Combat.RoundKeeper Keeper;
            internal InXile.Combat.Round Round;
            internal InXile.Combat.TurnTaker Turn;
            internal int RoundNumber;
            internal int Slot;
            internal PartyMemberAI Member;
            internal InXile.Inventory.PCInventory Inventory;
            internal InXile.Inventory.ISlottedInventory Loot;
            internal MaskedPCButton[] Buttons;
            internal MaskedPCButton[] ButtonOrder;
        }

        private static readonly Dictionary<int, CombatLootOwner> combatLootOwners = new Dictionary<int, CombatLootOwner>();

        private static CombatLootOwner CaptureCombatLoot(LootWindow owner, PartyMemberAI initiator, InXile.Inventory.ISlottedInventory inventory)
        {
            if (owner == null || inventory == null || !IsRuntimeUi(owner) || !RosterFits(capacity, true, false))
                throw new InvalidOperationException("Combat loot requires a runtime window, loot inventory and packed prepared roster.");
            if (!MonoBehaviourSingleton<InXile.Combat.CombatManager>.HasInstance())
                throw new InvalidOperationException("Combat loot has no existing combat manager.");
            InXile.Combat.CombatManager manager = MonoBehaviourSingleton<InXile.Combat.CombatManager>.GetInstance();
            Combat.Combatant current = manager.CurrentCombatant;
            InXile.Combat.RoundKeeper keeper = manager.RoundKeeper;
            InXile.Combat.Round round = keeper == null ? null : keeper.currentRound;
            InXile.Combat.TurnTaker turn = round == null || round.Count == 0 ? null : round[0];
            Party party = Party.GetInstance();
            PartyMemberAI[] members = party == null ? null : party.PartyMembers;
            if (!manager.IsInCombatExcludingStartupAndShutdown || current == null || current.Mob == null
                || !(current.Mob is Game.Character.PC) || turn == null || !object.ReferenceEquals(turn.combatant, current)
                || members == null || PartyCount() <= 4)
                throw new InvalidOperationException("Combat loot requires the original current PC at the current native turn head.");
            int slot = -1;
            for (int i = 0; i < members.Length; i++)
            {
                PartyMemberAI member = members[i];
                if (member == null || member.gameObject != current.Mob.gameObject) continue;
                if (slot != -1 || i >= capacity || member.Slot != i || !object.ReferenceEquals(member.Mob, current.Mob))
                    throw new InvalidOperationException("Combat loot current PC has an ambiguous or changed native party slot.");
                slot = i;
            }
            if (slot == -1) throw new InvalidOperationException("Combat loot current PC is not a primary prepared party member.");
            if (!object.ReferenceEquals(initiator, members[slot]))
                throw new InvalidOperationException("Combat loot initializer user is not the original current party actor.");
            InXile.Inventory.PCInventory selected = members[slot].GetComponent<InXile.Inventory.PCInventory>();
            if (selected == null) throw new InvalidOperationException("Combat loot current PC has no original PCInventory.");
            return new CombatLootOwner {
                Window = owner, Party = party, Members = members, Roster = (PartyMemberAI[])members.Clone(),
                Manager = manager, Combatant = current, Keeper = keeper, Round = round, Turn = turn,
                RoundNumber = keeper.CurrentRoundNumber, Slot = slot, Member = members[slot], Inventory = selected, Loot = inventory
            };
        }

        private static bool NeedsCombatLootGuard(LootWindow owner, out CombatLootOwner state)
        {
            state = null;
            if (owner != null && combatLootOwners.TryGetValue(owner.GetInstanceID(), out state)) return true;
            return PartyCount() > 4 && InXile.Combat.CombatState.IsInCombatExcludingStartupAndShutdown();
        }

        private static void RequireCombatLoot(LootWindow owner, CombatLootOwner state, bool selected, bool active)
        {
            if (!installed || faulted || applicationQuitting || state == null || owner == null
                || !object.ReferenceEquals(state.Window, owner) || !IsRuntimeUi(owner)
                || (active && (!owner.enabled || !owner.gameObject.activeInHierarchy)))
                throw new InvalidOperationException("Combat loot has no current owned runtime initialization.");
            if (!RosterFits(capacity, true, false) || !object.ReferenceEquals(Party.GetInstance(), state.Party)
                || !object.ReferenceEquals(state.Party.PartyMembers, state.Members) || state.Members.Length != state.Roster.Length)
                throw new InvalidOperationException("Combat loot party storage or packed roster changed; reopen is required.");
            for (int i = 0; i < state.Roster.Length; i++)
                if (!object.ReferenceEquals(state.Members[i], state.Roster[i]))
                    throw new InvalidOperationException("Combat loot party identity/order changed; reopen is required.");
            if (!MonoBehaviourSingleton<InXile.Combat.CombatManager>.HasInstance()
                || !object.ReferenceEquals(MonoBehaviourSingleton<InXile.Combat.CombatManager>.GetInstance(), state.Manager)
                || !state.Manager.IsInCombatExcludingStartupAndShutdown
                || !object.ReferenceEquals(state.Manager.CurrentCombatant, state.Combatant)
                || !object.ReferenceEquals(state.Manager.RoundKeeper, state.Keeper)
                || state.Keeper.CurrentRoundNumber != state.RoundNumber || !object.ReferenceEquals(state.Keeper.currentRound, state.Round)
                || state.Round.Count == 0 || !object.ReferenceEquals(state.Round[0], state.Turn)
                || !object.ReferenceEquals(state.Turn.combatant, state.Combatant)
                || state.Combatant.Mob == null || !object.ReferenceEquals(state.Combatant.Mob, state.Member.Mob)
                || state.Member.Slot != state.Slot || !object.ReferenceEquals(state.Members[state.Slot], state.Member)
                || !object.ReferenceEquals(state.Member.GetComponent<InXile.Inventory.PCInventory>(), state.Inventory))
                throw new InvalidOperationException("Combat loot current actor/turn/inventory changed; reopen is required.");
            if (!object.ReferenceEquals(NativeUiWidgets.NeedField(typeof(LootWindow), "lootInventory", typeof(InXile.Inventory.ISlottedInventory)).GetValue(owner), state.Loot))
                throw new InvalidOperationException("Combat loot container identity changed.");
            MaskedPCButton[] buttons = (MaskedPCButton[])NativeUiWidgets.NeedField(typeof(LootWindow), "PCButtons", typeof(MaskedPCButton[])).GetValue(owner);
            if (buttons == null || !object.ReferenceEquals(buttons, state.Buttons) || buttons.Length != capacity || state.ButtonOrder == null)
                throw new InvalidOperationException("Combat loot prepared native button array changed.");
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || !object.ReferenceEquals(buttons[i], state.ButtonOrder[i])
                    || buttons[i].gameObject.activeSelf != (i == state.Slot))
                    throw new InvalidOperationException("Combat loot must retain only the native-current actor button as eligible.");
            if (selected && ((int)NativeUiWidgets.NeedField(typeof(LootWindow), "selectedPCIndex", typeof(int)).GetValue(owner) != state.Slot
                || !object.ReferenceEquals(NativeUiWidgets.NeedField(typeof(LootWindow), "selectedPartyMemberInventory", typeof(InXile.Inventory.ISlottedInventory)).GetValue(owner), state.Inventory)))
                throw new InvalidOperationException("Combat loot selected inventory is not the original current actor inventory.");
        }

        private static bool RejectCombatLoot(LootWindow owner, Exception error)
        {
            BlockLootActions(owner);
            return InitializationFailed("combat loot ownership", error, false);
        }

        private static bool LootSelectingInitialPC(LootWindow __instance)
        {
            if (applicationQuitting) return false;
            CombatLootOwner state;
            if (!NeedsCombatLootGuard(__instance, out state)) return true;
            try
            {
                RequireCombatLoot(__instance, state, false, false);
                // Native InitializePCButtons already admitted this one actor.
                // Seed only the transient index; original SelectInitialPC then
                // calls original ClickPCButton and assigns that native inventory.
                NativeUiWidgets.NeedField(typeof(LootWindow), "selectedPCIndex", typeof(int)).SetValue(__instance, state.Slot);
                return true;
            }
            catch (Exception error) { return RejectCombatLoot(__instance, error); }
        }

        private static bool LootSelectingPC(LootWindow __instance, int __0)
        {
            if (applicationQuitting) return false;
            CombatLootOwner state;
            if (!NeedsCombatLootGuard(__instance, out state)) return true;
            try
            {
                RequireCombatLoot(__instance, state, false, false);
                if (__0 != state.Slot) throw new InvalidOperationException("Combat loot cannot select a non-current party inventory.");
                return true;
            }
            catch (Exception error) { return RejectCombatLoot(__instance, error); }
        }

        private static bool LootItemAction(LootWindow __instance, int __0, InXile.Inventory.ISlottedInventory __1)
        {
            if (applicationQuitting) return false;
            CombatLootOwner state;
            if (!NeedsCombatLootGuard(__instance, out state)) return true;
            try
            {
                RequireCombatLoot(__instance, state, true, true);
                if (__0 < 0 || !object.ReferenceEquals(__1, state.Loot))
                    throw new InvalidOperationException("Combat loot item callback has a foreign inventory or invalid slot.");
                return true; // Native Get/Add, slot clearing, tooltip and empty-container effects remain native.
            }
            catch (Exception error) { return RejectCombatLoot(__instance, error); }
        }

        private static bool LootAllAction(LootWindow __instance)
        {
            if (applicationQuitting) return false;
            CombatLootOwner state;
            if (!NeedsCombatLootGuard(__instance, out state)) return true;
            try { RequireCombatLoot(__instance, state, true, true); return true; }
            catch (Exception error) { return RejectCombatLoot(__instance, error); }
        }

        private static bool LootItemInfoAction(LootWindow __instance)
        {
            // This only guards entry to the original native details window.
            // Its own CanUse/CanTransfer/CanDrop predicates remain unchanged.
            return LootAllAction(__instance);
        }

        private static void BlockLootActions(LootWindow owner)
        {
            if (owner == null) return;
            // Clear only this window's transient references. No inventory item,
            // actor, quest or save state is edited by rejecting initialization.
            try
            {
                foreach (UnityEngine.UI.Selectable control in owner.GetComponentsInChildren<UnityEngine.UI.Selectable>(true)) control.interactable = false;
                CanvasGroup group = owner.GetComponent<CanvasGroup>();
                if (group == null) group = owner.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                NativeUiWidgets.NeedField(typeof(LootWindow), "selectedPartyMemberInventory", typeof(InXile.Inventory.ISlottedInventory)).SetValue(owner, null);
                NativeUiWidgets.NeedField(typeof(LootWindow), "lootInventory", typeof(InXile.Inventory.ISlottedInventory)).SetValue(owner, null);
                NativeUiWidgets.NeedField(typeof(LootWindow), "selectedPCIndex", typeof(int)).SetValue(owner, -1);
                owner.Hide(true);
                owner.enabled = false;
                owner.gameObject.SetActive(false);
                Info("UI_LOOT_ACTIONS_BLOCKED transientInventoryReferencesCleared=true controlsDisabled=true nativeHideCancelled=true restartRequired=true noInventoryMutation=true");
            }
            catch (Exception error)
            {
                // Even if native Hide fails, stop this window's key polling and
                // hide its descendants. The process must restart after a fault.
                owner.enabled = false;
                owner.gameObject.SetActive(false);
                Fault("loot action rejection", error);
            }
        }

        private static void TradeSelectionChanged(TradeWindow __instance, int portraitIndex)
        { try { NativeExtendedSelectors.Select(__instance, portraitIndex); } catch (Exception error) { Fault("merchant selection scroll", error); } }

        private static void LootSelectionChanged(LootWindow __instance, int slotID)
        {
            if (faulted || applicationQuitting) return;
            try { NativeExtendedSelectors.Select(__instance, slotID); } catch (Exception error) { Fault("loot selection scroll", error); }
        }

        private static void EffortSelectionChanged(EffortUsageWindow __instance, int __0)
        { try { NativeExtendedSelectors.Select(__instance, __0); } catch (Exception error) { Fault("effort selection scroll", error); } }

        private static bool InitializationFailed(string surface, Exception error, bool originalSafe)
        {
            Fault(surface, error);
            Info("UI_INITIALIZATION_FAIL_CLOSED surface=" + surface + " originalAllowed=" + originalSafe + " rosterUnchanged=true restartRequired=true");
            // Calling an unprepared fixed-array native initializer on an expanded
            // roster would immediately index past four. Do not execute it on fault.
            return originalSafe;
        }

        private static bool RosterFits(int limit, bool actualSlots, bool livingOnly)
        {
            Party party = Party.GetInstance();
            if (party == null || party.PartyMembers == null) return false;
            int count = 0;
            bool gap = false;
            PartyMemberAI[] members = party.PartyMembers;
            for (int slot = 0; slot < members.Length; slot++)
            {
                PartyMemberAI member = members[slot];
                if (member == null) { gap = true; continue; }
                if (actualSlots && (slot >= limit || gap)) return false;
                if (livingOnly && member.Mob == null) return false;
                if (livingOnly && member.Mob.IsDead()) continue;
                count++;
            }
            return count <= limit;
        }

        internal static int PartyCount()
        {
            Party party = Party.GetInstance();
            if (party == null || party.PartyMembers == null) return 0;
            int count = 0;
            foreach (PartyMemberAI member in party.PartyMembers) if (member != null) count++;
            return count;
        }

        private static void SetReason(string reason)
        {
            if (lastReason == reason) return;
            lastReason = reason;
            Info("UI_READINESS hud=" + HudReady + " targets=" + UiTargetsReady + " canExpand=" + CanExpand + " reason=" + reason);
        }

        internal static void Info(string value) { if (log != null) log.LogInfo(value); }

        internal static void Fault(string context, Exception error)
        {
            faulted = true;
            hudReady = false;
            lastReason = context + ":" + error.GetType().Name + ":" + error.Message;
            if (log != null) log.LogError("UI_SUPPORT_FAULT capClosed=true restartRequired=true context=" + context + " " + error);
        }

        internal static void BeginApplicationQuit()
        {
            if (applicationQuitting) return;
            applicationQuitting = true;
            installed = false;
            hudReady = false;
            templateReady = false;
            lastReason = "application quit; native UI state retained until process exit";
            // Managed state/logging only. In particular do not call PartyCount,
            // Unity object null checks, widget cleanup or native HUD callbacks.
            Info("UI_APPLICATION_QUIT capClosed=true skipNativeRefresh=true skipRuntimeRestore=true skipGameRosterAccess=true skipReparentDestroy=true");
        }

        public static void Cleanup()
        {
            if (applicationQuitting)
            {
                Info("UI_QUIT_CLEANUP_SKIPPED skipNativeRefresh=true skipRuntimeRestore=true skipGameRosterAccess=true skipReparentDestroy=true");
                return;
            }
            installed = false;
            hudReady = false;
            templateReady = false;
            bool restore = PartyCount() <= 4;
            NativeUiWidgets.Cleanup(restore);
            NativeUiLayout.Cleanup(restore);
            if (restore && hud != null && cachedPortraits != null)
            {
                Stack<ExplorationPortraitElement> pool = cachedPortraits.GetValue(hud) as Stack<ExplorationPortraitElement>;
                if (pool != null)
                {
                    // A plugin-created widget may be active even with only three
                    // members because the native pool is LIFO. Refresh through the
                    // native lifecycle before pruning extras, then rebuild from four
                    // retained native widgets rather than destroying a linked actor.
                    hud.RefreshList();
                    List<ExplorationPortraitElement> retained = new List<ExplorationPortraitElement>();
                    while (pool.Count > 0) retained.Add(pool.Pop());
                    foreach (ExplorationPortraitElement portrait in retained)
                    {
                        if (!extraHudPortraits.Contains(portrait)) pool.Push(portrait);
                        else if (portrait != null) { portrait.CleanupReferences(); UnityEngine.Object.Destroy(portrait.gameObject); }
                    }
                    // Active extras are intentionally retained until process exit;
                    // deleting a displayed native widget would strand _items links.
                    foreach (ExplorationPortraitElement portrait in extraHudPortraits)
                        if (portrait != null && portrait.gameObject.activeSelf)
                            Info("UI_CLEANUP_RESTART_REQUIRED activeExtraNativePortrait=" + portrait.GetInstanceID());
                }
            }
            else if (!restore) Info("UI_CLEANUP_RESTART_REQUIRED activeExpandedRoster=true");
            extraHudPortraits.Clear();
            hud = null;
            SetReason("disabled; restart required for complete runtime UI teardown");
        }
    }
}
