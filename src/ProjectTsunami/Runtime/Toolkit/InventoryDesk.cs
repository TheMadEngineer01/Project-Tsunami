// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Character;
using InXile;
using InXile.Inventory;
using InXile.Merchants;
using UnityEngine;
using System.Globalization;
using HarmonyLib;
using InXile.Combat;
using InXile.SaveLoad;
using UnityEngine.SceneManagement;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static UnifiedPreferences inventoryConfig;
        private static readonly Dictionary<string,int> transferOptions = new Dictionary<string,int>();
        private static readonly Dictionary<string,PanelSetting> transferKeys = new Dictionary<string,PanelSetting>();
        private static int transferRevision;
        private static Harmony transferHooks;
        private static Player transferPlayer;
        private static Scene transferScene;
        private static bool hookFault, readyToTransfer;
        internal static void InventoryConfigure(UnifiedPreferences preferences)
        {
            inventoryConfig = preferences;
            transferRevision++;
            transferKeys.Clear();
            transferOptions.Clear();
            foreach (PanelSetting setting in InventoryProfileOptions())
            {
                transferKeys.Add(setting.Name, setting);
                string s = preferences == null ? setting.Current : setting.ReadSaved(preferences);
                transferOptions.Add(setting.Name, setting.IsBoolean ? (s == "true" ? 1 : 0)
                    : int.Parse(s,CultureInfo.InvariantCulture));
            }
            if (!TransferOn("invCollect")) ReleaseClaims(false);
            else if (TransferOn("invConfirm")) RequireApproval();
        }

        private static int TransferValue(string key)
        {
            int value;
            return transferOptions.TryGetValue(key, out value) ? value : 0;
        }

        private static bool TransferOn(string key) { return TransferValue(key) == 1; }

        private void TransferOption(string key)
        {
            PanelSetting option;
            if (!transferKeys.TryGetValue(key, out option)) return;
            int at = TransferValue(key), rev = transferRevision;
            string detail = option.IsBoolean ? T(at == 0 ? "disabled" : "enabled") : T(key + "Help");
            if (key == "invClean" || key == "invKeep") detail += " · " + T("invSaleWarning");
            if (key == "invCollect" || key == "invConfirm") detail += " · " + T("invLootHelp");
            if (hookFault || inventoryConfig == null) { See(T(key), T("blocked")); return; }
            Edit(T(key),detail,at,0,(int)option.Maximum,at == 0 ? 1 : 0,
                key == "invClean" || key == "invKeep" ? "invSaleWarning" : "invPrefHelp",
                delegate { return rev == transferRevision && !hookFault && inventoryConfig != null; },
                delegate(int requested) {
                    string s = option.IsBoolean ? (requested==1 ? "true":"false") : N(requested);
                    inventoryConfig.Save(new Dictionary<string,string> { {option.Key,s} });
                    InventoryConfigure(inventoryConfig);
                    return Readback(TransferValue(key),requested);
                },key);
        }

        private void InventoryDesk(int page)
        {
            if (page == 0) CatalogDesk();
            else if (page == 1) LootDesk();
            else if (page == 2) ShopDesk();
            else if (page == 3) OutfitDesk();
        }

        private static bool TransferSafe()
        {
            return readyToTransfer && !hookFault && !GameState.ApplicationQuitting
                && GameState.Instance != null && GameState.Mode != null && !GameState.Instance.TrialOfIron
                && !GameState.Mode.TrialOfIron && !GameState.IsLoading && !SaveLoadExecutor.IsSaving()
                && !SaveLoadExecutor.IsLoadingData() && transferPlayer != null
                && GameState.s_playerCharacter == transferPlayer && transferPlayer.PC != null
                && !transferPlayer.PC.IsDead() && transferScene == SceneManager.GetActiveScene()
                && transferScene.isLoaded && Party.GetInstance() != null && Party.GetInstance().IsInParty(transferPlayer.PC);
        }

        private static void InventoryHooks()
        {
            var owner = new Harmony("org.jecs.projecttsunami.inventory");
            transferHooks = owner;
            MethodInfo sale = typeof(PlayerToMerchantMoneyBasedTrade).GetMethod("Transfer",
                new[] { typeof(TradeParty), typeof(TradeParty), typeof(InventoryItem), typeof(int) });
            MethodInfo drop = typeof(LootOnDeath).GetMethod("HandleMobDead",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            MethodInfo cloak = typeof(PCEquipment).GetMethod("GetCloakAppearance",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (sale == null || drop == null || sale.ReturnType != typeof(bool)) throw new MissingMethodException();
            RuntimePatches.Add(owner, sale, new HarmonyMethod(typeof(NativeToolkit),"BeforeTsunamiSale"),
                new HarmonyMethod(typeof(NativeToolkit),"AfterTsunamiSale"));
            RuntimePatches.Add(owner, drop, null, new HarmonyMethod(typeof(NativeToolkit),"AfterTsunamiDrop"));
            if (cloak != null && cloak.ReturnType == typeof(AppearancePiece))
                RuntimePatches.Add(owner,cloak,null,new HarmonyMethod(typeof(NativeToolkit),"TsunamiCloak"));
            EventInfoBase<EventInfo_CrisisEnded>.Subscribe(AfterTsunamiCrisis);
            EventInfoBase<EventInfo_CutsceneStarted>.Subscribe(BeforeTsunamiFilm);
            EventInfoBase<EventInfo_SceneChangingPreFade>.Subscribe(BeforeTsunamiTravel);
        }

        private static void RemoveInventoryHooks()
        {
            if (transferHooks == null) return;
            EventInfoBase<EventInfo_CrisisEnded>.Unsubscribe(AfterTsunamiCrisis);
            EventInfoBase<EventInfo_CutsceneStarted>.Unsubscribe(BeforeTsunamiFilm);
            EventInfoBase<EventInfo_SceneChangingPreFade>.Unsubscribe(BeforeTsunamiTravel);
            RuntimePatches.Remove(transferHooks);
            transferHooks = null;
        }

        private static void ReleaseInventory(bool newGame)
        {
            ReleaseClaims(newGame);
            ResetCatalog();
            ClearSales();
            ResetOutfit();
            transferPlayer = null;
            transferScene = default(Scene);
        }

        internal static void InventoryTick(bool enabled)
        {
            try
            {
                readyToTransfer = enabled;
                if (!enabled || GameState.ApplicationQuitting || hookFault) return;
                Player current = GameState.s_playerCharacter;
                if (current == null || GameState.IsLoading || SaveLoadExecutor.IsLoadingData())
                {
                    if (!ReferenceEquals(transferPlayer,null)) ReleaseInventory(current == null);
                    return;
                }
                Scene active = SceneManager.GetActiveScene();
                if (!active.isLoaded) return;
                if (!ReferenceEquals(current,transferPlayer) || active != transferScene)
                {
                    ReleaseInventory(false);
                    transferPlayer = current;
                    transferScene = active;
                }
                if (transferHooks == null && EventManager.HasInstance()) InventoryHooks();
                if (transferHooks == null || SaveLoadExecutor.IsSaving()) return;
                if (pendingLoot.Count>0 && TransferSafe()) TickLoot();
                if (invScan!=null) TickCatalog();
            }
            catch (Exception)
            {
                hookFault = true;
                readyToTransfer = false;
                try { RemoveInventoryHooks(); } catch (Exception) { }
                ReleaseInventory(true);
                throw;
            }
        }

        internal static void InventoryShutdown()
        {
            readyToTransfer = false;
            try { RemoveInventoryHooks(); }
            finally
            {
                ReleaseInventory(true);
                inventoryConfig = null;
                transferOptions.Clear();
                transferKeys.Clear();
                hookFault = false;
            }
        }

        private sealed class Recipient
        {
            internal PC Actor;
            internal PCInventory Bag;
            internal PCEquipment Gear;
            internal PartyMemberAI Member;
            internal int Slot;
            internal Guid Companion;
            internal string Title;

            internal bool Valid()
            {
                if (Actor == null || Bag == null || Gear == null || Actor.GetComponent<PCInventory>() != Bag
                    || Actor.equipment != Gear || !Actor.gameObject.activeInHierarchy || Actor.IsReflection || Actor.IsDead()
                    || Member == null || Member.Slot != Slot || Member.Secondary || Member.Mob != Actor
                    || Party.GetInstance() == null || !Party.GetInstance().IsInParty(Actor)) return false;
                if (Companion == Guid.Empty) return GameState.s_playerCharacter.PC == Actor;
                CompanionInstanceID id = Actor.GetComponent<CompanionInstanceID>();
                return id != null && id.Guid == Companion && id.Companion != CompanionNames.Companions.Invalid;
            }
        }

        private static Recipient RecipientFor(PC actor)
        {
            if (actor == null || GameState.s_playerCharacter == null) return null;
            PartyMemberAI member = actor.GetComponent<PartyMemberAI>();
            if (member == null || member.Slot < 0) return null;
            CompanionInstanceID identity = actor.GetComponent<CompanionInstanceID>();
            bool lead = actor == GameState.s_playerCharacter.PC;
            if (!lead && (identity == null || identity.Guid == Guid.Empty)) return null;
            var r = new Recipient { Actor=actor, Member=member, Slot=member.Slot, Bag=actor.GetComponent<PCInventory>(),
                Gear=actor.equipment as PCEquipment, Companion=lead ? Guid.Empty : identity.Guid,
                Title=Clean(actor.Name())+" · #"+N(member.Slot+1) };
            return r.Valid() ? r : null;
        }

        private List<Recipient> Recipients()
        {
            var list = new List<Recipient>();
            var identities = new HashSet<Guid>();
            foreach (PC pc in Characters())
            {
                Recipient r = RecipientFor(pc);
                if (r == null || !Eligible(pc)) continue;
                if (!identities.Add(r.Companion)) return new List<Recipient>();
                list.Add(r);
            }
            return list;
        }

        private static bool DirectBag(Recipient r)
        {
            var active = r.Gear.GetActiveWeaponSet();
            if (r.Companion != Guid.Empty || active != null && !active.IsEmpty()) return true;
            foreach (var set in r.Gear.GetWeaponSets()) if (set != null && !set.IsEmpty()) return true;
            return false;
        }

        private static int CypherSpace(Recipient r)
        {
            int count = 0;
            foreach (InventoryItem entry in r.Bag)
            {
                if (entry == null || entry.Instance == null || entry.Count <= 0) return 0;
                var use = entry.Instance as ItemInstance_Usable;
                if (use != null && use.IsCypher) count = checked(count + entry.Count);
            }
            return r.Actor.CypherLimit < count ? 0 : r.Actor.CypherLimit - count;
        }

        private static bool HasSlot(PCInventory bag)
        {
            if (!bag.AnyFreeSlots()) return false;
            int free = bag.FirstSlotWithoutItem();
            return free >= 0 && free < bag.HiddenItemSlotOffset && !bag.HasItemInSlot(free);
        }

        private static bool Equipped(Recipient r, InventoryItem item)
        {
            if (r.Gear.Has(item)) return true;
            foreach (WeaponSet set in r.Gear.GetWeaponSets()) if (set != null && set.Has(item)) return true;
            var equip = item.Instance as ItemInstance_Equipable;
            return equip != null && (equip.IsEquipped || equip.CannotUnequip);
        }

        private static readonly FieldInfo StackData = typeof(ItemInstance_Stackable).GetField("itemStack",
            BindingFlags.NonPublic | BindingFlags.Instance);
        private static int MaxStack(InventoryItem e)
        {
            if (e == null || !e.IsStackable() || StackData == null) return 0;
            var stack = StackData.GetValue(e.Instance) as ItemStack;
            return stack == null ? 0 : stack.MaxStackSize;
        }

        private static bool IdentityIn(ISlottedInventory bag, InventoryItem item)
        {
            if (bag == null || item == null || item.Instance == null || !ReferenceEquals(bag.Get(item),item)) return false;
            var owner = item.Owner as IInventory;
            return owner != null && bag.IsSameInventory(owner) && item.Count > 0;
        }
    }
}
