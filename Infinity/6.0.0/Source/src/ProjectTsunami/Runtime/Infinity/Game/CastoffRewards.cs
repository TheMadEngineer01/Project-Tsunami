// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.IO;
using Game.Character;
using InfinityToolkit;
using InXile;
using InXile.Codex;
using InXile.Inventory;

namespace ProjectTsunami.Runtime
{
    // No inventory handles, callbacks or account identifiers cross the panel boundary.
    internal sealed class OutfitInspection
    {
        internal readonly RewardStatus Status = new RewardStatus {
            Definition="Unavailable", Inventory="Unknown", History="Unknown",
            Note="Load the Last Castoff in a stable scene and refresh."
        };
        internal string Route;
        internal int Target;

        internal void Block(string note)
        {
            Route = Status.Action = null;
            Status.Note = note;
        }

        internal NativeRow Match(NativeRow[] rows)
        {
            if (Route==null || rows==null) return null;
            NativeRow found = null;
            foreach (var row in rows)
            {
                if (row.SearchId!=Route) continue;
                if (found!=null || !row.Listed || !row.CanEdit || row.Minimum!=Target || row.Maximum!=Target ||
                    row.Current!=1-Target) return null;
                found = row;
            }
            return found;
        }
    }

    internal sealed partial class NativeToolkit
    {
        internal const int OutfitSection = 11;
        private OutfitInspection inspection;

        private const string Coverage17="Merchants and inactive companions may hold other copies.";
        private string PartyPiece17(BackerPolicy recipe,bool locations)
        {
            try
            {
                // A fresh read must not invalidate the original recovery snapshot.
                var probe=new NativeToolkit(translate);
                var state=probe.CheckOutfit(recipe.Audit);
                if (state==null || state.Count<0) return "active party unknown";
                string result=state.Count==0?"missing from active party":"held by active party × "+N(state.Count);
                if (locations)
                    result+=" · Companion bags "+N(probe.otherBags17)+" · Companion equipment "+N(probe.otherGear17);
                return result;
            }
            catch (Exception) { return "active party unknown"; }
        }

        internal RewardStatus InspectContext(string id)
        {
            if (id!="TSU-001" && id!="TSU-034" && id!="TSU-035") return null;
            var result = new RewardStatus {
                Inventory="No separate inventory item", History="Unknown", Definition="Unknown",
                Note="Read only. Refresh after loading a stable scene."
            };
            if (!Ready()) return result;
            if (id=="TSU-001")
            {
                var checker=SingleChecker();
                var lines=new string[BackerPolicy.Outfits.Length];
                var holdings=new string[lines.Length];
                for (int i=0;i<lines.Length;i++)
                {
                    var recipe=BackerPolicy.Outfits[i];
                    bool? flag=Receipt(recipe,checker);
                    string title=recipe.Audit=="TSU-002"?"Mindforged Plating":
                        recipe.Audit=="TSU-003"?"Witcrafted Shapestone Harness":"Willwoven Adamant Regalia";
                    holdings[i]=title+" · "+PartyPiece17(recipe,false);
                    lines[i]=recipe.Audit+" "+(flag==true?"set":flag==false?"clear":"unknown");
                }
                result.Definition="Three outfit slots. No fourth set item.";
                result.Inventory=String.Join("\n",holdings)+"\n"+Coverage17;
                result.History="Native receipt flags · "+String.Join(" · ",lines);
                result.Note="Inspect each bonus separately. These flags do not establish account ownership.";
            }
            else if (id=="TSU-034")
            {
                var active=Party.GetInstance();
                if (active==null || active.PartyMembers==null) return result;
                bool present=false;
                foreach (var member in active.PartyMembers)
                {
                    if (member==null || member.Secondary) continue;
                    var actor=member.Mob as PC;
                    if (actor!=null && PartyMembers.IsCorrectPartyMember(actor,PartyMember.Oom)) present=true;
                }
                result.Definition="Oom · companion";
                result.History=present?"Observed in active party":"Not observed in active party";
                result.Note="Party presence alone cannot establish quest progress. No recruitment or story changes.";
            }
            else
            {
                var codex=CodexManager.Instance;
                if (codex==null || !codex.isActiveAndEnabled) return result;
                int count=0;
                foreach (var entry in codex.GetActiveCodicesWithPredicate(delegate {return true;}))
                    if (entry==null || ++count>2048) return result;
                result.Definition="Voluminous Codex · active journal";
                result.History=N(count)+" entries currently active";
                result.Note="Discovered entries only. No unlocks or total completion estimate.";
            }
            return result;
        }

