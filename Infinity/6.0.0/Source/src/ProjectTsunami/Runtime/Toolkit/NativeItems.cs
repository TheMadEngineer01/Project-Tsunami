// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-003/004. Only live templates and observed stock. No drop rolls, file exports or merchant refresh.
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;
using InXile.Inventory;
using InXile.Merchants;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private sealed class Stock
        {
            internal InventoryItem Item;
            internal int Quantity;
            internal bool Conflict;
        }

        private static bool SameTemplate(InventoryItem item, ItemTemplate template)
        {
            return item != null && item.Instance != null && item.Instance.ItemTemplate == template;
        }

        private static bool MutableTemplate(ItemTemplate template)
        {
            if (template.questItem || template.Artifact || template.Oddity || template.hideItemDataInTooltips
                || template.value < 0 || template.displayName == null || template.displayName.StringID < 0)
                return false;
            Type t = template.GetType();
            // Exact types deliberately exclude dialog items, bonded gear, currency and special subclasses.
            if (t == typeof(ItemTemplate_Stackable) || t == typeof(ItemTemplate_Ammo)) return true;
            if (t == typeof(ItemTemplate_Usable))
            {
                ItemTemplate_Usable use = (ItemTemplate_Usable)template;
                return use.ability != null && (use.isCypher || use.IsConsumable);
            }
            if (t != typeof(ItemTemplate_Weapon) && t != typeof(ItemTemplate_RangedWeapon)
                && t != typeof(ItemTemplate_Wearable) && t != typeof(ItemTemplate_Offhand)) return false;
            ItemTemplate_Equipable gear = (ItemTemplate_Equipable)template;
            ItemTemplate_Weapon weapon = gear as ItemTemplate_Weapon;
            return !gear.CannotUnequip && !gear.RestrictToCharacter && (weapon == null || !weapon.Unarmed);
        }

        // Count actual slot contents. IInventory.CountItem counts matching entries,
        // which is not the quantity held in a stack. Reject split ownership or links.
        private static bool HiddenCypher(InventoryItem entry)
        {
            ItemInstance_Usable usable = entry.Instance as ItemInstance_Usable;
            return usable != null && usable.IsCypher && entry.Count == 1;
        }

        private static Stock InspectStock(PCInventory bag, ItemTemplate item)
        {
            Stock stock = new Stock();
            foreach (int slot in bag.SlotsWithItems())
            {
                InventoryItem entry = bag.Get(slot);
                if (!SameTemplate(entry, item)) continue;
                if (stock.Item != null || entry.Count < 1 || slot < 0 || (slot >= bag.HiddenItemSlotOffset && !HiddenCypher(entry))
                    || !entry.Instance.CanDrop() || entry.Instance.QuestItem || entry.Instance.IsArtifact
                    || entry.Instance.IsOddity || entry.Instance.ItemTemplate != item)
                    stock.Conflict = true;
                stock.Item = entry;
                stock.Quantity = checked(stock.Quantity + entry.Count);
            }
            return stock;
        }

        private bool OccupiedElsewhere(ItemTemplate item, PCInventory target)
        {
            PartyInventory shared = PartyInventory.GetInstance();
            if (shared == null || shared.QuestItems == null || shared.QuestItems.HasItem(item)) return true;
            foreach (PartyMemberAI member in members)
            {
                if (member == null || member.Secondary) continue;
                PC pc = member.Mob as PC;
                PCInventory bag = member.GetComponent<PCInventory>();
                if (pc == null || bag == null || (bag != target && bag.HasItem(item))) return true;
                PCEquipment gear = pc.equipment as PCEquipment;
                if (gear == null) return true;
                foreach (InventoryItem equipped in gear)
                    if (SameTemplate(equipped, item)) return true;
                foreach (WeaponSet set in gear.GetWeaponSets())
                    if (set != null && (SameTemplate(set.GetWeapon(), item) || SameTemplate(set.GetOffhand(), item)))
                        return true;
                QuickItems quick = pc.GetQuickItems();
                if (quick != null)
                    foreach (ItemInstance_Usable use in quick.GetItems())
                        if (use != null && use.ItemTemplate == item)
                        {
                            // Native quick items can be links to the very same bag instance.
                            if (bag != target) return true;
                            Stock owned = InspectStock(target, item);
                            if (owned.Conflict || owned.Item == null || !ReferenceEquals(owned.Item.Instance,use))
                                return true;
                        }
            }
            return false;
        }

        private static void Observe(Dictionary<ItemTemplate, List<string>> found, ISlottedInventory inventory,
            string source)
        {
            if (inventory == null) return;
            foreach (int slot in inventory.SlotsWithItems())
            {
                InventoryItem entry = inventory.Get(slot);
                if (entry == null || entry.Instance == null || entry.Count < 1) continue;
                ItemTemplate template = entry.Instance.ItemTemplate;
                if (template == null) continue;
                List<string> sources;
                if (!found.TryGetValue(template, out sources)) found.Add(template, sources = new List<string>());
                if (sources.Count < 5 && !sources.Contains(source)) sources.Add(source);
            }
        }

        private Dictionary<ItemTemplate, List<string>> Sources()
        {
            var found = new Dictionary<ItemTemplate, List<string>>();
            string place = Clean(GUIUtils.GetSceneDisplayName(scene.name));
            foreach (Merchant merchant in UnityEngine.Object.FindObjectsOfType<Merchant>())
            {
                try
                {
                    if (VisibleVendorOwner(merchant) != null)
                    {
                        Items17Shelf(merchant);
                        Observe(found, merchant.Inventory, "Confirmed shelf · " + Clean(merchant.MerchantName) + " · " + place + " · " + items17Time);
                    }
                }
                catch (Exception) { incomplete = true; }
            }
            foreach (InventoryContainer container in UnityEngine.Object.FindObjectsOfType<InventoryContainer>())
            {
                try
                {
                    if (container != null && container.isActiveAndEnabled && container.IsRevealed && container.HasBeenOpened)
                        {
                        if (container is InventoryContainerLootBag) Items17Drops(container);
                        Observe(found, container, (container is InventoryContainerLootBag ? "Observed drop" : "Opened container") + " · " + place + " · " + items17Time);
                    }
                }
                catch (Exception) { incomplete = true; }
            }
            PartyInventory shared = PartyInventory.GetInstance();
            if (shared != null) Observe(found, shared.QuestItems, T("questItem"));
            return found;
        }

        private void Inventory(bool provenance, int kindFilter=0)
        {
            if (!MonoBehaviourSingleton<ItemManager>.HasInstance()) { incomplete = true; return; }
            ItemManager manager = MonoBehaviourSingleton<ItemManager>.GetInstance();
            PCInventory bag = hero.GetComponent<PCInventory>();
            if (manager == null || bag == null) { incomplete = true; return; }
            List<ItemTemplate> items = manager.GetItemTemplatesOfType<ItemTemplate>();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var sources = provenance && !IsDirectory ? Sources() : null;
            if (!IsDirectory) Items17Bags(kindFilter,provenance);
            var observed17=sources==null?null:new HashSet<ItemTemplate>(sources.Keys);
            if (sources!=null && invScan!=null && invScan.Complete && invScan.Manager==manager) MerchantDefinitions(invScan,sources);
            var priority = new HashSet<ItemTemplate>();
            if (sources != null) priority.UnionWith(sources.Keys);
            else foreach (InventoryItem entry in bag)
                if (entry != null && entry.Instance != null && entry.Instance.ItemTemplate != null)
                    priority.Add(entry.Instance.ItemTemplate);
            foreach (ItemTemplate item in items)
            {
                if (item == null || string.IsNullOrEmpty(item.name)) continue;
                int count;
                counts.TryGetValue(item.name, out count);
                counts[item.name] = count + 1;
            }
            var seen = new HashSet<ItemTemplate>();
            foreach (bool first in new[] { true, false })
            foreach (ItemTemplate item in items)
            {
                if (item == null || priority.Contains(item) != first || !seen.Add(item)) continue;
                try
                {
                    string id = item.name;
                    if (string.IsNullOrEmpty(id)) continue;
                    bool exact = string.Equals(id, query, StringComparison.OrdinalIgnoreCase);
                    if (results.Count >= Limit && !exact && overflow) continue;
                    bool seenHere=bag.HasItem(item) || observed17!=null && observed17.Contains(item);
                    if (!Public17(item,seenHere)) continue;
                    string title = Clean(item.displayName.GetText());
                    if (string.IsNullOrEmpty(title)) continue;
                    string label = string.IsNullOrEmpty(title) ? Clean(id) : title + " · " + Clean(id);
                    ItemTemplate_Usable use = item as ItemTemplate_Usable;
                    if (kindFilter==1 && (use==null || !use.isCypher) || kindFilter==2 && !SpecialDefinition(item)) continue;
                    string kind = T(item.questItem ? "questItem" : item is ItemTemplate_Equipable ? "gear"
                        : use != null && use.isCypher ? "cypher" : item.CanStack() ? "stack" : "item");
                    string detail = kind + " · " + item.GetType().Name;
                    string tier=GearTier(item);
                    if (tier.Length>0) detail+=" · "+tier;
                    if (IsDirectory) { See(label,detail,id);continue; }
                    if (counts[id]==1 && manager.GetItemTemplate(id)==item) items17Ids.Add(id);
                    else detail+=" · Ambiguous template. Links unavailable.";
                    if (sources!=null)
                    {
                        detail+=item.questItem?" · Protected story item":bag.HasItem(item)?" · In protagonist bag":
                            observed17.Contains(item)?" · Observed locally":" · Definition only";
                        if (item is ItemTemplate_BondedArtifact)
                            detail+=" · Bonded equipment · Protagonist only. Equipping can bind the item. Original and equipped gear cannot be retired.";
                        string last;
                        if (items17Drops.TryGetValue(item,out last) && last!=items17Time)
                            detail+=" · Previously observed drop · "+last;
                    }
                    if (sources != null)
                    {
                        List<string> matches;
                        string observation = sources.TryGetValue(item, out matches)
                            ? string.Join(" / ", matches.ToArray()) + " · " + T("provenance")
                            : T("unknown");
                        See(label, detail + " · " + observation, id);
                    }
                    else if (exact || Match(label, detail))
                        ItemRow(manager, bag, item, id, counts[id] == 1, label, detail);
                }
                catch (Exception) { incomplete = true; }
            }
        }

        private bool CanAcquire(PCInventory bag, ItemTemplate item)
        {
            if (!bag.AnyFreeSlots()) return false;
            ItemTemplate_Usable use = item as ItemTemplate_Usable;
            if (use != null && use.isCypher)
            {
                int count = 0;
                foreach (InventoryItem held in bag)
                {
                    if (held == null || held.Instance == null) continue;
                    var current = held.Instance as ItemInstance_Usable;
                    if (current != null && current.IsCypher) count = checked(count + held.Count);
                }
                return count < hero.CypherLimit;
            }
            // Native onboarding can auto-equip a first acquisition. Avoid that side effect.
            if (item is ItemTemplate_Weapon || item is ItemTemplate_Offhand)
            {
                var gear = hero.equipment as PCEquipment;
                if (gear == null) return false;
                var set = gear.GetActiveWeaponSet();
                if (set == null || (set.GetWeapon() == null && set.GetOffhand() == null)) return false;
            }
            return true;
        }

        private void ItemRow(ItemManager manager, PCInventory bag, ItemTemplate item, string id, bool unambiguous,
            string label, string detail)
        {
            Stock before = InspectStock(bag, item);
            int old = before.Quantity;
            bool stack = item.CanStack();
            int limit = stack && !(item is ItemTemplate_Usable) ? 99 : 1;
            var who=RecipientFor(hero);
            if (who==null || interruptedBatch!=null) {See(label,detail+" · Inspect Item catalog before editing.",id);return;}
            if (before.Item!=null && stack) limit=Math.Min(limit,MaxStack(before.Item));
            detail+=" · "+who.Title+" · Bag · Ordinary quantity edit";
            if (!writable || !unambiguous || before.Conflict || old > limit || !MutableTemplate(item)
                || string.IsNullOrEmpty(item.displayName.GetText()) || manager.GetItemTemplate(id) != item
                || OccupiedElsewhere(item, bag) || (old == 0 && !CanAcquire(bag,item)))
            {
                See(label, N(old) + " · " + detail + " · " + Items17Reason(bag,item,unambiguous && manager.GetItemTemplate(id)==item,before), id);
                return;
            }
            Edit(label, detail, old, 0, limit, old == limit ? old - 1 : old + 1, "itemEffect", delegate {
                if (interruptedBatch!=null || !who.Valid() || !Eligible(hero) || manager == null || bag == null || hero.GetComponent<PCInventory>() != bag
                    || !MonoBehaviourSingleton<ItemManager>.HasInstance()
                    || MonoBehaviourSingleton<ItemManager>.GetInstance() != manager
                    || item == null || manager.GetItemTemplate(id) != item || item.name != id
                    || !MutableTemplate(item) || item.CanStack() != stack || OccupiedElsewhere(item, bag)
                    || (old == 0 && !CanAcquire(bag,item))) return false;
                Stock now = InspectStock(bag, item);
                return !now.Conflict && now.Quantity == old && ReferenceEquals(before.Item, now.Item);
            }, delegate(int target) {
                var receipt=DescribeLine(who,new CatalogEntry { Item=item,ID=id },before.Item,target-old);
                return Items17Guard(receipt,delegate {
                if (target > old)
                {
                    if (!bag.Add(item, target - old)) return null;
                }
                else if (target == 0)
                {
                    if (before.Item == null || !ReferenceEquals(bag.Take(before.Item), before.Item)) return null;
                }
                else
                {
                    if (!stack || before.Item == null || !before.Item.IsStackable()) return null;
                    InventoryItem removed = before.Item.Split(old - target);
                    if (!SameTemplate(removed, item) || removed.Count != old - target) return null;
                }
                Stock after = InspectStock(bag, item);
                return after.Conflict || OccupiedElsewhere(item, bag) ? null : Readback(after.Quantity, target);
                });
            }, id);
        }
    }
}
