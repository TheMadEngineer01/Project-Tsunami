// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using InXile.Inventory;
using InXile.Merchants;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal int Items17Mode, Items17Page=1;
        private static string items17Quote="";
        private static string items17Payment="";
        private readonly List<Merchant> items17Merchants=new List<Merchant>();
        private Merchant items17Merchant;
        internal string Items17ShopLabel="All merchants";
        internal string Items17ShopStatus
        {
            get
            {
                return (Items17Mode==1?"Stock":Items17Mode==2?"Recent sales":"Stock and recent sales")+
                    (TransferOn("invClean")?" · Cleanup on. Eligible sales lose buyback.":" · Cleanup off.")+
                    (TransferOn("invKeep")?" Special items protected.":" Review special-item protection.")+
                    (items17Quote.Length==0?" · No adjusted quote recorded.":" · Last adjusted quote · "+items17Quote)+items17Payment;
            }
        }
        internal void Items17ResetShop()
        {
            Items17Mode=0;Items17Page=1;items17Merchant=null;Items17ShopLabel="All merchants";
        }
        internal void Items17Cycle()
        {
            int i=items17Merchants.IndexOf(items17Merchant)+1;
            items17Merchant=i<items17Merchants.Count?items17Merchants[i]:null;
            Items17Page=1;
        }
        private ShopQuery Items17Shop()
        {
            if (IsDirectory || Items17Policy.CustomShop(query)) return ShopQuery.Parse(query);
            string mode=Items17Mode==2?"sold:":Items17Mode==1?"stock:":"";
            string number=Items17Page==1?"":"#"+Items17Page+" ";
            return ShopQuery.Parse(number+mode+query);
        }
        private void Items17Vendors(SortedDictionary<int,Merchant> visible)
        {
            if (IsDirectory) return;
            items17Merchants.Clear();
            items17Merchants.AddRange(visible.Values);
            if (!items17Merchants.Contains(items17Merchant)) items17Merchant=null;
            Items17ShopLabel=items17Merchant==null?"All merchants":Clean(items17Merchant.MerchantName);
            Items17Banner="Inspected "+items17Time+" · Refresh after trades.";
        }
        private bool Items17Include(Merchant merchant)
        {
            return IsDirectory || Items17Policy.CustomShop(query) || items17Merchant==null || merchant==items17Merchant;
        }

        private static readonly List<string> items17LootLog=new List<string>();
        private static readonly Items17Seen items17Seen=new Items17Seen();
        private static void Items17Report(DropClaim claim,string line)
        {
            if (items17LootLog.Count>=40) items17LootLog.RemoveAt(0);
            items17LootLog.Add(claim.Label17+" · Slot "+claim.Slot+" × "+claim.Count+" · "+claim.Target.Title+" · "+line);
        }
        private void Items17Preview(DropClaim claim)
        {
            int can=MoveClaim(claim,true);
            bool revealed=Public17(claim.Template,false);
            string title=revealed?Clean(claim.Instance.DisplayName):"Protected item";
            string why=!AllowedDrop(claim)?"Blocked by filters, protection or range":
                can==0?"Blocked by capacity, ownership or source status":"Space checked individually. Earlier transfers may use it.";
            See(title+" × "+claim.Count+" → "+claim.Target.Title,
                "Bag · "+Free17(claim.Target.Bag)+" slots free · Cypher space "+CypherSpace(claim.Target)+
                " · Projected "+can+" moved · "+(claim.Count-can)+" left · "+why+
                (claim.Review?" · Approval required.":""),
                revealed?claim.Template.name:null);
        }
        private void Items17Salvage()
        {
            if (IsDirectory) return;
            Items17Banner=Items17Policy.Filters(TransferValue("invRange"),TransferValue("invDelay"),
                TransferValue("invMinimum"),TransferValue("invMinRank"))+
                " · "+LootStatus()+" · Approve or leave pending items before travel. Unapproved drops stay behind.";
        }
    }
}
