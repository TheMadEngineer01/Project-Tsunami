// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InXile;
using InXile.Inventory;
using Game.Character;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal string Items17Name="";
        internal bool Items17Snapshot=true;

        private string Items17SetInfo(string file,List<Recipient> actors)
        {
            try
            {
                string content=ReadOutfit(file);
                if (content==null) return "Unavailable";
                string[] fields=content.Split('|');
                if (fields.Length<8 || fields[0]!="The Last Castoff 1") return "Unknown format";
                if (fields[1]!=session.ToString("N")) return "Different campaign · Locked";
                foreach (var who in actors)
                    if (fields[2]==who.Companion.ToString("N")) return "Current campaign · "+who.Title;
                return "Current campaign · Wearer unavailable";
            }
            catch (IOException) { return "Unavailable"; }
            catch (UnauthorizedAccessException) { return "Unavailable"; }
        }

        private string Items17Compare(Recipient who,string[] fields,GearPlan requested,string before)
        {
            var detail=new StringBuilder("Current campaign · "+who.Title);
            var live=before.Split('|');
            for (int i=0;i<OutfitWear.Length;i++)
            {
                var slot=OutfitWear[i];
                var current=who.Gear.GetItemForSlot(slot);
                string needed=fields[3+i];
                bool blocked=!HasSlot(who.Bag) || who.Gear.IsSlotLocked(slot) || !who.Gear.CanUnEquip(slot)
                    || current!=null && (!ReviewedDefinition(current.Instance.ItemTemplate,false)
                        || !AllowedWearer(who,current.Instance.ItemTemplate));
                int count=needed=="-"?1:0;
                foreach (InventoryItem candidate in who.Bag)
                    if (OutfitID(candidate)==needed && needed!="-")
                    {
                        count++;
                        var gear=candidate.Instance as ItemInstance_Equipable;
                        blocked|=gear==null || !IdentityIn(who.Bag,candidate) || !who.Gear.CanEquip(gear)
                            || !who.Gear.IsItemValidForSlot(gear,slot) || !ReviewedDefinition(gear.ItemTemplate,false)
                            || !AllowedWearer(who,gear.ItemTemplate) || Equipped(who,candidate);
                    }
                detail.Append("\n").Append(EquipmentSlots.GetDisplayStringForEquipmentSlot(slot)).Append(" · ")
                    .Append(Items17Policy.Slot(live[3+i]==needed,blocked,count));
            }
            int pairs=0;
            foreach (var set in who.Gear.GetWeaponSets())
                if (set!=null && OutfitID(set.GetWeapon())==fields[6] && OutfitID(set.GetOffhand())==fields[7]) pairs++;
            for(int slot=6;slot<=7;slot++)
                detail.Append(slot==6?"\nWeapon · ":"\nOffhand · ")
                    .Append(Items17Policy.Slot(live[slot]==fields[slot],pairs==1 && requested==null,pairs));
            int index=0;
            foreach (InventoryItem quick in who.Actor.GetQuickItems())
            {
                bool reorder=requested!=null && requested.Quick!=null && (index+8>=fields.Length || fields[index+8]!=OutfitID(quick));
                detail.Append("\nQuick ").Append(++index).Append(" · ")
                    .Append(Public17(quick.Instance.ItemTemplate,false)?Clean(quick.Instance.DisplayName):"Protected")
                    .Append(reorder?" · Reorder existing link":" · Stays in place");
            }
            if (!HasSlot(who.Bag)) detail.Append("\nOne free bag slot required.");
            return detail.ToString();
        }
    }
}
