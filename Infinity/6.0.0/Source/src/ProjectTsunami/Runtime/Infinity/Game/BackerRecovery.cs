// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using InXile;
using InXile.Inventory;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly Dictionary<string,InventoryItem> recovered = new Dictionary<string,InventoryItem>();
        private static void ForgetRecovered(object sender, EventArgs args)
        {
            var item = sender as InventoryItem;
            if (item == null) return;
            item.OwnerChanged -= ForgetRecovered;
            foreach (var outfit in BackerPolicy.Outfits)
            {
                InventoryItem previous;
                if (recovered.TryGetValue(outfit.Audit,out previous) && ReferenceEquals(item,previous))
                    recovered.Remove(outfit.Audit);
            }
        }

        private static void ForgetOutfits()
        {
            foreach (var item in recovered.Values) item.OwnerChanged -= ForgetRecovered;
            recovered.Clear();
        }

        private static ItemTemplate LiveOutfit(BackerPolicy recipe, ItemManager manager)
        {
            if (manager==null || !MonoBehaviourSingleton<ItemManager>.HasInstance() ||
                !ReferenceEquals(manager,MonoBehaviourSingleton<ItemManager>.GetInstance())) return null;
            var bonus = manager.BonusClassArmors;
            if (bonus == null) return null;
            var gameTemplate = recipe.Audit=="TSU-002" ? bonus.GlaiveArmor :
                recipe.Audit=="TSU-003" ? bonus.JackArmor : bonus.NanoArmor;
            if (gameTemplate==null) return null;
            var item = manager.GetSharedItemTemplate(gameTemplate) as ItemTemplate_Wearable;
            if (item==null || item.GetType()!=typeof(ItemTemplate_Wearable) || item.displayName==null ||
                item.CanStack() || item.questItem || item.Oddity || item.hideItemDataInTooltips || item.sprite==null ||
                item.value<=0 || item.CannotUnequip || item.EquipmentSlot!=EquipmentSlot.Body ||
                !recipe.Exact(item.name,item.displayName.StringID,gameTemplate.name,false)) return null;
            return item;
        }

        private static bool VerifiedOutfit(BackerPolicy recipe, CatalogEntry row, UnityEngine.MonoBehaviour checker)
        {
            return row!=null && row.Item!=null && !row.Conflict && row.Raw!=null &&
                invScan!=null && invScan.Manager!=null && invScan.Language==CatalogLanguage() && invScan.Complete &&
                ReferenceEquals(ItemBank.GetValue(invScan.Manager),invScan.Bank) &&
                invScan.Bank[row.Offset]==row.Raw && invScan.Manager.GetSharedItemTemplate(row.Raw)==row.Item &&
                checker!=null && checker.isActiveAndEnabled && LiveOutfit(recipe,invScan.Manager)==row.Item;
        }

        private static bool? Access(BackerPolicy recipe)
        {
            Type rights = typeof(ItemManager).Assembly.GetType("InXile.DLC.DLCAccessRights",false);
            if (rights==null || !typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(rights)) return null;
            var live = UnityEngine.Object.FindObjectsOfType(rights);
            if (live.Length!=1) return null;
            var source = live[0] as UnityEngine.MonoBehaviour;
            if (source==null || !source.isActiveAndEnabled) return null;
            string name = recipe.Audit=="TSU-002" ? "HasAccessMindforgedPlating" :
                recipe.Audit=="TSU-003" ? "HasAccessWitchcraftedHarness" : "HasAccessWillwovenRegalia";
            PropertyInfo flag = rights.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if (flag==null || flag.PropertyType!=typeof(bool)) return null;
            return (bool)flag.GetValue(source,null);
        }

        private static bool? Receipt(BackerPolicy recipe, UnityEngine.MonoBehaviour checker)
        {
            if (checker==null || CheckerType==null) return null;
            FieldInfo flag = CheckerType.GetField(recipe.ReceiptFlag,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if (flag==null || flag.FieldType!=typeof(bool)) return null;
            return (bool)flag.GetValue(checker);
        }

        private static readonly Type CheckerType=typeof(ItemManager).Assembly.GetType("DLCItemChecker",false);
        private static UnityEngine.MonoBehaviour SingleChecker()
        {
            if (CheckerType==null || !typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(CheckerType)) return null;
            var live = UnityEngine.Object.FindObjectsOfType(CheckerType);
            var match = live.Length==1 ? live[0] as UnityEngine.MonoBehaviour : null;
            return match!=null && match.isActiveAndEnabled ? match : null;
        }

        private void RecoveryRow(BackerPolicy recipe)
        {
            if (!String.Equals(query,recipe.Audit,StringComparison.OrdinalIgnoreCase) || IsDirectory) return;
            string id = recipe.Audit;
            try
            {
                CatalogEntry row;
                UnityEngine.MonoBehaviour checker = SingleChecker();
                if (inspection!=null) DescribeOutfit(recipe,checker);
                if (invScan==null || !invScan.Complete || !invScan.ByName.TryGetValue(recipe.Id,out row) ||
                    !VerifiedOutfit(recipe,row,checker) || inventoryConfig==null || session==Guid.Empty)
                { See(id,"Complete a catalog scan. Recovery requires one exact bonus template and a live receipt checker.",id); return; }
                Recipient who = RecipientFor(hero);
                if (who==null || who.Companion!=Guid.Empty || !AllowedWearer(who,row.Item))
                { See(id,"The Last Castoff is unavailable.",id); return; }
                var before = ReadLine(who,row);
                bool undo = before.Item!=null;
                string title = id+" · "+(String.IsNullOrEmpty(row.Title) ? row.ID : row.Title);
                string dir=ModuleConfiguration.OrdinaryPath(Path.Combine(inventoryConfig.RootDirectory,"InfinityClaims"));
                string file=ModuleConfiguration.OrdinaryPath(Path.Combine(dir,recipe.ClaimName(session)));
                var stamp = new BagStamp(who);
                int generation = catalogGeneration;
                Func<bool> coherent = delegate
                {
                    if (inBattle || !MayEdit() || !TransferSafe() || !stamp.Unchanged() || !who.Valid() ||
                        generation!=catalogGeneration || !Eligible(who.Actor) || who.Actor != hero ||
                        !ReferenceEquals(SingleChecker(),checker) || !VerifiedOutfit(recipe,row,checker) ||
                        !AllowedWearer(who,row.Item) || Access(recipe)!=true || Receipt(recipe,checker)!=true ||
                        !undo && !HasSlot(who.Bag)) return false;
                    Stock current=ReadLine(who,row);
                    if (current.Quantity!=before.Quantity || !ReferenceEquals(before.Item,current.Item)) return false;
                    InventoryItem tracked;
                    bool same=recovered.TryGetValue(id,out tracked) && ReferenceEquals(tracked,current.Item);
                    if (undo && (!IdentityIn(who.Bag,current.Item) || Equipped(who,current.Item))) return false;
                    return BackerPolicy.Permit(true,true,OccupiedElsewhere(row.Item,who.Bag),current.Conflict,
                        current.Quantity,File.Exists(ModuleConfiguration.OrdinaryPath(file)),same,undo);
                };
                string context=InfinityToolkit.Hub.Store+" · "+row.ID+" · "+who.Title+
                    " · native receipt flag "+(Receipt(recipe,checker)==true?"set":Receipt(recipe,checker)==false?"clear":"unknown")+
                    " · access "+(Access(recipe)==true?"reported":"unconfirmed")+" · bag "+N(before.Quantity);
                if (!writable || !coherent())
                { See(title,context+" · Recovery unavailable. Starter gear and original grants are unchanged.",id);return; }
                int target=undo?0:1;
                Edit((undo ? "Undo recovery · " : "Recover one · ")+title,context+
                    " · Inventory only. Keep a separate save. One attempt per campaign in this settings folder. Undo before moving, equipping, travel or reload.",
                    before.Quantity,target,target,target,"itemEffect",coherent,delegate(int value) {
                        if (value!=target || !coherent()) return null;
                        int shins = player.shins;
                        if (undo)
                        {
                            if (!ReferenceEquals(who.Bag.Take(before.Item),before.Item)) return null;
                            ForgetRecovered(before.Item,EventArgs.Empty);
                        }
                        else
                        {
                            Directory.CreateDirectory(ModuleConfiguration.OrdinaryPath(dir));
                            recipe.Claim(ModuleConfiguration.OrdinaryPath(file));
                            if (!who.Bag.Add(row.Item,1)) return null;
                        }
                        var after = ReadLine(who,row);
                        if (after.Conflict || after.Quantity!=target || player.shins!=shins || !who.Valid() ||
                            OccupiedElsewhere(row.Item,who.Bag) || Receipt(recipe,checker)!=true) return null;
                        if (!undo)
                        {
                            if (after.Item==null || !IdentityIn(who.Bag,after.Item) || Equipped(who,after.Item)) return null;
                            recovered.Add(id,after.Item);
                            after.Item.OwnerChanged += ForgetRecovered;
                        }
                        return N(target);
                    },id);
            }
            catch (Exception)
            {
                if (inspection!=null) inspection.Block("Unable to verify the current outfit state. No changes made.");
                See(id,"Outfit inspection unavailable. No account or entitlement operation.",id);
            }
        }
    }
}
