// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.Collections.Generic;
using InfinityToolkit;
using InXile;
using InXile.Inventory;

namespace ProjectTsunami.Runtime
{
    // A player-directed creation is independent of delivery, recovery and claims.
    // Capture the usual native guard without entering the inventory desk.
    internal sealed partial class NativeToolkit
    {
        private static string interruptedBatch=null;
        private bool outfitRequest, outfitCaptured;
        private int otherBags17,otherGear17;
        private Recipient outfitOwner;
        private ItemManager outfitManager;
        private string outfitParty;
        private BagStamp outfitStamp;
        private int outfitShins;

        private bool OutfitSnapshot()
        {
            outfitCaptured=false;
            outfitRequest=true;
            try { Search(OutfitSection,""); }
            finally { outfitRequest=false; }
            if (!outfitCaptured || session==Guid.Empty || !MonoBehaviourSingleton<ItemManager>.HasInstance()) return false;
            outfitManager=MonoBehaviourSingleton<ItemManager>.GetInstance();
            outfitOwner=RecipientFor(hero);
            outfitParty=DirectoryStamp();
            return outfitManager!=null && outfitOwner!=null && outfitOwner.Companion==Guid.Empty && outfitParty!=null;
        }

        private bool CanChangeOutfits()
        {
            return interruptedBatch==null && writable && !inBattle && TransferSafe() && MayEdit() && Eligible(hero) &&
                outfitOwner.Valid() && outfitOwner.Actor==hero && outfitParty==DirectoryStamp();
        }

        // A checkpoint can outlive the exact-item undo. Recheck the captured
        // scene, save, player, party and current native edit restrictions.
        internal bool SameOutfitSession() { return CanChangeOutfits(); }

        private ItemTemplate OutfitDefinition(BackerPolicy recipe)
        {
            var item=LiveOutfit(recipe,outfitManager);
            if (item==null || item.GetInstanceType()!=typeof(ItemInstance_Wearable) ||
                !AllowedWearer(outfitOwner,item)) return null;
            // The typed bonus slot resolves the native template without starting
            // the full catalog. A conflicting live catalog still vetoes creation.
            CatalogEntry row;
            if (invScan!=null && invScan.Manager==outfitManager && invScan.ByName.TryGetValue(recipe.Id,out row) &&
                (row.Conflict || row.Item!=item)) return null;
            return item;
        }

        private static bool OrdinaryPiece(InventoryItem entry, ItemTemplate item)
        {
            var gear=entry==null?null:entry.Instance as ItemInstance_Wearable;
            return gear!=null && gear.GetType()==item.GetInstanceType() && SameTemplate(entry,item) &&
                entry.Count==1 && !gear.IsEquipped && !gear.CannotUnequip && gear.CanDrop() && !gear.QuestItem;
        }

        // Count distinct objects in active party bags and armor. A linked
        // equipment entry is counted only once. Never infer absence on a partial read.
        private int OutfitCount(ItemTemplate item, out bool extras)
        {
            extras=!item.Artifact;
            var shared=PartyInventory.GetInstance();
            if (shared==null || shared.QuestItems==null || shared.QuestItems.HasItem(item)) return -1;
            var found=new HashSet<InventoryItem>();
            bool lead=false;
            otherBags17=otherGear17=0;
            foreach (var actor in Characters())
            {
                var who=RecipientFor(actor);
                if (who==null || !who.Valid()) return -1;
                if (actor==hero) lead=true;
                foreach (int slot in who.Bag.SlotsWithItems())
                {
                    var entry=who.Bag.Get(slot);
                    if (entry==null || entry.Instance==null || entry.Instance.ItemTemplate==null) return -1;
                    if (!SameTemplate(entry,item))
                    {
                        if (entry.Instance.ItemTemplate.name==item.name) return -1;
                        continue;
                    }
                    if (entry.Count!=1 || !found.Add(entry)) return -1;
                    if (actor!=hero) otherBags17++;
                    if (actor!=hero || slot<0 || slot>=who.Bag.HiddenItemSlotOffset || !IdentityIn(who.Bag,entry) ||
                        !OrdinaryPiece(entry,item) || Equipped(who,entry)) extras=false;
                }
                foreach (var entry in who.Gear)
                {
                    if (entry==null) continue;
                    if (entry.Instance==null || entry.Instance.ItemTemplate==null) return -1;
                    if (!SameTemplate(entry,item))
                    {
                        if (entry.Instance.ItemTemplate.name==item.name) return -1;
                        continue;
                    }
                    if (entry.Count!=1) return -1;
                    found.Add(entry);
                    if (actor!=hero) otherGear17++;
                    extras=false;
                }
            }
            if (!lead || (found.Count==0 && OccupiedElsewhere(item,outfitOwner.Bag))) return -1;
            return found.Count;
        }

