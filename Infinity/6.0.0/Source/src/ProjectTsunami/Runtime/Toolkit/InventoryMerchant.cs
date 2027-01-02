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
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private sealed class Sale
        {
            internal Merchant Shop;
            internal PCInventory Bag;
            internal ISlottedInventory Store;
            internal InventoryItem Source, Previous, Acquired;
            internal ItemTemplate Kind;
            internal int Price, Seller, Buyer, Count, Quantity, Existing, Before, Revision;
            internal bool Removed,Attempted,Protected;
        }

        private static readonly List<Sale> sales = new List<Sale>();
        private static int saleFailures, inspectedSales;
        private static bool clearingSale;
        private static void ClearSales()
        {
            sales.Clear();
            inspectedSales=saleFailures=0;
        }

        // Only one concrete native transfer overload. The three-argument overload forwards to this one.
        private static void BeforeTsunamiSale(PlayerToMerchantMoneyBasedTrade __instance,
            TradeParty __0,TradeParty __1,InventoryItem __2,int __3,out Sale __state)
        {
            __state = null;
            try
            {
                if (clearingSale || !TransferSafe() || __0!=__instance.PlayerTradeParty || __1!=__instance.MerchantTradeParty
                    || __2==null || __2.Instance==null || __3<1 || __3>__2.Count || __0.Money==null || __1.Money==null
                    || __0.Money!=PartyInventory.GetInstance().Money || __0.Money==__1.Money
                    || __1.PurchaseToInventory==null || !__2.Instance.CanSell()) return;
                PCInventory bag=__0.SellFromInventory as PCInventory;
                Merchant shop=__instance.MerchantTradeParty.Merchant;
                if (bag==null || shop==null || shop.GetType()!=typeof(Merchant) || !shop.isActiveAndEnabled
                    || !IdentityIn(bag,__2) || shop.Inventory!=__1.PurchaseToInventory || shop.Money!=__1.Money
                    || shop.gameObject.scene != transferScene || shop.Inventory.NumInventoryItems()>32768) return;
                Recipient target=RecipientFor(bag.GetComponent<PC>());
                if (target==null || target.Bag!=bag || Equipped(target,__2)) return;
                ItemTemplate kind=__2.Instance.ItemTemplate;
                if (kind==null || kind.questItem || kind.Oddity || kind is ItemTemplate_Currency) return;
                int price=__instance.SellPrice(__2,__3);
                if (price<=0 || (long)__0.Money.Amount+price>int.MaxValue || __1.Money.Amount<price) return;
                ISlottedInventory stock=shop.Inventory;
                InventoryItem prior=stock.Get(kind);
                // One unambiguous merge target, or an isolated new entry. Existing identical equipment is preserved.
                int existing=Units(stock,kind);
                if (kind.CanStack() && prior!=null && (existing!=prior.Count || !IdentityIn(stock,prior)
                    || (long)prior.Count+__3>MaxStack(prior))) return;
                __state=new Sale { Shop=shop,Bag=bag,Store=stock,Source=__2,Kind=kind,Previous=prior,Price=price,
                    Seller=__0.Money.Amount,Buyer=__1.Money.Amount,Quantity=__2.Count,Count=__3,Existing=existing,
                    Before=Units(bag,kind),Revision=transferRevision };
            }
            catch (Exception) { saleFailures++; __state=null; }
        }

        private static void AfterTsunamiSale(bool __result,Sale __state)
        {
            Sale s=__state;
            if (s==null || clearingSale) return;
            items17Payment=__result?" · Last payment unverified. Cleanup skipped.":" · Last trade failed. Cleanup skipped.";
            if (!__result) return;
            try
            {
                if (!TransferSafe() || s.Revision!=transferRevision || s.Shop==null || s.Bag==null
                    || s.Shop.Inventory!=s.Store || s.Kind==null || Units(s.Bag,s.Kind)!=s.Before-s.Count) return;
                bool stack=s.Kind.CanStack();
                bool merged=stack && s.Previous!=null;
                InventoryItem now=stack?s.Store.Get(s.Kind):s.Store.Get(s.Source);
                if (!IdentityIn(s.Store,now) || !SameTemplate(now,s.Kind) || now.Count!=(merged?s.Existing:0)+s.Count
                    || (merged && !ReferenceEquals(now,s.Previous)) || s.Bag.Has(now)
                    || s.Quantity>s.Count && (!IdentityIn(s.Bag,s.Source) || s.Source.Count!=s.Quantity-s.Count)) return;
                if (!InventoryPolicy.SafeSale(__result,s.Quantity,s.Count,s.Existing,Units(s.Store,s.Kind),
                    merged ? s.Source.Count==0 && !s.Bag.Has(s.Source) : now==s.Source,
                    s.Buyer,s.Seller,s.Shop.Money.Amount,transferPlayer.shins,s.Price)) return;
                s.Acquired=now;
                items17Payment=" · Last payment verified.";
                s.Protected=SpecialDefinition(s.Kind) && TransferOn("invKeep");
                if (sales.Count>=512) sales.RemoveAt(0);
                sales.Add(s);
                inspectedSales++;
                if (!TransferOn("invClean") || !InventoryPolicy.Cleanup(true,TransferOn("invKeep"),
                    AllowedCatalogItem(s.Kind,false),AllowedCatalogItem(s.Kind,true))) return;
                if (!now.Instance.CanSell() || now.Instance.QuestItem || now.Instance.IsOddity || now.Instance is ItemInstance_Dialog) return;
                // Only a newly sold entry or its verified delta on a single existing stack is eligible.
                s.Attempted=true;
                clearingSale=true;
                int shins=transferPlayer.shins, reserve=s.Shop.Money.Amount;
                InventoryItem removed=merged?now.Split(s.Count):s.Store.Take(now);
                bool restored=merged ? IdentityIn(s.Store,s.Previous) && s.Previous.Count==s.Existing : s.Store.Get(now)==null;
                s.Removed=removed!=null && removed.Count==s.Count && SameTemplate(removed,s.Kind)
                    && restored && Units(s.Store,s.Kind)==s.Existing && s.Shop.Money.Amount==reserve && transferPlayer.shins==shins;
                if (!s.Removed) saleFailures++;
            }
            catch (Exception) { saleFailures++; }
            finally { clearingSale=false; }
        }

        private void ShopDesk()
        {
            if (!IsDirectory)
            {
                TransferOption("invClean");
                TransferOption("invKeep");
                See(T("invHistory"),T("session")+" · "+N(inspectedSales)+" · "+T("failed")+" "+N(saleFailures));
                See(T("invHistory"),T("invHistoryHelp"));
                if (query.Length==0) See(T("invShelf"),T("invShelfHelp"));
            }
            ShopQuery filter=Items17Shop();
            if (filter==null) { SeeShelfHelp();return; }
            var shops=UnityEngine.Object.FindObjectsOfType<Merchant>();
            var visible=new SortedDictionary<int,Merchant>();
            foreach (var shop in shops)
                if (VisibleVendorOwner(shop)!=null && shop.Inventory!=null && shop.Money!=null)
                    visible[shop.GetInstanceID()]=shop;
            Items17Vendors(visible);
            if (filter.History && !DrawSales(filter,visible)) return;
            if (!filter.Stock) return;
            var names=new Dictionary<ItemTemplate,string>();
            foreach (var pair in visible)
            {
                if (filter.Direct && pair.Key!=filter.Merchant) continue;
                Merchant vendor=pair.Value;
                if (!Items17Include(vendor)) continue;
                string name=Clean(vendor.MerchantName);
                string key="@"+N(pair.Key);
                ISlottedInventory store=vendor.Inventory;
                int count=store.NumInventoryItems();
                if (!filter.Direct || filter.Slot<0)
                {
                    string title=name+" · "+key;
                    string text=T("lines")+" "+N(count)+" · "+N(vendor.Money.Amount)+" "+T("shins");
                    if (filter.Matches(title,text) && filter.Accept())
                        if (!ShelfResult(filter,title,text,key,key)) return;
                }
                if (filter.Direct)
                {
                    if (filter.Slot>=0) ShelfItem(filter,store,filter.Slot,name,key,names);
                    return;
                }
                // Native SlotsWithItems creates a copy of sorted integer keys.
                // Check count before allocating. No restock, price lookup or trade.
                if (count<0 || count>filter.Budget) { incomplete=true;continue; }
                filter.Budget-=count;
                foreach (int slot in store.SlotsWithItems())
                    if (!ShelfItem(filter,store,slot,name,key,names)) return;
            }
        }

        private sealed class ShopQuery
        {
            internal const int PageSize=48;
            internal int Skip,Page=1,Used,Merchant,Slot=-1,Budget=32768;
            internal bool Stock=true,History=true,Direct,Filtered,Receipt;
            internal string Term;
            internal static ShopQuery Parse(string input)
            {
                var f=new ShopQuery();
                string q=(input??"").Trim();
                if (q.StartsWith("#",StringComparison.Ordinal))
                {
                    int end=q.IndexOf(' ');
                    string number=end<0?q.Substring(1):q.Substring(1,end-1);
                    if (!int.TryParse(number,out f.Page) || f.Page<1 || f.Page>1024) return null;
                    f.Skip=(f.Page-1)*PageSize;
                    f.Filtered=true;
                    q=end<0?"":q.Substring(end+1).Trim();
                }
                if (q.StartsWith("@",StringComparison.Ordinal))
                {
                    string[] parts=q.Substring(1).Split('/');
                    if (f.Filtered || parts.Length>2 || !int.TryParse(parts[0],out f.Merchant) || f.Merchant==0
                        || parts.Length==2 && (!int.TryParse(parts[1],out f.Slot) || f.Slot<0)) return null;
                    f.Direct=f.Filtered=true;
                    f.History=false;
                    q="";
                }
                if (q.StartsWith("stock:",StringComparison.OrdinalIgnoreCase) || q.StartsWith("sold:",StringComparison.OrdinalIgnoreCase))
                {
                    f.Stock=q.StartsWith("stock:",StringComparison.OrdinalIgnoreCase);
                    f.History=!f.Stock;
                    f.Filtered=true;
                    q=q.Substring(q.IndexOf(':')+1).Trim();
                }
                if (!f.Stock && q.StartsWith("@",StringComparison.Ordinal))
                {
                    string[] fields=q.Substring(1).Split('/');
                    if (f.Page!=1 || fields.Length!=2 || !int.TryParse(fields[0],out f.Merchant)
                        || !int.TryParse(fields[1],out f.Slot) || f.Merchant==0 || f.Slot<=0) return null;
                    f.Receipt=true;
                    q="";
                }
                f.Term=q;
                return f;
            }
            internal bool Matches(string label,string detail)
            {
                return Term.Length==0 || label.IndexOf(Term,StringComparison.OrdinalIgnoreCase)>=0
                    || detail.IndexOf(Term,StringComparison.OrdinalIgnoreCase)>=0;
            }
            internal bool Accept()
            {
                if (Skip==0) return true;
                Skip--;return false;
            }
        }

        private void SeeShelfHelp()
        {
            if (!IsDirectory) Add(new NativeRow(T("invShelf"),T("invShelfHelp")),false);
        }

        private bool ShelfResult(ShopQuery filter,string label,string detail,string id,string route)
        {
            if (filter.Used>=ShopQuery.PageSize || results.Count>=Limit)
            {
                overflow=true;
                SeeShelfHelp();
                return false;
            }
            filter.Used++;
            if (filter.Filtered) Add(new NativeRow(label,detail),filter.Direct || filter.Receipt,id,route);
            else See(label,detail,id,route);
            return true;
        }

        private bool ShelfItem(ShopQuery filter,ISlottedInventory store,int slot,string vendor,string key,
            Dictionary<ItemTemplate,string> names)
        {
            InventoryItem row=store.Get(slot);
            if (slot<0 || row==null || row.Instance==null || row.Instance.ItemTemplate==null || row.Count<1)
            { incomplete=true;return true; }
            if (!Public17(row.Instance.ItemTemplate,false)) return true;
            if (filter.Term.Length==0 && !filter.Accept()) return true;
            ItemTemplate t=row.Instance.ItemTemplate;
            string title;
            if (!names.TryGetValue(t,out title))
            {
                title=Clean(t.DisplayName)+" · "+Clean(t.name);
                names.Add(t,title);
            }
            if (filter.Term.Length>0 && (!filter.Matches(title,vendor) || !filter.Accept())) return true;
            string route=key+"/"+N(slot);
            return ShelfResult(filter,title,vendor+" × "+N(row.Count)+" · "+T("invStock")+" · "+route,t.name,route);
        }

        private bool DrawSales(ShopQuery filter,SortedDictionary<int,Merchant> visible)
        {
            for (int i=sales.Count-1;i>=0;--i)
            {
                Sale s=sales[i];
                if (s.Shop==null || s.Kind==null || !visible.ContainsKey(s.Shop.GetInstanceID())) continue;
                if (!Items17Include(s.Shop) || !Public17(s.Kind,false)) continue;
                int serial=inspectedSales-sales.Count+i+1;
                if (filter.Receipt && (filter.Merchant!=s.Shop.GetInstanceID() || filter.Slot!=serial)) continue;
                string route="sold:@"+N(s.Shop.GetInstanceID())+"/"+N(serial);
                string title=T("invHistory")+" · "+Clean(s.Kind.DisplayName)+" · "+Clean(s.Kind.name)+" × "+N(s.Count);
                string name=Clean(s.Shop.MerchantName);
                if (!filter.Matches(title,name) || !filter.Accept()) continue;
                bool exact=s.Shop.Inventory==s.Store && IdentityIn(s.Store,s.Acquired) && SameTemplate(s.Acquired,s.Kind);
                string status=s.Removed?"invClean":exact?"invStock":"invStale";
                if (!ShelfResult(filter,title,name+" · Payment verified · "+N(s.Price)+" "+T("shins")+" · "+
                    (s.Removed?"Removal verified":s.Attempted?"Removal unverified":s.Protected?"Protected special item":"Cleanup skipped")+" · "+T(status)+" · "+route,s.Kind.name,route))
                    return false;
            }
            return true;
        }
    }
}