        // Search constructs a fresh party and scene snapshot. Only the guarded
        // catalog entry can return an editable recovery or undo row.
        internal OutfitInspection InspectOutfit(BackerPolicy recipe)
        {
            inspection = new OutfitInspection();
            try
            {
                if (interruptedBatch!=null)
                {
                    inspection.Block("Inspect the interrupted transfer in Item catalog first.");
                    return inspection;
                }
                var rows = Search(OutfitSection,recipe.Audit);
                if (inspection.Route==recipe.Audit)
                {
                    if (inspection.Match(rows)==null)
                        inspection.Block("The catalog or inventory guard declined this edit. Refresh in ordinary exploration.");
                    else
                    {
                        inspection.Status.Action = inspection.Target==0 ? "Review undo" : "Review recovery";
                        inspection.Status.Note = inspection.Target==0 ?
                            "Only the original unmoved recovery can be removed. Its local claim remains." :
                            "One attempt per outfit and campaign in this profile. Keep an independent save.";
                    }
                }
                return inspection;
            }
            finally { inspection = null; Invalidate(); }
        }

        private void DescribeOutfit(BackerPolicy recipe, UnityEngine.MonoBehaviour checker)
        {
            var status = inspection.Status;
            bool? access = Access(recipe), prior = Receipt(recipe,checker);
            bool? claimed = null;
            if (inventoryConfig!=null && session!=Guid.Empty)
            {
                string file = Path.Combine(Path.Combine(inventoryConfig.RootDirectory,"InfinityClaims"),recipe.ClaimName(session));
                using (var marker=UnifiedPreferences.OpenOrdinary(file)) claimed = marker!=null;
            }
            status.History = "Native receipt " + (prior==true?"set":prior==false?"clear":"unknown") +
                " · game access " + (access==true?"reported":access==false?"not reported":"unknown") +
                " · local attempt " + (claimed==true?"reserved":claimed==false?"absent":"unknown");
            var manager = MonoBehaviourSingleton<ItemManager>.HasInstance() ? MonoBehaviourSingleton<ItemManager>.GetInstance() : null;
            var item = LiveOutfit(recipe,manager);
            if (item==null)
            {
                inspection.Block("No exact live bonus template. Starter garments cannot substitute for a bonus.");
                return;
            }
            status.Definition = "Bonus slot matched " + item.name + " · name key " + N(recipe.NameKey);
            var who = RecipientFor(hero);
            if (who==null || who.Companion!=Guid.Empty)
            {
                inspection.Block("The Last Castoff's inventory is unavailable.");
                return;
            }
            var stock = ReadLine(who,new CatalogEntry { Item=item, Category=2 });
            bool other = OccupiedElsewhere(item,who.Bag);
            bool worn = false;
            foreach (var equipped in who.Gear) if (SameTemplate(equipped,item)) worn = true;
            bool undo = stock.Item!=null;
            InventoryItem tracked;
            bool same = undo && recovered.TryGetValue(recipe.Audit,out tracked) && ReferenceEquals(tracked,stock.Item);
            status.Inventory = "Last Castoff bag " + N(stock.Quantity) +
                (worn?" · equipped":other?" · other location occupied or unresolved":" · no active party conflict") +
                (stock.Conflict?" · inconsistent stock":"") + (same?" · tracked recovery":"")+" · "+PartyPiece17(recipe,true)+" · "+Coverage17;
            if (!writable || inBattle || !TransferSafe() || !who.Valid() || !Eligible(hero) || !AllowedWearer(who,item))
                inspection.Block("Read only here. Return to ordinary exploration outside combat and close other windows.");
            else if (prior!=true || access!=true || claimed==null)
                inspection.Block("Recovery requires reported game access, a prior native receipt and a readable local attempt history.");
            else if (!BackerPolicy.Permit(true,true,other,stock.Conflict,stock.Quantity,claimed.Value,same,undo) ||
                undo && (!IdentityIn(who.Bag,stock.Item) || Equipped(who,stock.Item)))
                inspection.Block("Ownership, stock or an earlier attempt prevents another edit. Original grants cannot be removed.");
            else if (!undo && !HasSlot(who.Bag))
                inspection.Block("A free ordinary backpack slot is required.");
            else if (invScan==null)
            {
                var bank=ItemBank==null?null:ItemBank.GetValue(manager) as ItemTemplate[];
                if (bank==null || bank.Length==0 || bank.Length>50000)
                { inspection.Block("The native item bank is unavailable."); return; }
                inspection.Route = "invScan";
                inspection.Target = 1;
                status.Action = "Review catalog scan";
                status.Note = "Confirm the catalog scan first. Return here and refresh after it finishes.";
            }
            else if (!invScan.Complete)
                inspection.Block((invScan.Paused?"Resume the paused scan in Item catalog. ":"Catalog scan in progress. ") +
                    N(invScan.Next)+"/"+N(invScan.Bank.Length)+" · Refresh when complete.");
            else
            {
                inspection.Route = recipe.Audit;
                inspection.Target = undo?0:1;
            }
        }
    }