        private int OutfitSpace()
        {
            var bag=outfitOwner.Bag;
            if (!HasSlot(bag) || bag.HiddenItemSlotOffset<1 || bag.HiddenItemSlotOffset>50000) return 0;
            int free=0;
            for (int i=0;i<bag.HiddenItemSlotOffset && free<BackerPolicy.Outfits.Length;i++)
                if (!bag.HasItemInSlot(i)) free++;
            return free;
        }

        internal AddState CheckOutfit(string id)
        {
            var recipe=BackerPolicy.Find(id);
            if (recipe==null) return new AddState { Block="Only the three individual bonus outfits support creation." };
            if (!OutfitSnapshot()) return new AddState { Block="Load a stable game with the Last Castoff." };
            var item=OutfitDefinition(recipe);
            if (item==null) return new AddState { Block="An exact usable bonus outfit is unavailable." };
            bool extra;
            int count=OutfitCount(item,out extra);
            if (count<0) return new AddState { Block="Active party ownership could not be verified." };
            if (interruptedBatch!=null) return new AddState { Count=count, Block="Inspect the interrupted transfer in Item catalog first." };
            if (!CanChangeOutfits()) return new AddState { Count=count, Block="Return to ordinary exploration with saving available." };
            if (OutfitSpace()==0) return new AddState { Count=count, Block="Make room in the Last Castoff's backpack." };
            return new AddState { Count=count, Extra=extra && count>0 && !recovered.ContainsKey(id) };
        }

        private sealed class OutfitPiece
        {
            internal BackerPolicy Recipe;
            internal ItemTemplate Item;
            internal int Before, Slot=-1;
            internal InventoryItem Created;
        }
        private readonly List<OutfitPiece> pieces=new List<OutfitPiece>();
        private bool expired;
        internal int PieceCount { get { return pieces.Count; } }
        internal bool HasOutfitWitness { get { return !expired && outfitOwner!=null && outfitOwner.Valid(); } }

        internal string PlanOutfits(string[] ids,bool extra)
        {
            if (ids==null || ids.Length<1 || ids.Length>BackerPolicy.Outfits.Length || extra && ids.Length!=1)
                return "Select one outfit or a batch of missing outfits.";
            var unique=new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
                if (BackerPolicy.Find(id)==null || !unique.Add(id)) return "Unsupported or duplicate selection.";
            if (!OutfitSnapshot() || !CanChangeOutfits()) return "Return to ordinary exploration before adding outfits.";
            foreach (string id in ids)
            {
                var recipe=BackerPolicy.Find(id);
                var item=OutfitDefinition(recipe);
                if (item==null) return "An outfit definition is unavailable. Refresh the selection.";
                bool copies;
                int count=OutfitCount(item,out copies);
                if (count<0) return "Ownership is uncertain. Refresh the selection.";
                if (!extra && count>0) continue;
                if (extra && (count==0 || !copies || recovered.ContainsKey(id)))
                    return "An extra copy is unavailable for this selection.";
                pieces.Add(new OutfitPiece { Recipe=recipe, Item=item, Before=count });
            }
            if (pieces.Count==0) return "The active party already has the selected outfits.";
            if (OutfitSpace()<pieces.Count) return "Make room for the entire selection in the Last Castoff's backpack.";
            CaptureBag();
            return null;
        }

        private void CaptureBag()
        {
            outfitShins=player.shins;
            outfitStamp=new BagStamp(outfitOwner);
        }

        private bool CorrectPieces(int held)
        {
            if (!CanChangeOutfits() || expired || player.shins!=outfitShins) return false;
            var bag=outfitOwner.Bag;
            for (int i=0;i<pieces.Count;i++)
            {
                var line=pieces[i];
                bool extra;
                if (!ReferenceEquals(OutfitDefinition(line.Recipe),line.Item) ||
                    OutfitCount(line.Item,out extra)!=line.Before+(i<held?1:0) ||
                    line.Before>0 && (!extra || recovered.ContainsKey(line.Recipe.Audit))) return false;
                if (i<held && (!IdentityIn(bag,line.Created) || !OrdinaryPiece(line.Created,line.Item) ||
                    Equipped(outfitOwner,line.Created) || line.Slot<0 || line.Slot>=bag.HiddenItemSlotOffset ||
                    !ReferenceEquals(bag.Get(line.Slot),line.Created))) return false;
            }
            return true;
        }

