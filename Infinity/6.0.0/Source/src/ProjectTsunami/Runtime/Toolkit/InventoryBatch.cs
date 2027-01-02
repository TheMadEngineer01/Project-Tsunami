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
namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private sealed class TransferLine
        {
            internal Recipient Person;
            internal CatalogEntry Definition;
            internal InventoryItem Prior;
            internal int Had, Delta, Slot, Rank;
            internal bool Special;
        }
        private sealed class BagStamp
        {
            private Recipient target;
            private Dictionary<int,InventoryItem> ids = new Dictionary<int,InventoryItem>();
            private Dictionary<int,int> counts = new Dictionary<int,int>();
            private int limit;
            internal BagStamp(Recipient who)
            {
                target=who;
                limit=who.Actor.CypherLimit;
                foreach (int slot in who.Bag.SlotsWithItems())
                {
                    var item=who.Bag.Get(slot);
                    ids.Add(slot,item);
                    counts.Add(slot,item.Count);
                }
            }
            internal bool Unchanged()
            {
                if (!target.Valid() || limit!=target.Actor.CypherLimit || target.Bag.NumInventoryItems()!=ids.Count) return false;
                foreach (var pair in ids)
                    if (target.Bag.Get(pair.Key)!=pair.Value || pair.Value.Count!=counts[pair.Key]) return false;
                return true;
            }
        }

        private static bool AllowedCopy(Recipient who, CatalogEntry row, bool special, Stock prior)
        {
            if (prior.Conflict || !UsableEntry(row,special) || prior.Quantity < 0 || !who.Valid()) return false;
            if (!AllowedWearer(who,row.Item) || row.Category==InvBonded && who.Companion!=Guid.Empty) return false;
            if (prior.Item != null && (!IdentityIn(who.Bag,prior.Item) || Equipped(who,prior.Item))) return false;
            if ((row.Category==0 || row.Category==1) && !DirectBag(who)) return false;
            return true;
        }

        private static TransferLine DescribeLine(Recipient who, CatalogEntry entry, InventoryItem existing, int delta)
        {
            int slot=existing==null ? -1 : who.Bag.SlotWithItem(existing);
            return new TransferLine { Person=who,Definition=entry,Prior=existing,Slot=slot,Had=existing==null?0:existing.Count,
                Rank=entry.Item.Rank,Special=SpecialDefinition(entry.Item),Delta=delta };
        }

        private Stock ReadLine(Recipient target, CatalogEntry entry)
        {
            if (!SpecialDefinition(entry.Item)) return InspectStock(target.Bag,entry.Item);
            Stock stock = new Stock();
            foreach (int slot in target.Bag.SlotsWithItems())
            {
                var item=target.Bag.Get(slot);
                if (!SameTemplate(item,entry.Item)) continue;
                var gear=item.Instance as ItemInstance_Equipable;
                if (gear==null || gear.IsEquipped || gear.CannotUnequip || gear.Rank!=entry.Item.Rank
                    || gear.GetType()!=entry.Item.GetInstanceType()
                    || entry.Category==InvBonded && gear.GetType()!=typeof(ItemInstance_BondedArtifact)
                    || stock.Item!=null || item.Count!=1 || slot<0 || slot>=target.Bag.HiddenItemSlotOffset
                    || !item.Instance.CanDrop() || item.Instance.QuestItem || Equipped(target,item)) stock.Conflict=true;
                stock.Item=item;
                stock.Quantity=checked(stock.Quantity+item.Count);
            }
            return stock;
        }

        private bool CurrentLine(TransferLine line)
        {
            var row=line.Definition;
            var target=line.Person;
            if (invScan==null || !invScan.Complete || !MayEdit() || !target.Valid() || !Eligible(target.Actor)
                || !UsableEntry(row,line.Special) || row.Item.Rank!=line.Rank || row.Item.name!=row.ID
                || invScan.Manager==null || row.Raw==null || invScan.Bank[row.Offset]!=row.Raw
                || invScan.Manager.GetSharedItemTemplate(row.Raw)!=row.Item) return false;
            var stock=ReadLine(target,row);
            if (!AllowedCopy(target,row,line.Special,stock) || stock.Quantity!=line.Had || stock.Item!=line.Prior
                || stock.Item!=null && target.Bag.SlotWithItem(stock.Item)!=line.Slot || line.Delta==0) return false;
            if (line.Special)
            {
                Recipient recorded;
                if (OccupiedElsewhere(row.Item,target.Bag) || catalogMode!=0 || !advancedView
                    || row.Category==InvBonded && (target.Companion!=Guid.Empty || line.Delta!=1 && line.Delta!=-1)) return false;
                if (line.Delta<0 && (!createdItems.TryGetValue(line.Prior,out recorded)
                    || !recorded.Valid() || recorded.Bag!=target.Bag)) return false;
            }
            if (line.Delta<0) return -line.Delta<=stock.Quantity;
            if (row.Category==7 && CypherSpace(target)<line.Delta) return false;
            int capacity = stock.Item==null ? InventoryPolicy.MaxUnits : MaxStack(stock.Item);
            return InventoryPolicy.Available(stock.Quantity,capacity,HasSlot(target.Bag),
                !row.Item.CanStack(),line.Delta)==line.Delta;
        }

        private bool ApplyLine(TransferLine line)
        {
            var who=line.Person;
            var bag=who.Bag;
            var item=line.Definition.Item;
            int shins=player.shins;
            if (line.Delta>0)
            {
                if (!bag.Add(item,line.Delta)) return false;
            }
            else if (line.Had==-line.Delta)
            {
                if (bag.Take(line.Prior)!=line.Prior) return false;
            }
            else
            {
                var split=line.Prior.Split(-line.Delta);
                if (!SameTemplate(split,item) || split.Count!=-line.Delta) return false;
            }
            Stock now=ReadLine(who,line.Definition);
            if (now.Conflict || now.Quantity!=line.Had+line.Delta || player.shins!=shins
                || !who.Valid() || now.Item!=null && (!IdentityIn(bag,now.Item)
                    || Equipped(who,now.Item) || line.Prior!=null && line.Prior!=now.Item)) return false;
            if (line.Special)
            {
                if (line.Delta>0)
                {
                    if (now.Item==null || now.Item.Count!=1 || line.Prior!=null
                        || OccupiedElsewhere(item,bag)) return false;
                    createdItems.Add(now.Item,who);
                    now.Item.OwnerChanged+=RetireReceipt;
                }
                else RetireReceipt(line.Prior,EventArgs.Empty);
            }
            return true;
        }

        private void PersonalRow(Recipient owner,CatalogEntry entry,string label,string detail)
        {
            Stock stock=ReadLine(owner,entry);
            int amount=stock.Quantity;
            int cap=entry.Item.CanStack()?InventoryPolicy.MaxUnits:1;
            if (stock.Item!=null && entry.Item.CanStack()) cap=Math.Min(cap,MaxStack(stock.Item));
            if (amount==0 && (!HasSlot(owner.Bag) || entry.Category==7 && CypherSpace(owner)==0)) cap=0;
            label=owner.Title+" · "+label;
            if (!AllowedCopy(owner,entry,false,stock) || cap==0 || amount>cap)
            { See(label,N(amount)+" · "+detail+" · "+T("itemLock"),entry.ID); return; }
            int generation=catalogGeneration;
            var stamp=new BagStamp(owner);
            var line=DescribeLine(owner,entry,stock.Item,amount==cap?-1:1);
            Edit(label,detail,amount,0,cap,amount+line.Delta,"invPersonalHelp",
                delegate { return generation==catalogGeneration && stamp.Unchanged() && CurrentLine(line); },
                delegate(int value) {
                    line.Delta=value-amount;
                    return CurrentLine(line) ? Items17Guard(line,delegate {return ApplyLine(line)?N(value):null;}) : null;
                },entry.ID);
        }

        private void SpecialRow(Recipient target,CatalogEntry entry,string label,string detail)
        {
            Stock before=ReadLine(target,entry);
            var line=DescribeLine(target,entry,before.Item,before.Item==null?1:-1);
            if (!writable || !CurrentLine(line))
            { See(label,detail+" · "+T("itemLock"),entry.ID); return; }
            var stamp=new BagStamp(target);
            int generation=catalogGeneration;
            Edit(target.Title+" · "+label,detail+(before.Item==null?" · New tracked copy":" · Remove tracked copy only"),before.Quantity,0,1,before.Item==null?1:0,
                entry.Category==InvBonded?"invBondedHelp":"invAdvancedHelp",delegate { return advancedView && generation==catalogGeneration && stamp.Unchanged() && CurrentLine(line); },
                delegate(int value) { return value==line.Had+line.Delta && CurrentLine(line) ? Items17Guard(line,delegate {return ApplyLine(line)?N(value):null;}) : null; },entry.ID);
        }

        private void CategoryBatch(List<Recipient> targets,int category,bool remove,string label)
        {
            if (category==InvBonded && (!specialBatch || !advancedView || remove || catalogMode!=0
                || targets.Count!=1 || targets[0].Companion!=Guid.Empty)) return;
            int generation=catalogGeneration;
            var witnesses = Recipients();
            long requested=0, planned=0;
            int ordinal=0;
            var blocked17=new int[targets.Count];
            var stacks17=new int[targets.Count];
            int[] due=new int[targets.Count],free=new int[targets.Count],room=new int[targets.Count];
            var stamps=new List<BagStamp>();
            for (int i=0;i<targets.Count;++i)
            {
                var r=targets[i];
                stamps.Add(new BagStamp(r));
                free[i]=Math.Max(0,Math.Min(r.Bag.MaxSize-r.Bag.NumInventoryItems(),r.Bag.HiddenItemSlotOffset));
                room[i]=CypherSpace(r);
            }
            var changes=new List<TransferLine>();
            var detail=new System.Text.StringBuilder();
            foreach (CatalogEntry entry in invScan.Records)
            {
                if (entry.Category!=category || entry.Item==null || SpecialDefinition(entry.Item)!=specialBatch
                    || catalogRank!=0 && EquipmentGroup(category) && entry.Item.Rank!=catalogRank-1) continue;
                bool each = catalogMode==2 || remove;
                int copies=each ? targets.Count : 1;
                for (int j=0;j<copies;++j)
                {
                    int index=InventoryPolicy.Scope(each?targets.Count+1:targets.Count,targets.Count,each?j:ordinal);
                    if (!each && PlayerApparel(entry.Item)) {
                        for (int k=0;k<targets.Count;k++)
                            if (AllowedWearer(targets[k],entry.Item)) { index=k;break; }
                    }
                    Recipient who=targets[index];
                    var prior=ReadLine(who,entry);
                    int units=remove ? prior.Quantity : entry.Item.CanStack()?catalogUnits:1;
                    if (units<=0) continue;
                    requested=checked(requested+units);
                    if (changes.Count>=InventoryPolicy.MaxLines || !AllowedCopy(who,entry,specialBatch,prior)
                        || specialBatch && OccupiedElsewhere(entry.Item,who.Bag)) { blocked17[index]++; continue; }
                    int delta=-units;
                    if (!remove)
                    {
                        if (category==7 && room[index]<=0) continue;
                        bool single=!entry.Item.CanStack();
                        int capacity=prior.Item==null?InventoryPolicy.MaxUnits:MaxStack(prior.Item);
                        delta=InventoryPolicy.Available(prior.Quantity,capacity,free[index]>0,single,units);
                        if (delta<=0) continue;
                        if (category==7) room[index]--;
                        if (prior.Item==null) free[index]--;
                    }
                    var change=DescribeLine(who,entry,prior.Item,delta);
                    changes.Add(change);
                    stacks17[index]++;
                    planned=checked(planned+Math.Abs(delta));
                    due[index]+=Math.Abs(delta);
                    detail.Append("\n").Append(who.Title).Append(" · ").Append(entry.ID).Append(" × ").Append(N(Math.Abs(delta)));
                    if (remove) detail.Append(" · #").Append(N(change.Slot));
                }
                ordinal++;
            }
            var summary=new System.Text.StringBuilder();
            for (int i=0;i<targets.Count;++i)
                summary.Append(targets[i].Title).Append(" × ").Append(N(due[i]))
                    .Append(" · Stacks touched ").Append(stacks17[i])
                    .Append(" · Free slots ").Append(Free17(targets[i].Bag)).Append(" → ").Append(free[i]+(remove?stacks17[i]:0))
                    .Append(" · Cypher space after ").Append(room[i]+(remove && category==7?due[i]:0))
                    .Append(" · Protected or excluded ").Append(blocked17[i]).Append("\n");
            summary.Append(T("invSkipped")).Append(" ").Append(requested-planned);
            if (category==InvBonded)
            {
                if (changes.Count==0) return;
                summary.Append(" · ").Append(T("invBondedHelp"));
            }
            summary.Insert(0,Items17Policy.Distribution(catalogMode)+" · Equipped and protected gear excluded.\n");
            var caption=T(remove?"invRemove":"invAdd")+" · "+label+" × "+planned+"/"+requested;
            if (changes.Count==0 || remove && catalogMode==1) { See(caption,summary.ToString()+" · "+T("itemLock"));return; }
            // Show exact item IDs and owners in the review. The calculation never uses a translated name as an identity.
            if (!writable) { See(caption,summary.ToString()); return; }
            Add(new NativeRow(caption,summary.ToString(),0,1,1,1,T("invBatchHelp"),summary.ToString()+"\n"+T("invBatchHelp")+detail.ToString(),T("recovery"),delegate {
                if (!MayEdit() || generation!=catalogGeneration || !SameMembers(witnesses,Recipients())) return false;
                foreach (var stamp in stamps) if (!stamp.Unchanged()) return false;
                return changes.TrueForAll(CurrentLine);
            },delegate(int value) {
                int applied=0;
                long verified=0;
                try
                {
                    applied=InventoryPolicy.Execute(changes,CurrentLine,delegate(TransferLine line) {
                        if (!ApplyLine(line)) return false;
                        verified+=Math.Abs(line.Delta);
                        return true;
                    });
                    if (applied!=changes.Count) return null;
                }
                finally
                {
                    if (applied!=changes.Count)
                        {
                        items17InterruptedLines=changes;
                        interruptedBatch=caption+" · "+T("completed")+" "+verified+"/"+planned+" · "+T("fault");
                    }
                }
                return N(applied)+" · "+summary.ToString();
            }),query==(remove?"invRemove":"invAdd"));
        }
    }
}
