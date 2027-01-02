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
using System.IO;
using System.Text;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // Local recipes contain references, never instances, generated item attributes or narrative content.
        private static readonly EquipmentSlot[] OutfitWear = { EquipmentSlot.Body, EquipmentSlot.Cloak, EquipmentSlot.Ornament };
        private static readonly MethodInfo RefreshLook = typeof(Equipment).GetMethod("RefreshAppearance", BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly FieldInfo QuickContents = typeof(QuickItems).GetField("contents", VendorFields);
        private static readonly HashSet<PCEquipment> hiddenCloaks = new HashSet<PCEquipment>();

        private static void TsunamiCloak(PCEquipment __instance,ref AppearancePiece __result)
        {
            if (readyToTransfer && hiddenCloaks.Contains(__instance)) __result = null;
        }

        private static void ResetOutfit()
        {
            var reset = new List<PCEquipment>(hiddenCloaks);
            hiddenCloaks.Clear();
            foreach (PCEquipment gear in reset)
                if (gear!=null && !GameState.ApplicationQuitting && !GameState.IsLoading && RefreshLook!=null)
                    try { RefreshLook.Invoke(gear,null); } catch (Exception) { }
        }

        private static void Look(Recipient owner, bool hide)
        {
            if (hide) hiddenCloaks.Add(owner.Gear);
            else hiddenCloaks.Remove(owner.Gear);
            RefreshLook.Invoke(owner.Gear,null);
        }

        private static string OutfitID(InventoryItem item)
        {
            if (item == null) return "-";
            string id=InventoryPolicy.Key(item.Instance.ItemTemplate.name);
            if (id==null || id=="-") throw new InvalidDataException();
            return id;
        }

        private static string OutfitData(Recipient actor,Guid campaign)
        {
            var lines=new List<string> { "The Last Castoff 1",campaign.ToString("N"),actor.Companion.ToString("N") };
            foreach (EquipmentSlot slot in OutfitWear) lines.Add(OutfitID(actor.Gear.GetItemForSlot(slot)));
            var weapon=actor.Gear.GetActiveWeaponSet();
            lines.Add(weapon==null?"-":OutfitID(weapon.GetWeapon()));
            lines.Add(weapon==null?"-":OutfitID(weapon.GetOffhand()));
            foreach (var item in actor.Actor.GetQuickItems()) lines.Add(OutfitID(item));
            return string.Join("|",lines.ToArray());
        }

        private static string ReadOutfit(string file)
        {
            using (FileStream data=UnifiedPreferences.OpenOrdinary(ModuleConfiguration.OrdinaryPath(file)))
                return data==null ? null : UnifiedPreferences.ReadUtf8(data,16384);
        }

        private static bool WriteOutfit(string file,string content)
        {
            byte[] bytes=new UTF8Encoding(false,true).GetBytes(content);
            if (bytes.Length>16384) return false;
            string dir=ModuleConfiguration.OrdinaryPath(Path.GetDirectoryName(file));
            Directory.CreateDirectory(dir);
            string staging=ModuleConfiguration.OrdinaryPath(Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp"));
            bool created=false;
            try
            {
                using (FileStream output=new FileStream(staging, FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { created=true; output.Write(bytes,0,bytes.Length); }
                File.Move(staging,ModuleConfiguration.OrdinaryPath(file));
                created=false;
                return ReadOutfit(file)==content;
            }
            finally { if(created) File.Delete(ModuleConfiguration.OrdinaryPath(staging)); }
        }

        // Native quick items are automatic links to bag entries. A recipe can re-order
        // existing links, never synthesize, detach, overwrite or change their owner.
        private sealed class QuickOrder
        {
            private InventoryContents links;
            private int[] keys;
            private InventoryItem[] desired;
            internal static QuickOrder Capture(Recipient who,string[] requested)
            {
                QuickItems quick=who.Actor.GetQuickItems();
                var list=quick==null || QuickContents==null ? null : QuickContents.GetValue(quick) as InventoryContents;
                if (list==null || !ReferenceEquals(list.LinkedContainer,who.Bag) || list.NumInventoryItems()>512) return null;
                int[] slots=list.SlotsWithItems().ToArray();
                Array.Sort(slots);
                if (requested!=null && requested.Length!=8+slots.Length) return null;
                var order=new QuickOrder { links=list,keys=slots,desired=new InventoryItem[slots.Length] };
                var available=new Dictionary<string,InventoryItem>(StringComparer.Ordinal);
                for (int i=0;i<slots.Length;i++)
                {
                    InventoryItem entry=list.Get(slots[i]);
                    if (!IdentityIn(who.Bag,entry) || !(entry.Instance is ItemInstance_Usable) || !quick.Has(entry)
                        || !AllowedCatalogItem(entry.Instance.ItemTemplate,false)) return null;
                    if (requested==null) order.desired[i]=entry;
                    else
                    {
                        string name=OutfitID(entry);
                        if (available.ContainsKey(name)) return null;
                        available.Add(name,entry);
                    }
                }
                if (requested!=null)
                    for(int i=0;i<slots.Length;i++)
                    {
                        string name=requested[8+i];
                        if (!available.TryGetValue(name,out order.desired[i])) return null;
                        available.Remove(name);
                    }
                return order;
            }

            internal bool Matches(Recipient who,bool reorder)
            {
                if (links.NumInventoryItems()!=keys.Length || !ReferenceEquals(links.LinkedContainer,who.Bag)
                    || !ReferenceEquals(QuickContents.GetValue(who.Actor.GetQuickItems()),links)) return false;
                for(int i=0;i<keys.Length;i++)
                    if (!IdentityIn(who.Bag,desired[i]) || !links.Has(desired[i]) || !links.HasItemInSlot(keys[i])) return false;
                for(int i=0;i<keys.Length;i++)
                {
                    if (links.Get(keys[i])==desired[i]) continue;
                    int source=links.SlotWithItem(desired[i]);
                    if (!reorder || source<0 || !links.SwapSlots(source,keys[i]) || links.Get(keys[i])!=desired[i]) return false;
                }
                return true;
            }
        }

        private sealed class GearPlan
        {
            internal Recipient Who;
            internal WeaponSet Weapons;
            internal QuickOrder Quick;
            internal InventoryItem[] Items = new InventoryItem[OutfitWear.Length];
            internal static GearPlan Current(Recipient who)
            {
                var plan=new GearPlan { Who=who, Weapons=who.Gear.GetActiveWeaponSet(),Quick=QuickOrder.Capture(who,null) };
                for (int i=0;i<OutfitWear.Length;++i) plan.Items[i]=who.Gear.GetItemForSlot(OutfitWear[i]);
                return plan;
            }
            internal bool Agrees()
            {
                if (!Who.Valid() || Weapons!=Who.Gear.GetActiveWeaponSet() || Weapons!=null && !Weapons.IsEquipped()) return false;
                for (int i=0;i<OutfitWear.Length;++i) if (Who.Gear.GetItemForSlot(OutfitWear[i])!=Items[i]) return false;
                return Quick==null || Quick.Matches(Who,false);
            }
            internal bool Apply()
            {
                if (!Who.Valid()) return false;
                for (int i=0;i<OutfitWear.Length;++i)
                {
                    EquipmentSlot slot=OutfitWear[i];
                    InventoryItem item=Items[i];
                    if (Who.Gear.GetItemForSlot(slot)==item) continue;
                    if (!Who.Gear.CanUnEquip(slot) || Who.Gear.IsSlotLocked(slot) || !HasSlot(Who.Bag)) return false;
                    if (item==null) { if (!Who.Gear.UnEquip(slot)) return false; }
                    else if (!IdentityIn(Who.Bag,item) || !Who.Gear.CanEquip(item)
                        || !Who.Gear.Equip(item.Instance as ItemInstance_Equipable,slot)) return false;
                }
                if (Weapons!=null && Who.Gear.GetActiveWeaponSet()!=Weapons && !Weapons.Equip()) return false;
                if (Quick!=null && !Quick.Matches(Who,true)) return false;
                return Agrees();
            }
        }

        private static GearPlan ResolveOutfit(Recipient who,string[] fields)
        {
            if (fields.Length<8 || fields.Length>4096 || !HasSlot(who.Bag)) return null;
            var goal=new GearPlan { Who=who, Quick=QuickOrder.Capture(who,fields) };
            for (int i=0;i<OutfitWear.Length;++i)
            {
                EquipmentSlot slot=OutfitWear[i];
                InventoryItem current=who.Gear.GetItemForSlot(slot);
                string needed=fields[i+3];
                if (OutfitID(current)==needed) { goal.Items[i]=current;continue; }
                if (who.Gear.IsSlotLocked(slot) || !who.Gear.CanUnEquip(slot)
                    || current!=null && (!ReviewedDefinition(current.Instance.ItemTemplate,false)
                        || !AllowedWearer(who,current.Instance.ItemTemplate))) return null;
                if (needed=="-") continue;
                foreach (InventoryItem candidate in who.Bag)
                {
                    if (OutfitID(candidate)!=needed) continue;
                    var eq=candidate.Instance as ItemInstance_Equipable;
                    if (eq==null || goal.Items[i]!=null || !IdentityIn(who.Bag,candidate) || !who.Gear.CanEquip(eq)
                        || !who.Gear.IsItemValidForSlot(eq,slot) || !ReviewedDefinition(eq.ItemTemplate,false)
                        || !AllowedWearer(who,eq.ItemTemplate)
                        || Equipped(who,candidate)) return null;
                    goal.Items[i]=candidate;
                }
                if (goal.Items[i]==null) return null;
            }
            WeaponSet currentSet=who.Gear.GetActiveWeaponSet();
            if (currentSet==null) return null;
            if (OutfitID(currentSet.GetWeapon())==fields[6] && OutfitID(currentSet.GetOffhand())==fields[7]) goal.Weapons=currentSet;
            else foreach (var set in who.Gear.GetWeaponSets())
            {
                if (set==null || OutfitID(set.GetWeapon())!=fields[6] || OutfitID(set.GetOffhand())!=fields[7]) continue;
                if (goal.Weapons!=null || !currentSet.IsEquipped()) return null;
                foreach (var group in new[]{currentSet,set})
                    foreach (var piece in group)
                        if (!MutableTemplate(piece.Instance.ItemTemplate) || ProtectedDefinition(piece.Instance.ItemTemplate)
                            || !IdentityIn(who.Bag,piece) || !who.Gear.CanUnEquip(piece) || !who.Gear.CanEquip(piece)) return null;
                if (who.Gear.IsSlotLocked(EquipmentSlot.Weapon) || who.Gear.IsSlotLocked(EquipmentSlot.Offhand)) return null;
                goal.Weapons=set;
            }
            return goal.Weapons==null ? null : goal;
        }

        private void OutfitDesk()
        {
            if (inventoryConfig==null || session==Guid.Empty) return;
            string dir=ModuleConfiguration.OrdinaryPath(Path.Combine(inventoryConfig.RootDirectory,"Outfits"));
            string name=IsDirectory?"":(Items17Name??"").Trim();
            if (!IsDirectory) Items17Banner="Campaign "+session.ToString("N").Substring(0,8)+" · Choose a set or enter a new name. Hide cloak affects appearance only.";
            var actors=Recipients();
            See(T("invOutfit"),T("invOutfitHelp"));
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.GetFiles(dir,"*.outfit",SearchOption.TopDirectoryOnly))
                {
                    string title=Path.GetFileNameWithoutExtension(file);
                    if (GameplayProfiles.ValidName(title) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)
                        See(title,Items17SetInfo(file,actors),title,"set17");
                    if (overflow) break;
                }
            }
            foreach (var selected in actors)
            {
                Recipient who=selected;
                bool hidden=hiddenCloaks.Contains(who.Gear);
                if (RefreshLook!=null && !hookFault)
                    Edit(T("invHide")+" · "+who.Title,T("session")+" · Appearance only",hidden?1:0,0,1,hidden?0:1,"invHideHelp",
                        delegate {return who.Valid() && hidden==hiddenCloaks.Contains(who.Gear);},
                        delegate(int value) {Look(who,value==1);return N(value);});
                foreach (var slot in OutfitWear)
                {
                    var item=who.Gear.GetItemForSlot(slot);
                    See(who.Title+" · "+EquipmentSlots.GetDisplayStringForEquipmentSlot(slot),
                        (who.Gear.IsSlotLocked(slot)?T("itemLock")+" · ":"")+(item==null?"—":Public17(item.Instance.ItemTemplate,false)?Clean(item.Instance.DisplayName):"Protected"));
                }
                if (!GameplayProfiles.ValidName(name)) continue;
                string filePath=ModuleConfiguration.OrdinaryPath(Path.Combine(dir,name+".outfit"));
                string saved=ReadOutfit(filePath);
                string before=OutfitData(who,session);
                string label=name+" · "+who.Title;
                if (saved==null)
                {
                    Edit(T("invSaveSet")+" · "+label,T("invOutfitHelp"),0,1,1,1,"invOutfitHelp",
                        delegate { return who.Valid() && ReadOutfit(filePath)==null && before==OutfitData(who,session); },
                        delegate(int value) {return WriteOutfit(filePath,before)?label:null;});
                    continue;
                }
                string[] fields=saved.Split('|');
                if (fields.Length<8 || fields.Length>4096 || Array.Exists(fields,delegate(string value) { return InventoryPolicy.Key(value)==null; })
                    || fields[0]!="The Last Castoff 1" || fields[1]!=session.ToString("N")
                    || fields[2]!=who.Companion.ToString("N")) {See(label,T("itemLock"));continue;}
                var original=GearPlan.Current(who);
                var stamp=new BagStamp(who);
                var requested=ResolveOutfit(who,fields);
                bool snapshot=Items17Snapshot;
                string snapshotName="Before-"+Guid.NewGuid().ToString("N").Substring(0,10);
                string details=Items17Compare(who,fields,requested,before)+
                    (snapshot?"\nSnapshot before restore · "+snapshotName:"\nRestore without snapshot");
                var quick=new List<string>();
                foreach (InventoryItem entry in who.Actor.GetQuickItems()) quick.Add(OutfitID(entry));
                if ((requested==null || requested.Quick==null) && string.Join("|",quick.ToArray())!=string.Join("|",fields,8,fields.Length-8))
                    details+=" · "+T("invQuick");
                else if (requested!=null && requested.Quick!=null && !requested.Quick.Matches(who,false))
                    details+=" · "+T("invRestoreHelp");
                if (requested==null) {See(label,T("itemLock")+" · "+details);continue;}
                if (requested.Agrees()) {See(label,T("active")+" · "+details);continue;}
                Edit(T("invRestore")+" · "+label,details,0,1,1,1,"invRestoreHelp",delegate {
                    return who.Valid() && stamp.Unchanged() && original.Agrees() && ReadOutfit(filePath)==saved
                        && before==OutfitData(who,session) && ResolveOutfit(who,fields)!=null;
                },delegate(int value) {
                    bool done=false;
                    if(snapshot && !WriteOutfit(Path.Combine(dir,snapshotName+".outfit"),before)) return null;
                    if(!who.Valid() || !stamp.Unchanged() || !original.Agrees() || ReadOutfit(filePath)!=saved) return null;
                    try { done=requested.Apply() && requested.Agrees();return done?label:null; }
                    finally { if(!done && who.Valid()) original.Apply(); }
                });
            }
        }
    }
}
