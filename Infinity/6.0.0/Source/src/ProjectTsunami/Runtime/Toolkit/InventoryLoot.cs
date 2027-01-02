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
using InXile.Combat;
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // Tracked identity is the exact fresh native bag + slot + instance, never a template for respawn.
        private sealed class DropClaim
        {
            internal InventoryContainerLootBag Source;
            internal int Slot, Count;
            internal InventoryItem Item;
            internal ItemInstance Instance;
            internal ItemTemplate Template;
            internal Recipient Target;
            internal bool Review;
            internal string Label17;
            internal bool Valid()
            {
                return Source != null && Source.isActiveAndEnabled && Source.gameObject.scene == transferScene
                    && Source.gameObject.activeInHierarchy && !Source.HasBeenOpened && Source.IsRevealed
                    && Source.Get(Slot) == Item && IdentityIn(Source,Item)
                    && Item.Count == Count && Item.Instance == Instance && Template != null
                    && Instance.ItemTemplate == Template && Target.Valid();
            }
        }

        private static readonly List<DropClaim> pendingLoot = new List<DropClaim>();
        private static int lootAccepted, lootSkipped, lootFailures, lootStale, lootRevision;
        private static bool transferring, deferredCrisis;
        private static float nextCollection;
        private static string lootSummary;
        private static float showLootUntil;
        private static Recipient lootReceiver;

        private static void RequireApproval()
        {
            foreach (var claim in pendingLoot) claim.Review = true;
            lootRevision++;
        }

        private static void ReleaseClaims(bool clear)
        {
            if (!clear)
            {
                foreach (var claim in pendingLoot) { lootStale += claim.Count; lootSkipped += claim.Count; }
            }
            else
            {
                lootAccepted = lootSkipped = lootFailures = lootStale = 0;
                lootSummary = null;
                showLootUntil = 0;
            }
            lootReceiver = null;
            pendingLoot.Clear();
            deferredCrisis = false;
            lootRevision++;
        }

        private static void AfterTsunamiDrop(LootOnDeath __instance, EventInfo_MobDead __0)
        {
            try
            {
                if (!TransferOn("invCollect") || !TransferSafe() || transferring || __instance == null
                    || __instance.GetType() != typeof(LootOnDeath) || !CombatState.IsInCombatIncludingStartupAndShutdown()
                    || __0 == null || __0.mobDead == null || __0.mobDead is PC || __0.mobDead.gameObject != __instance.gameObject
                    || !__0.mobDead.IsDead() || __0.mobDead.faction == null || !__0.mobDead.faction.IsPlayerHostileTowards()) return;
                RecordDrop(__instance.Lootable as InventoryContainerLootBag);
            }
            catch (Exception) { lootFailures++; }
        }

        private static void RecordDrop(InventoryContainerLootBag source)
        {
            if (!TransferOn("invCollect") || !TransferSafe() || transferring
                || source == null || source.GetType() != typeof(InventoryContainerLootBag)
                || source.HasBeenOpened || !source.isActiveAndEnabled || source.gameObject.scene != transferScene
                || !source.IsRevealed || !source.IsVisible || source.GetComponent<Merchant>() != null) return;
            Recipient target = lootReceiver ?? RecipientFor(transferPlayer.PC);
            if (target == null || !target.Valid()) return;
            foreach (int slot in source.SlotsWithItems())
            {
                InventoryItem row = source.Get(slot);
                if (slot < 0 || !IdentityIn(source,row)) continue;
                if (pendingLoot.Exists(delegate(DropClaim e) { return ReferenceEquals(e.Item,row); })) continue;
                if (row.Count > 100000 || pendingLoot.Count >= 512)
                { lootFailures++; continue; }
                if (!items17Seen.First(row)) continue;
                var claim = new DropClaim { Source=source, Slot=slot, Count=row.Count, Item=row,
                    Label17=Public17(row.Instance.ItemTemplate,false)?Clean(row.Instance.DisplayName):"Protected item",
                    Instance=row.Instance, Template=row.Instance.ItemTemplate, Target=target, Review=TransferOn("invConfirm") };
                if (!AllowedDrop(claim)) { Items17Report(claim,"Blocked by filters or protection · Left at source");lootSkipped += row.Count; continue; }
                pendingLoot.Add(claim);
                lootRevision++;
            }
        }

        private static bool AllowedDrop(DropClaim claim)
        {
            var item = claim.Template;
            if (item == null || claim.Instance.QuestItem || claim.Instance.IsArtifact || claim.Instance.IsOddity
                || !claim.Instance.CanDrop() || item.hideItemDataInTooltips || item.value < 0) return false;
            int range = TransferValue("invRange");
            if (!InventoryPolicy.InRange(Vector3.Distance(claim.Target.Actor.transform.position,claim.Source.transform.position),range))
                return false;
            bool money=claim.Instance is ItemInstance_Currency;
            if (money ? item.GetType()!=typeof(ItemTemplate_Currency) : !AllowedCatalogItem(item,false)) return false;
            var use = item as ItemTemplate_Usable;
            return InventoryPolicy.LootCategory(money,item is ItemTemplate_Equipable,use!=null && use.isCypher,
                TransferOn("invMoney"),TransferOn("invEquipment"),TransferOn("invCyphers"),TransferOn("invSupplies"),
                item.value,TransferValue("invMinimum"),item.Rank,TransferValue("invMinRank"));
        }

        private static void AfterTsunamiCrisis(EventInfo_CrisisEnded info)
        {
            if (TransferOn("invCrisis")) TryAutomaticLoot(false);
        }

        private static void BeforeTsunamiFilm(EventInfo_CutsceneStarted info)
        {
            if (TransferOn("invFilm")) TryAutomaticLoot(true);
        }

        private static void BeforeTsunamiTravel(EventInfo_SceneChangingPreFade info)
        {
            try
            {
                if (info == null || info.IsNewSession) { ReleaseClaims(true); return; }
                if (TransferOn("invLeave")) TryAutomaticLoot(true);
                ReleaseClaims(false);
            }
            catch (Exception) { lootFailures++; ReleaseClaims(false); }
        }

        private static void TryAutomaticLoot(bool boundary)
        {
            try
            {
                if (!TransferOn("invCollect") || !TransferSafe() || pendingLoot.Count == 0 || transferring) return;
                if (!boundary && (Windows.IsAnyWindowOpen() || Conditionals.IsInConversation() || Cutscene.CutsceneActive))
                {
                    deferredCrisis = true;
                    nextCollection = Time.unscaledTime;
                    return;
                }
                ProcessLoot(false);
            }
            catch (Exception) { lootFailures++; }
        }

        private static bool InteractiveLoot()
        {
            return !CombatState.IsInCombatIncludingStartupAndShutdown() && !Cutscene.CutsceneActive
                && !Conditionals.IsInConversation() && !Windows.IsAnyWindowOpen()
                && !SceneTransitionManager.GetInstance().InTransition;
        }

        private static void TickLoot()
        {
            if (pendingLoot.Count == 0 || !TransferOn("invCollect") || Time.unscaledTime < nextCollection) return;
            nextCollection = Time.unscaledTime + 0.5f;
            if (!InteractiveLoot()) return;
            ExpireLoot();
            if (deferredCrisis && TransferOn("invCrisis"))
            {
                deferredCrisis = false;
                TryAutomaticLoot(false);
            }
            else if (TransferValue("invDelay") > 0)
            {
                nextCollection = Time.unscaledTime + TransferValue("invDelay");
                TryAutomaticLoot(false);
            }
        }

        private static void ExpireLoot()
        {
            for (int i = pendingLoot.Count - 1; i >= 0; --i)
            {
                var claim = pendingLoot[i];
                if (claim.Valid()) continue;
                Items17Report(claim,"Stale source or recipient · Not resubmitted");
                lootStale += claim.Count;
                lootSkipped += claim.Count;
                pendingLoot.RemoveAt(i);
                lootRevision++;
            }
        }

        private static int Units(ISlottedInventory bag, ItemTemplate template)
        {
            int units = 0;
            foreach (InventoryItem row in bag)
                if (SameTemplate(row,template)) units = checked(units + row.Count);
            return units;
        }

        // Match the game's ordinary loot-click path. Ownership events remove a transferred native instance.
        // A split is necessary only at a full destination with an existing non-full stack.
        private static int MoveClaim(DropClaim claim,bool preview=false)
        {
            var bag = claim.Target.Bag;
            var template = claim.Template;
            var entry = claim.Item;
            if (!claim.Valid() || !AllowedDrop(claim) || !claim.Source.IsUsable || !claim.Source.IsVisible) return 0;
            if (template is ItemTemplate_Weapon || template is ItemTemplate_Offhand)
                if (!DirectBag(claim.Target)) return 0;
            var use = entry.Instance as ItemInstance_Usable;
            if (use != null && use.IsCypher && (CypherSpace(claim.Target) == 0 || entry.Count != 1)) return 0;
            int count = entry.Count, take = count;
            int cash = transferPlayer.shins;
            bool currency = entry.Instance is ItemInstance_Currency;
            long proceeds = currency ? (long)count * entry.Instance.UnitValue : 0;
            if (cash < 0 || proceeds < 0 || cash + proceeds > int.MaxValue) return 0;
            int before = Units(bag,template);
            if (!currency)
            {
                if ((long)before + count > int.MaxValue) return 0;
                if (entry.IsStackable() && !entry.IsStackFull() && MaxStack(entry) < count) return 0;
                if (!HasSlot(bag))
                {
                    take = 0;
                    foreach (InventoryItem row in bag)
                    {
                        if (!SameTemplate(row,template) || !row.IsStackable() || !entry.IsStackable()
                            || !IdentityIn(bag,row) || row.IsStackFull()) continue;
                        take += InventoryPolicy.Available(row.Count,MaxStack(row),false,false,count-take);
                        if (take == count) break;
                    }
                    if (take == 0) return 0;
                }
            }
            if (!TransferSafe() || !claim.Valid()) return 0;
            if (preview) return take;
            InventoryItem transfer = take == count ? entry : entry.Split(take);
            if (transfer == null || transfer.Count != take) return -1;
            if (!bag.Add(transfer))
            {
                if (take != count && transfer.Count == take && transfer.Owner == null && claim.Source.Has(entry))
                    entry.Merge(transfer);
                return -1;
            }
            int remaining = claim.Source.Has(entry) ? entry.Count : 0;
            if (remaining != count - take || transferPlayer.shins != cash + proceeds) return -1;
            if (!currency && !InventoryPolicy.Balanced(count,before,remaining,Units(bag,template),take)) return -1;
            return take;
        }

        private static void ProcessLoot(bool consent)
        {
            if (transferring || !TransferSafe() || !TransferOn("invCollect")) return;
            transferring = true;
            try
            {
                for (int i = pendingLoot.Count - 1; i >= 0; --i)
                {
                    if (!TransferSafe() || !TransferOn("invCollect")) break;
                    var claim = pendingLoot[i];
                    if (!InventoryPolicy.Authorized(claim.Review,TransferOn("invConfirm"),consent)) continue;
                    pendingLoot.RemoveAt(i); // never submit the same line again, even on re-entry
                    lootRevision++;
                    if (!claim.Valid()) { Items17Report(claim,"Stale · Not resubmitted");lootStale += claim.Count; lootSkipped += claim.Count; continue; }
                    int amount=-1;
                    try { amount=MoveClaim(claim); }
                    finally
                    {
                        Items17Report(claim,Items17Policy.Loot(claim.Count,amount)
                            +(amount==0?" · Filters, source or bag capacity":amount>0 && amount<claim.Count?" · Existing stacks filled":""));
                    }
                    if (amount < 0) { lootFailures++; break; }
                    lootAccepted += amount;
                    lootSkipped += claim.Count-amount;
                    if (i > pendingLoot.Count) break;
                }
            }
            catch (Exception) { lootFailures++; }
            finally { transferring = false; }
        }

        private string LootStatus()
        {
            int queued = 0;
            foreach (var claim in pendingLoot) queued += claim.Count;
            return T("invMoved")+" "+N(lootAccepted)+" · "+T("invSkipped")+" "+N(lootSkipped)
                +" · "+T("invWaiting")+" "+N(queued)+" · "+T("invStale")+" "+N(lootStale)
                +" · "+T("failed")+" "+N(lootFailures);
        }

        internal string InventoryNotice()
        {
            try
            {
                if (!TransferOn("invSummary") || !TransferSafe() || !InteractiveLoot()
                    || pendingLoot.Count == 0 && lootAccepted == 0 && lootSkipped == 0 && lootFailures == 0) return null;
                string status = LootStatus();
                if (status != lootSummary) { lootSummary = status; showLootUntil = Time.unscaledTime + 8f; }
                if (Time.unscaledTime > showLootUntil && pendingLoot.Count == 0) return null;
                return status;
            }
            catch (Exception) { return null; }
        }

        private void LootDesk()
        {
            if (writable) ExpireLoot();
            Items17Salvage();
            See(T("invSalvage"), LootStatus());
            if (pendingLoot.Count != 0)
            {
                int version = lootRevision, config = transferRevision;
                Func<bool> intact = delegate {
                    return TransferSafe() && TransferOn("invCollect") && lootRevision == version
                        && transferRevision == config && pendingLoot.Count > 0 && pendingLoot.TrueForAll(
                            delegate(DropClaim c) { return c.Valid() && AllowedDrop(c); });
                };
                Edit(T("invClaim")+" · Approve pending drops", LootStatus(), 0,1,1,1, "invLootHelp",intact,delegate(int value) {
                    int failures = lootFailures;
                    ProcessLoot(true);
                    return failures == lootFailures ? LootStatus() : null;
                });
                Edit(T("invDecline")+" · Leave at source",LootStatus(),0,1,1,1,"invDeclineHelp",
                    delegate { return version == lootRevision; }, delegate(int value) {
                        foreach (var claim in pendingLoot) { lootSkipped += claim.Count;Items17Report(claim,"Declined · Left at source"); }
                        pendingLoot.Clear(); lootRevision++;
                        return LootStatus();
                    });
                foreach (var claim in pendingLoot)
                    if (claim.Valid() && (claim.Review || TransferOn("invPreview"))) Items17Preview(claim);
            }
            for (int n=items17LootLog.Count-1;n>=0;n--) See(items17LootLog[n],"Current area");
            foreach (string key in LootSwitches) TransferOption(key);
            foreach (string key in new[] {"invRange","invMinimum","invMinRank","invDelay"}) TransferOption(key);
            var prior = lootReceiver;
            foreach (var candidate in Recipients())
            {
                Recipient next = candidate;
                bool active = prior == null ? next.Actor == hero : next.Actor == prior.Actor;
                string title = T("invRoute")+" · "+next.Title;
                if (active) See(title,T("active"));
                else Edit(title, T("session"),0,1,1,1,"invRouteHelp",delegate { return next.Valid() && prior == lootReceiver; },
                    delegate(int value) { lootReceiver=next; return next.Title; });
            }
        }
    }
}