    internal sealed partial class UnifiedPanel
    {
        private string rewardId, rewardRoute, rewardStamp;
        private int rewardTarget;
        private bool rewardFromDesk;
        internal bool RewardPending { get { return rewardId!=null; } }

        private OutfitInspection InspectOffer(string id)
        {
            var recipe = BackerPolicy.Find(id);
            if (recipe==null || Hub.Project!="Tsunami") return null;
            if ((failed&1)!=0) return new OutfitInspection { Status={Note="Inventory tools are suspended for this session."} };
            // Never invalidate an existing review just to inspect an audit record.
            return new NativeToolkit(Text).InspectOutfit(recipe);
        }

        internal RewardStatus InspectReward(string id)
        {
            // The loader and both managed assemblies have passed startup checks.
            // Definitions, receipts and inventory belong to this game session.
            if (Hub.Project!="Tsunami") return null;
            if (BackerPolicy.Find(id)==null) return new NativeToolkit(Text).InspectContext(id);
            var report = InspectOffer(id);
            return report==null ? null : report.Status;
        }

        internal void QueueReward(string id)
        {
            bool embedded=EmbeddedRewards;
            if ((!embedded && (!Hub.Visible || visible)) || RewardPending) return;
            var fresh = InspectOffer(id);
            if (fresh==null || fresh.Route==null || String.IsNullOrEmpty(fresh.Status.Action)) return;
            var stamp = NativeToolkit.DirectoryStamp();
            if (stamp==null) return;
            rewardId = id;
            rewardRoute = fresh.Route;
            rewardTarget = fresh.Target;
            rewardStamp = stamp;
            rewardFromDesk = embedded;
            Hub.LeaveRewards();
        }

        // Handoff on the next Update avoids reusing the selection click in a review.
        // Recreate the original guarded review from a fresh search. Only the
        // existing Confirm button can call CommitReview and its checkpoint check.
        internal bool OpenReward()
        {
            string id=rewardId, route=rewardRoute, stamp=rewardStamp;
            int proposed=rewardTarget;
            bool fromDesk=rewardFromDesk;
            rewardFromDesk=false;
            rewardId=rewardRoute=rewardStamp=null;
            if (id==null || Hub.Visible || Hub.FeatureActive || visible!=fromDesk || stamp==null ||
                stamp!=NativeToolkit.DirectoryStamp() || (fromDesk && !CanLeaveTools())) return false;
            var current = InspectOffer(id);
            if (current==null || current.Route!=route || current.Target!=proposed) return false;
            SetTab(6);
            DropRows();
            section=NativeToolkit.OutfitSection;
            railReveal=true;
            search=route;
            Open();
            if (!visible) return false;
            var row=current.Match(rows);
            if (row==null) { Close(); return false; }
            SelectRow(row);
            Prepare();
            if (review==null || !review.Valid) { Close(); return false; }
            return true;
        }
    }
}
