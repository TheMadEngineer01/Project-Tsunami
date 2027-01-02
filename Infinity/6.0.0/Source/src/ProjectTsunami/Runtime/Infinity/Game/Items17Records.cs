// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;
using InXile.Inventory;
using InXile.Merchants;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal string Items17Banner="";
        private int items17Section=-1;
        private readonly HashSet<string> items17Ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private sealed class Shelf17
        {
            internal Merchant Vendor;
            internal InventoryItem Entry;
            internal int Slot;
        }
        private readonly Dictionary<string,Shelf17> items17Shops=new Dictionary<string,Shelf17>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<ItemTemplate,string> items17Drops=new Dictionary<ItemTemplate,string>();
        private string items17Time;
        private static bool Public17(ItemTemplate item,bool seen)
        {
            return item!=null && Items17Policy.Disclose(item.hideItemDataInTooltips,
                item.displayName!=null && item.displayName.StringID>=0,item.questItem,seen);
        }

        private void Items17Begin(int page)
        {
            if (IsDirectory) return;
            items17Section=page;
            Items17Banner="";
            items17Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz",System.Globalization.CultureInfo.InvariantCulture);
            items17Ids.Clear();
            items17Shops.Clear();
        }

        internal bool Items17Linked(int page,string id)
        {
            return !string.IsNullOrEmpty(id) && page==items17Section && items17Ids.Contains(id);
        }
        internal bool Items17Quantity(int page,string id)
        {
            return (page==3 || page==25 || page==11) && Items17Linked(page,id);
        }
        internal bool Items17HasShelf(string id)
        {
            Shelf17 stamp;
            return items17Shops.TryGetValue(id,out stamp) && stamp!=null;
        }

        internal string Items17Vendor(string id)
        {
            Shelf17 stamp;
            try
            {
                if (items17Shops.TryGetValue(id,out stamp) && stamp!=null && stamp.Vendor!=null
                    && VisibleVendorOwner(stamp.Vendor)!=null && stamp.Vendor.Inventory!=null
                    && stamp.Entry.Instance!=null && Public17(stamp.Entry.Instance.ItemTemplate,false)
                    && stamp.Entry.Instance.ItemTemplate.name==id
                    && ReferenceEquals(stamp.Vendor.Inventory.Get(stamp.Slot),stamp.Entry))
                    return "@"+N(stamp.Vendor.GetInstanceID())+"/"+N(stamp.Slot);
            }
            catch (Exception) { /* A disappearing merchant invalidates this link. */ }
            return null;
        }

        private void Items17Shelf(Merchant vendor)
        {
            var store=vendor.Inventory;
            if (store==null) return;
            foreach (int slot in store.SlotsWithItems())
            {
                var held=store.Get(slot);
                if (held==null || held.Instance==null || held.Count<1) continue;
                var t=held.Instance.ItemTemplate;
                if (!Public17(t,false) || string.IsNullOrEmpty(t.name)) continue;
                items17Shops[t.name]=items17Shops.ContainsKey(t.name)?null:new Shelf17 { Vendor=vendor,Slot=slot,Entry=held };
            }
        }

        private void Items17Drops(ISlottedInventory container)
        {
            foreach (int slot in container.SlotsWithItems())
            {
                var held=container.Get(slot);
                if (held==null || held.Instance==null || held.Count<=0 || !Public17(held.Instance.ItemTemplate,false)) continue;
                items17Drops[held.Instance.ItemTemplate]=items17Time;
            }
        }

        private static int Free17(PCInventory bag)
        {
            return Math.Max(0,Math.Min(bag.MaxSize-bag.NumInventoryItems(),bag.HiddenItemSlotOffset));
        }

        private void Items17Bags(int filter,bool sources)
        {
            var who=RecipientFor(hero);
            Items17Banner="Inspected "+items17Time+" · "+Clean(GUIUtils.GetSceneDisplayName(scene.name));
            if (sources) Items17Banner+=" · Observations only. Origins may be unknown.";
            else if (who!=null)
            {
                Items17Banner+=" · "+who.Title+" · Bag · "+Free17(who.Bag)+" free slots";
                if (filter==1)
                {
                    int held=0;
                    foreach (InventoryItem e in who.Bag)
                        if (e!=null && e.Instance is ItemInstance_Usable && ((ItemInstance_Usable)e.Instance).IsCypher)
                            held=checked(held+e.Count);
                    Items17Banner+=" · "+Items17Policy.Capacity(held,who.Actor.CypherLimit);
                }
            }
            Items17Banner+=" · Hidden records withheld. Refresh after use, equipment changes or travel.";
        }

        private string Items17Reason(PCInventory bag,ItemTemplate item,bool unique,Stock prior)
        {
            if (!unique) return "Ambiguous template";
            if (item.questItem) return "Protected story item";
            if (prior.Conflict) return "Multiple stacks, equipped or protected copy";
            if (OccupiedElsewhere(item,bag)) return "Held elsewhere, equipped or ownership uncertain";
            if (!MutableTemplate(item)) return "Protected definition. Inspect in Item catalog.";
            if (prior.Quantity==0 && !HasSlot(bag)) return "No free bag slot";
            if (prior.Quantity==0 && !CanAcquire(bag,item)) return "Cypher capacity or auto-equip restriction";
            return T("itemLock");
        }

        internal string Items17Progress
        {
            get
            {
                if (invScan==null) return "Local definitions · Clear the search and choose Scan to index.";
                var index=invScan;
                return (index.Complete?(index.Faults==0?"Scan complete":"Scan ended with errors"):
                    index.Paused?"Paused":"Indexing")+" · Local definitions"+(index.Descriptions?" and descriptions":"")+
                    " · "+IndexStatus()+" · Rank "+Items17Policy.Rank(catalogRank)+" · "+Items17Policy.Distribution(catalogMode);
            }
        }

        private static List<TransferLine> items17InterruptedLines;
        internal bool Items17Interrupted { get { return interruptedBatch!=null; } }

        private void Items17Reconcile()
        {
            string receipt=interruptedBatch;
            if (receipt==null) return;
            var lines=items17InterruptedLines;
            var note=new System.Text.StringBuilder(receipt);
            note.Append("\nInspect these quantities. Reload a checkpoint in the game to undo changes. Acknowledging only unlocks review.");
            if (lines!=null)
            {
                foreach (var line in lines)
                {
                    note.Append("\n").Append(line.Person.Title).Append(" · ").Append(line.Definition.ID);
                    if (!line.Person.Valid() || line.Definition.Item==null) { note.Append(" · stale"); continue; }
                    Stock stock=ReadLine(line.Person,line.Definition);
                    note.Append(" · Before ").Append(line.Had).Append(" · Requested ").Append(line.Had+line.Delta)
                        .Append(" · Found ").Append(stock.Quantity);
                    if (stock.Conflict) note.Append(" · protected or ambiguous");
                    else if (stock.Item!=null)
                    {
                        Recipient owner;
                        note.Append(ReferenceEquals(stock.Item,line.Prior)?" · original":
                            createdItems.TryGetValue(stock.Item,out owner) && owner.Actor==line.Person.Actor?" · tracked":" · untracked");
                    }
                }
            }
            Add(new NativeRow("Interrupted transfer · Inspect copies",note.ToString()),true);
            Edit("Acknowledge interrupted transfer",note.ToString(),0,1,1,1,"recovery",
                delegate {return interruptedBatch==receipt && items17InterruptedLines==lines;},
                delegate(int action){interruptedBatch=null;items17InterruptedLines=null;catalogGeneration++;return T("completed");});
        }

        private static string Items17Guard(TransferLine line,Func<string> write)
        {
            if (interruptedBatch!=null) return null;
            string result=null;
            try { result=write();return result; }
            finally
            {
                if (result==null)
                {
                    interruptedBatch="Unverified change · "+line.Person.Title;
                    items17InterruptedLines=new List<TransferLine>{line};
                }
            }
        }
    }
}
