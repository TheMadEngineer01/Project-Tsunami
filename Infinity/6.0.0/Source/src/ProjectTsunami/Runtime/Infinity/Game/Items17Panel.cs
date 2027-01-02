// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        // Enter a normal search result. Never select an action or bypass review.
        internal void Items17Open(int sectionIndex, string exactId)
        {
            if (!Items17Policy.ItemPage(sectionIndex)) return;
            SetTab(6);
            DropRows();
            section=sectionIndex;
            railReveal=true;
            search=exactId??"";
            if (section==13) native.Items17ResetShop();
            Query();
        }

        private void Items17Quantity()
        {
            int n;
            if (target==null || !target.CanEdit || !native.Items17Quantity(section,target.SearchId)
                || !int.TryParse(input,out n) || n<target.Minimum || n>target.Maximum) return;
            GUILayout.Label(Items17Policy.CountChange(target.Current,n),wrap);
        }

        private void Items17Links()
        {
            string id=target.SearchId;
            if (section==14 && target.Route=="set17")
            {
                Button("Choose this set",delegate { native.Items17Name=id;search="";Query(); });
                return;
            }
            if (section==11 && !string.IsNullOrEmpty(id))
            {
                foreach (var recipe in BackerPolicy.Outfits)
                    if (id==recipe.Id || id==recipe.Audit)
                    {
                        string audit=recipe.Audit;
                        Button("Digital Rewards · "+audit,delegate {
                            if(!OpenReward17(audit)) message="Check the Digital Rewards spoiler preference.";
                            else
                            {
                                // The embedded recovery handoff requires a clean desk.
                                // Keep the item search but discard the selected edit.
                                native.Cancel();
                                target=null;
                                input="";
                                message=null;
                            }
                        });
                        break;
                    }
            }
            if (!native.Items17Linked(section,id)) return;
            GUILayout.BeginHorizontal();
            if (section!=11) Button("Item catalog",delegate { Items17Open(11,id); });
            if (section!=3) Button("Inventory",delegate { Items17Open(3,id); });
            if (section!=4) Button("Item sources",delegate { Items17Open(4,id); });
            if (native.Items17HasShelf(id)) Button("Observed shelf",delegate {
                string route=native.Items17Vendor(id);
                if (route==null) { Query(); message="Shelf changed. Observations refreshed."; }
                else Items17Open(13,route);
            });
            GUILayout.EndHorizontal();
        }

        private void Items17Toolbar()
        {
            if (!Items17Policy.ItemPage(section)) return;
            if (section==13)
            {
                GUILayout.Label("Buy and sell in the game’s trade window. "+native.Items17ShopStatus,wrap);
                GUILayout.BeginHorizontal();
                Button("Stock",delegate { native.Items17Mode=1;native.Items17Page=1;search="";Query(); });
                Button("Recent sales",delegate { native.Items17Mode=2;native.Items17Page=1;search="";Query(); });
                Button(native.Items17ShopLabel+" ›",delegate { native.Items17Cycle();search="";Query(); });
                Button("‹",delegate { native.Items17Page=Math.Max(1,native.Items17Page-1);Query(); });
                GUILayout.Label("Page "+native.Items17Page);
                Button("›",delegate { native.Items17Page=Math.Min(1024,native.Items17Page+1);Query(); });
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                Button("World tools · Prices",delegate { section=19;search="";railReveal=true;Query(); });
                Button("World · Restocking",delegate { section=10;search="";railReveal=true;Query(); });
                Button("All merchants and options",delegate { Items17Open(13,""); });
                GUILayout.EndHorizontal();
            }
            if (section==14)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Set name");
                GUI.SetNextControlName("tsu.set17");
                string name=GUILayout.TextField(native.Items17Name,32,GUILayout.MinWidth(150));
                if (name!=native.Items17Name) { native.Items17Name=name;rows=null;offset=0; }
                Button("Inspect or save",delegate {search="";Query();});
                Button("Browse saved sets",delegate { native.Items17Name="";search="";Query(); });
                GUILayout.EndHorizontal();
                Button(native.Items17Snapshot?"Snapshot before restore · On":"Snapshot before restore · Off",
                    delegate { native.Items17Snapshot=!native.Items17Snapshot;Query(); });
            }
            if (section==11) GUILayout.Label(native.Items17Progress,wrap);
            if (!string.IsNullOrEmpty(native.Items17Banner)) GUILayout.Label(native.Items17Banner,wrap);
            if (native.Items17Interrupted && (section==3 || section==25 || section==11))
            {
                Button("Inspect interrupted changes and recovery options",delegate {Items17Open(11,"");});
            }
            Button("Refresh current bags and observations",Query);
        }
    }
}