        internal bool OutfitsCurrent(bool undo)
        {
            return !expired && pieces.Count>0 && outfitStamp!=null && outfitStamp.Unchanged() &&
                CorrectPieces(undo?pieces.Count:0) && (undo || OutfitSpace()>=pieces.Count);
        }

        private void MovedOutfit(object sender,EventArgs args) { RetireOutfits(); }
        private void DetachOutfits()
        {
            foreach (var line in pieces) if (line.Created!=null) line.Created.OwnerChanged-=MovedOutfit;
        }
        internal void RetireOutfits()
        {
            expired=true;
            DetachOutfits();
        }

        private bool PreparePieces()
        {
            var unique=new HashSet<InventoryItem>();
            foreach (var line in pieces)
            {
                var instance=outfitManager.CreateItemInstance<ItemInstance>(line.Item);
                if (instance==null) return false;
                var entry=InventoryItem.GetInventoryItemForInstance(instance);
                if (!OrdinaryPiece(entry,line.Item) || !ReferenceEquals(entry.Instance,instance) ||
                    entry.Owner!=null || !unique.Add(entry)) return false;
                line.Created=entry;
            }
            return true;
        }

        // Undo a failed operation by exact object identity. Never remove an
        // ordinary copy, patch a slot in place or write a substitute object.
        private bool RevertOutfits(bool undo)
        {
            if (!CanChangeOutfits() || expired) return false;
            var bag=outfitOwner.Bag;
            for (int i=pieces.Count-1;i>=0;i--)
            {
                var line=pieces[i];
                var entry=line.Created;
                if (!CanChangeOutfits() || !OrdinaryPiece(entry,line.Item) || Equipped(outfitOwner,entry)) return false;
                if (undo)
                {
                    if (IdentityIn(bag,entry)) continue;
                    if (entry.Owner!=null || !HasSlot(bag) || !bag.Add(entry)) return false;
                }
                else if (IdentityIn(bag,entry) && !ReferenceEquals(bag.Take(entry),entry)) return false;
            }
            return outfitStamp.Unchanged() && CorrectPieces(undo?pieces.Count:0);
        }

        internal bool ApplyOutfits(bool undo,string checkpoint,out string message)
        {
            message="Inventory changed before the edit. No outfit action taken.";
            if (!OutfitsCurrent(undo)) return false;
            if (!undo && (!PreparePieces() || !OutfitsCurrent(false)))
            { message="The game could not prepare exact outfit instances. No inventory change."; return false; }
            var bag=outfitOwner.Bag;
            DetachOutfits();
            try
            {
                for (int step=0;step<pieces.Count;step++)
                {
                    int i=undo?pieces.Count-1-step:step;
                    var line=pieces[i];
                    if (undo)
                    {
                        if (!ReferenceEquals(bag.Take(line.Created),line.Created)) throw new InvalidOperationException();
                    }
                    else
                    {
                        if (!HasSlot(bag) || !bag.Add(line.Created)) throw new InvalidOperationException();
                        line.Slot=bag.SlotWithItem(line.Created);
                    }
                    if (!CorrectPieces(undo?i:i+1)) throw new InvalidOperationException();
                }
                if (!undo)
                {
                    CaptureBag();
                    foreach (var line in pieces) line.Created.OwnerChanged+=MovedOutfit;
                }
                message=(undo?"Removed ":"Added ")+N(pieces.Count)+(pieces.Count==1?" outfit. ":" outfits. ")+
                    "Checkpoint "+checkpoint+".";
                return true;
            }
            catch (Exception)
            {
                bool restored=false;
                try { DetachOutfits(); restored=RevertOutfits(undo); } catch (Exception) { }
                message=restored?"The edit failed. The original bag was verified. Checkpoint "+checkpoint+".":
                    "Inventory could not be verified. Stop without saving and load checkpoint "+checkpoint+".";
                return false;
            }
        }
    }
}
