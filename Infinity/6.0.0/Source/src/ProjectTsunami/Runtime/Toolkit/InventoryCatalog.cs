// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Character;
using InXile.Combat;
using InXile;
using InXile.Inventory;
using InXile.Merchants;
using UnityEngine;
namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly string[] InvCategories = { "invWeapon","invOffhand","invBody","invCloak","invCharm",
            "invUse","invAmmo","cypher","stack" };
        private const int InvFirstSupply = 5;
        // Preserve the existing nine category numbers. Bonded gear is not a supply.
        private const int InvBonded = -2;
        private static readonly FieldInfo ItemBank = typeof(ItemManager).GetField("items",VendorFields);
        private static readonly FieldInfo NpcWeapon = typeof(Equipment).GetField("defaultWeaponTemplate",VendorFields);
        private static readonly FieldInfo NpcSide = typeof(Equipment).GetField("defaultOffhandTemplate",VendorFields);

        private sealed class CatalogEntry
        {
            internal ItemTemplate Item, Raw;
            internal int Category, Offset;
            internal string Title, ID, Description;
            internal bool Conflict;
        }

        private sealed class InventoryScan
        {
            internal ItemManager Manager;
            internal ItemTemplate[] Bank;
            internal readonly Dictionary<string,CatalogEntry> ByName = new Dictionary<string,CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            internal readonly List<CatalogEntry> Records = new List<CatalogEntry>();
            internal int Next, Invalid, Faults, Aliases;
            internal readonly HashSet<string> Hidden17=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            internal bool Paused, Descriptions;
            internal string Language;
            internal double Worst;
            internal bool Complete { get { return Next == Bank.Length; } }
        }

        private static InventoryScan invScan;
        private static int catalogRank, catalogUnits = 1, catalogGeneration;
        private static bool advancedView, indexDescriptions, specialBatch;
        private static Recipient catalogOwner;
        private static List<Recipient> catalogRoster;
        private static int catalogMode;

        private static readonly Dictionary<InventoryItem,Recipient> createdItems = new Dictionary<InventoryItem,Recipient>();

        private static void RetireReceipt(object sender,EventArgs args)
        {
            var item=sender as InventoryItem;
            if (item!=null && createdItems.Remove(item)) item.OwnerChanged-=RetireReceipt;
        }

        private static string CatalogLanguage()
        {
            return StringTableManager.CurrentLanguage == null ? "" : StringTableManager.CurrentLanguage.Name;
        }

        private static void ResetCatalog()
        {
            UnifiedPanel.StopAdditions();
            ForgetOutfits();
            invScan = null;
            catalogOwner = null;
            catalogRoster = null;
            catalogMode = catalogRank = 0;
            catalogUnits = 1;
            advancedView = specialBatch = indexDescriptions = false;
            if (interruptedBatch!=null && items17InterruptedLines!=null)
                interruptedBatch+=" · Area or party changed. Prior copies cannot be checked here.";
            items17InterruptedLines=null;
            foreach (var item in createdItems.Keys) item.OwnerChanged-=RetireReceipt;
            createdItems.Clear();
            catalogGeneration++;
        }

        private static int CategoryOf(ItemTemplate item)
        {
            if (item is ItemTemplate_BondedArtifact) return InvBonded;
            var use = item as ItemTemplate_Usable;
            if (use != null && item.GetType() == typeof(ItemTemplate_Usable)) return use.isCypher ? 7 : 5;
            if (item.GetType() == typeof(ItemTemplate_Ammo)) return 6;
            if (item.GetType() == typeof(ItemTemplate_Stackable)) return 8;
            var gear = item as ItemTemplate_Equipable;
            if (gear == null) return -1;
            switch (gear.EquipmentSlot)
            {
                case EquipmentSlot.Weapon: return 0;
                case EquipmentSlot.Offhand: return 1;
                case EquipmentSlot.Body: return 2;
                case EquipmentSlot.Cloak: return 3;
                case EquipmentSlot.Ornament: return 4;
                default: return -1;
            }
        }

        private static bool ProtectedDefinition(ItemTemplate item)
        {
            return BlockedDefinition(item,false);
        }

        // Retail player armor and capes carry a character restriction, even though they
        // are normal removable gear. Keep the restriction during every reviewed edit.
        // Merchant cleanup and automatic drops continue to exclude all restricted gear.
        private static bool PlayerApparel(ItemTemplate item)
        {
            var wear=item as ItemTemplate_Wearable;
            if (wear==null || wear.GetType()!=typeof(ItemTemplate_Wearable) || !wear.RestrictToCharacter
                || wear.AllowedCharacter!=PartyMember.LastCastoff || wear.CannotUnequip || wear.value<=0
                || wear.appearancePiece==null || wear.appearancePiece.armorType!=AppearancePiece.ArmorType.Player) return false;
            return wear.EquipmentSlot==EquipmentSlot.Body && wear.appearancePiece.bodyPiece==AppearancePiece.BodyPiece.Body
                || wear.EquipmentSlot==EquipmentSlot.Cloak && wear.appearancePiece.bodyPiece==AppearancePiece.BodyPiece.Cape;
        }

        private static bool AllowedWearer(Recipient who,ItemTemplate item)
        {
            var gear=item as ItemTemplate_Equipable;
            return gear==null || !gear.RestrictToCharacter || PlayerApparel(item) && who!=null
                && who.Companion==Guid.Empty && who.Valid() && PartyMembers.IsCorrectPartyMember(who.Actor,gear.AllowedCharacter);
        }

        private static bool BlockedDefinition(ItemTemplate item,bool forWearer)
        {
            if (item == null || item.questItem || item.Oddity || item.hideItemDataInTooltips
                || item.displayName == null || item.displayName.StringID < 0 || item.value < 0
                || item.sprite == null || CategoryOf(item) < 0 || !MonoBehaviourSingleton<ItemManager>.HasInstance()) return true;
            var manager = MonoBehaviourSingleton<ItemManager>.GetInstance();
            var known = manager.SpecialUniqueItems;
            var weapon = item as ItemTemplate_Weapon;
            if (weapon != null && (weapon.Unarmed || weapon.artPrefab == null
                || weapon.weaponDamages == null || weapon.weaponDamages.Count == 0
                || known != null && (item == known.TransdimensionalScalpel
                    || item == known.TransdimensionalScalpelUpgraded || item == known.OomWeapon))) return true;
            var shield = item as ItemTemplate_Offhand;
            if (shield != null && shield.artPrefab == null) return true;
            var gear = item as ItemTemplate_Equipable;
            if (gear != null)
            {
                Type t = item.GetType();
                if (gear.CannotUnequip || gear.RestrictToCharacter && (!forWearer || !PlayerApparel(item))
                    || (t != typeof(ItemTemplate_Weapon)
                    && t != typeof(ItemTemplate_RangedWeapon) && t != typeof(ItemTemplate_Wearable)
                    && t != typeof(ItemTemplate_Offhand)
                    && !(t == typeof(ItemTemplate_Equipable) && gear.EquipmentSlot == EquipmentSlot.Ornament))) return true;
            }
            var use = item as ItemTemplate_Usable;
            if (use != null && (use.ability == null || (!use.isCypher && !use.IsConsumable))) return true;
            return false;
        }

        private static bool AllowedCatalogItem(ItemTemplate item, bool special)
        {
            if (ProtectedDefinition(item) || item.Artifact != special) return false;
            if (special) return item is ItemTemplate_Equipable && !item.CanStack();
            return MutableTemplate(item) || item.GetType()==typeof(ItemTemplate_Equipable)
                && ((ItemTemplate_Equipable)item).EquipmentSlot==EquipmentSlot.Ornament;
        }

        private static bool ReviewedDefinition(ItemTemplate item,bool special)
        {
            if (item is ItemTemplate_BondedArtifact)
                return special && BondedCandidate(item as ItemTemplate_BondedArtifact);
            return AllowedCatalogItem(item,special) || PlayerApparel(item) && item.Artifact==special
                && !item.CanStack() && !BlockedDefinition(item,true);
        }

        // Only the reviewed, unequipped bag path may create this exact base class.
        // Never offer bonded gear to ordinary edits, auto-loot or sale cleanup.
        private static bool BondedCandidate(ItemTemplate_BondedArtifact item)
        {
            if (item==null || item.GetType()!=typeof(ItemTemplate_BondedArtifact)
                || item.GetInstanceType()!=typeof(ItemInstance_BondedArtifact)
                || item.questItem || item.Oddity || item.hideItemDataInTooltips
                || item.value<=0 || item.displayName==null || item.displayName.StringID<0
                || item.sprite==null || item.CanStack() || item.RestrictToCharacter || item.CannotUnequip
                || item.EquipmentSlot!=EquipmentSlot.Bonded1 && item.EquipmentSlot!=EquipmentSlot.Bonded2
                || item.negativeFettles==null || item.negativeFettles.Count>32) return false;
            foreach (var effect in item.negativeFettles) if (effect==null) return false;
            return MonoBehaviourSingleton<ItemManager>.HasInstance();
        }

        private static bool SpecialDefinition(ItemTemplate item)
        {
            return item is ItemTemplate_BondedArtifact || item.Artifact;
        }

        private static bool EquipmentGroup(int category)
        {
            return category==InvBonded || category>=0 && category<InvFirstSupply;
        }

        private string GearTier(ItemTemplate item)
        {
            if (item is ItemTemplate_BondedArtifact)
                return T("invBonded")+(BondedCandidate((ItemTemplate_BondedArtifact)item) ? "" : " · "+T("itemLock"));
            if (item is ItemTemplate_Equipable && BlockedDefinition(item,true))
                return T("invRestricted")+(item.Artifact ? " · "+T("invArtifact") : "");
            return item.Artifact ? T("invArtifact") : "";
        }

        private static bool BeginInventoryScan()
        {
            if (ItemBank == null || !MonoBehaviourSingleton<ItemManager>.HasInstance()) return false;
            var manager = MonoBehaviourSingleton<ItemManager>.GetInstance();
            var bank = ItemBank.GetValue(manager) as ItemTemplate[];
            if (bank == null || bank.Length > 50000) return false;
            invScan = new InventoryScan { Manager=manager, Bank=bank, Descriptions=indexDescriptions,
                Language=CatalogLanguage() };
            catalogGeneration++;
            return true;
        }

        private static void TickCatalog()
        {
            var index = invScan;
            if (index == null) return;
            if (index.Manager == null || index.Language != CatalogLanguage() || !ReferenceEquals(index.Bank, ItemBank.GetValue(index.Manager)))
            { invScan=null; catalogGeneration++; return; }
            if (index.Paused || index.Complete || CombatState.IsInCombatIncludingStartupAndShutdown()
                || Conditionals.IsInConversation() || Cutscene.CutsceneActive) return;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int n=0;n<12 && !index.Complete && timer.Elapsed.TotalMilliseconds<1.5;++n)
            {
                ItemTemplate raw = index.Bank[index.Next++];
                try
                {
                    if (raw == null) { index.Invalid++; continue; }
                    var item = index.Manager.GetSharedItemTemplate(raw);
                    if (item == null || InventoryPolicy.Key(item.name) == null) { index.Invalid++; continue; }
                    CatalogEntry prior;
                    if (index.ByName.TryGetValue(item.name,out prior))
                    {
                        if (!ReferenceEquals(item,prior.Item)) prior.Conflict=true;
                        index.Aliases++;
                        continue;
                    }
                    if (!Public17(item,true)) { index.Hidden17.Add(item.name);index.Invalid++;continue; }
                    string label = Clean(item.displayName.GetText());
                    if (string.IsNullOrEmpty(label)) { index.Hidden17.Add(item.name);index.Invalid++;continue; }
                    string desc = index.Descriptions && item.description != null ? Clean(item.description.GetText()) : "";
                    if (desc.Length > 1024) desc=desc.Substring(0,1024);
                    var entry = new CatalogEntry { ID=item.name, Item=item, Raw=raw, Offset=index.Next-1, Category=CategoryOf(item),
                        Title=label, Description=desc,Conflict=index.Hidden17.Contains(item.name) };
                    index.ByName.Add(entry.ID,entry);
                    index.Records.Add(entry);
                }
                catch (Exception) { index.Faults++; }
            }
            index.Worst = Math.Max(index.Worst,timer.Elapsed.TotalMilliseconds);
        }

        private static bool UsableEntry(CatalogEntry row, bool special)
        {
            return row != null && row.Item != null && !row.Conflict && (row.Category >= 0 || row.Category==InvBonded)
                && !string.IsNullOrEmpty(row.Title) && row.Title.IndexOf("*Error*",StringComparison.OrdinalIgnoreCase)<0
                && ReviewedDefinition(row.Item,special);
        }

        private string IndexStatus()
        {
            var s = invScan;
            if (s == null) return T("invScanHelp");
            return N(s.Next)+"/"+N(s.Bank.Length)+" · "+T("invIndexed")+" "+N(s.Records.Count)
                +" · "+T("invAlias")+" "+N(s.Aliases)+" · "+T("invSkipped")+" "+N(s.Invalid)
                +" · "+T("failed")+" "+N(s.Faults)+" · "+s.Worst.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" ms";
        }

        private static bool SameMembers(List<Recipient> previous, List<Recipient> active)
        {
            if (previous == null || previous.Count != active.Count) return false;
            for (int i=0;i<active.Count;++i)
                if (previous[i].Actor != active[i].Actor || previous[i].Bag != active[i].Bag
                    || previous[i].Slot != active[i].Slot || previous[i].Companion != active[i].Companion) return false;
            return true;
        }

        private void ChooseRecipients(List<Recipient> available)
        {
            int rev = catalogGeneration;
            for (int i=0;i<available.Count+2;++i)
            {
                int choice=i;
                bool single = choice < available.Count;
                string label = single ? available[i].Title : T(choice == available.Count ? "invShare" : "invEach");
                string detail = single ? T("active")+" · "+T("cypher")+" +"+N(CypherSpace(available[i])) : T("invGroupHelp");
                bool selected = single ? catalogMode == 0 && available[i].Actor == (catalogOwner==null ? hero : catalogOwner.Actor)
                    : catalogMode == i-available.Count+1;
                if (selected) See(T("invRecipient")+" · "+label,detail+" · "+T("enabled"));
                else Edit(T("invRecipient")+" · "+label,detail,0,1,1,1,"invGroupHelp",
                    delegate { return rev == catalogGeneration && SameMembers(available,Recipients()); },
                    delegate(int value) {
                        catalogOwner = single ? available[choice] : null;
                        catalogRoster = available;
                        catalogMode = single ? 0 : choice-available.Count+1;
                        catalogGeneration++;
                        return label;
                    });
            }
        }

        // A live instance in a visible inventory is evidence of presence only.
        // Neither editability, a merchant definition nor an absent source proves story access.
        private string CatalogProvenance(CatalogEntry entry, bool ordinary, bool liveInstance)
        {
            string unknown=T("unknown");
            string yes=T("invAffirmative"), no=T("invNegative");
            return T("invOrdinaryList")+" — "+(ordinary ? yes : no)
                +" · "+T("invQuestFlag")+" — "+(entry.Conflict ? unknown : entry.Item.questItem ? yes : no)
                +" · "+T("invObserved")+" — "+(liveInstance && !entry.Conflict ? yes : unknown)
                +" · "+T("invInaccessible")+" — "+unknown
                +" · "+T("invCutContent")+" — "+unknown;
        }

        private void CatalogDesk()
        {
            if (IsDirectory)
            {
                // Discovery must not start scans, reset recipients or prepare edits.
                if (invScan==null || !invScan.Complete || invScan.Language!=CatalogLanguage()) return;
                foreach (var row in invScan.Records)
                {
                    if (!Public17(row.Item,false) || row.Conflict || !advancedView && !UsableEntry(row,false)) continue;
                    See(row.Title+" · "+row.ID,GearTier(row.Item),row.ID);
                }
                return;
            }
            if (interruptedBatch!=null) { Items17Reconcile();return; }
            foreach (var recipe in BackerPolicy.Outfits)
            {
                if (!String.Equals(query,recipe.Audit,StringComparison.OrdinalIgnoreCase)) continue;
                RecoveryRow(recipe);
                return;
            }
            
            int rev = catalogGeneration;
            var index = invScan;
            Func<bool> current = delegate { return rev == catalogGeneration && invScan == index; };
            Edit(T("invScan"),IndexStatus(),0,1,1,1,"invScanHelp",current,
                delegate(int action) { return BeginInventoryScan() ? IndexStatus() : null; },"invScan");
            if (index != null && !index.Complete)
                Edit(T("invPause"),IndexStatus(),index.Paused ? 1 : 0,0,1,index.Paused ? 0 : 1,"invScanHelp",
                    delegate { return current() && !index.Complete; },
                    delegate(int value) { index.Paused=value==1;catalogGeneration++;return IndexStatus(); });
            Edit(T("invDesc"),T("invScanHelp"),indexDescriptions?1:0,0,1,indexDescriptions?0:1,"invScanHelp",
                current,delegate(int value) { indexDescriptions=value==1; return BeginInventoryScan()?IndexStatus():null; });
            if (index == null || !index.Complete) return;
            List<Recipient> available = Recipients();
            if (available.Count == 0) { See(T("invRecipient"),T("blocked"));return; }
            ChooseRecipients(available);
            See(T("invRecipient"),T("invBagRules"));
            if (!IsDirectory && catalogRoster!=null && !SameMembers(catalogRoster,available))
            {
                catalogMode = 0; catalogOwner = null; catalogRoster = null; catalogGeneration++;
                See(T("cancelled"),T("invRecipient")); return;
            }
            List<Recipient> active = new List<Recipient>();
            foreach (var owner in available)
                if (catalogMode != 0 || owner.Actor == (catalogOwner == null ? hero : catalogOwner.Actor)) active.Add(owner);
            if (active.Count == 0) { See(T("invRecipient"),T("blocked")); return; }
            string scopeName = catalogMode == 0 ? active[0].Title : T(catalogMode == 1 ? "invShare" : "invEach");
            EquipmentRanks(index,current);
            Edit(T("invUnits"),T("invUnitsHelp"),catalogUnits,1,InventoryPolicy.MaxUnits,catalogUnits==1?2:1,
                "invUnitsHelp",current,delegate(int value) { catalogUnits=value;catalogGeneration++;return N(value); });
            Edit(T("invAdvanced"),T("invAdvancedHelp"),advancedView?1:0,0,1,advancedView?0:1,"invAdvancedHelp",
                current,delegate(int value) { advancedView=value==1; specialBatch=false; catalogRank=0; catalogGeneration++;return N(value); });
            if (advancedView)
                Edit(T("invArtifact"),T("invAdvancedHelp"),specialBatch?1:0,0,1,specialBatch?0:1,"invAdvancedHelp",current,
                    delegate(int value) { specialBatch=value==1;catalogRank=0;catalogGeneration++;return N(value); });
            if (!specialBatch || active.Count == 1 && catalogMode==0)
            {
                if (specialBatch)
                {
                    string bonded=scopeName+" · "+T("invBonded");
                    if (Match(T("invAdd"),bonded) || query=="invAdd")
                        CategoryBatch(active,InvBonded,false,bonded);
                }
                for (int category=0;category<InvCategories.Length;++category)
                {
                    if (specialBatch && category >= InvFirstSupply) continue;
                    string group=T(InvCategories[category]);
                    string text=scopeName+" · "+group;
                    if (Match(T("invAdd"),text) || query=="invAdd") CategoryBatch(active,category,false,text);
                    if (!specialBatch && (Match(T("invRemove"),text) || query=="invRemove")) CategoryBatch(active,category,true,text);
                }
            }
            bool inspect=query.Length!=0 && query!="invAdd" && query!="invRemove";
            var owners = inspect ? VisibleEquipment() : null;
            var observed = inspect ? Sources() : null;
            // Snapshot real stock before adding possible vendor definitions. Only for a filtered view.
            var liveInstances = inspect && advancedView ? new HashSet<ItemTemplate>(observed.Keys) : null;
            if (inspect && advancedView) MerchantDefinitions(index,observed);
            foreach (CatalogEntry entry in index.Records)
            {
                if (entry.Item==null) { incomplete=true;continue; }
                bool exact = string.Equals(entry.ID,query,StringComparison.OrdinalIgnoreCase);
                if (!exact && results.Count>=Limit) { overflow=true; continue; }
                int match=index.Descriptions && query.Length!=0?entry.Description.IndexOf(query,StringComparison.OrdinalIgnoreCase):-1;
                string supplier;
                if (owners==null || !owners.TryGetValue(entry.Item,out supplier)) supplier="";
                List<string> origin;
                string source=observed!=null && observed.TryGetValue(entry.Item,out origin)?string.Join(", ",origin.ToArray()):"";
                string tier=GearTier(entry.Item);
                if (!exact && match<0 && !Match(entry.Title,entry.ID) && !Match(supplier,source) && !Match(tier,"")) continue;
                bool confirmed17=liveInstances!=null?liveInstances.Contains(entry.Item):source.Length>0;
                if (!Public17(entry.Item,confirmed17 || supplier.Length>0) || !advancedView && !exact && !UsableEntry(entry,false)) continue;
                if (!entry.Conflict && index.Manager.GetItemTemplate(entry.ID)==entry.Item) items17Ids.Add(entry.ID);
                string label = (entry.Title.Length==0?T("unknown"):entry.Title)+" · "+entry.ID;
                string detail = T(entry.Category>=0?InvCategories[entry.Category]:entry.Category==InvBonded?"gear":"unknown")+" · "+T("invRank")+" "+N(entry.Item.Rank);
                if (match>=0)
                {
                    int start=Math.Max(0,match-24);
                    detail+=" · "+entry.Description.Substring(start,Math.Min(130,entry.Description.Length-start));
                }
                if (entry.Item.questItem) detail += " · "+T("questItem");
                if (tier.Length>0) detail += " · "+tier;
                if (entry.Category==InvBonded) detail += " · "+T("invBondedHelp");
                if (PlayerApparel(entry.Item)) detail += " · "+PartyMembers.GetCompanionDisplayName(PartyMember.LastCastoff);
                foreach (var recipe in BackerPolicy.Outfits)
                    if (entry.ID==recipe.Id)
                        detail+=" · "+recipe.Audit+" · Local definition · "+(supplier.Length>0 || confirmed17 || active.Exists(delegate(Recipient member){return member.Bag.HasItem(entry.Item);})?"Observed locally":"Presence unknown")+
                            " · Use Digital Rewards to inspect receipt recovery and optional additions separately.";
                if (entry.Conflict) detail += " · "+T("invAlias")+" · "+T("itemLock");
                if (observed!=null) detail+=" · "+(source.Length==0?T("unknown"):source);
                if (supplier.Length>0) detail+=" · "+supplier;
                if (advancedView) detail += " · "+T("invOrigin");
                if (advancedView)
                    detail+=" · "+CatalogProvenance(entry,UsableEntry(entry,false),
                        liveInstances!=null && liveInstances.Contains(entry.Item));
                if (active.Count==1 && !SpecialDefinition(entry.Item) && UsableEntry(entry,false))
                    PersonalRow(active[0],entry,label,detail);
                else if (active.Count==1 && catalogMode==0 && advancedView && UsableEntry(entry,true))
                    SpecialRow(active[0],entry,label,detail);
                else if (exact || Match(label,detail) || index.Descriptions) Add(new NativeRow(label,detail+" · "+T("readOnly")),exact,entry.ID);
            }
        }

        private void EquipmentRanks(InventoryScan index,Func<bool> current)
        {
            var present=new bool[11];
            foreach (var entry in index.Records)
                if (EquipmentGroup(entry.Category) && UsableEntry(entry,specialBatch))
                    present[entry.Item.Rank]=true;
            string ranks="";
            for(int i=0;i<present.Length;++i) if (present[i]) ranks+=" "+N(i);
            if (ranks.Length==0) { See(T("invRank"),T("empty"));return; }
            for(int choice=0;choice<=present.Length;choice++)
            {
                if (choice>0 && !present[choice-1]) continue;
                int rank=choice;
                string title=T("invRank")+" · "+Items17Policy.Rank(rank);
                if (rank==catalogRank) { See(title,T("active"));continue; }
                Edit(title,"Equipment batches · "+Items17Policy.Rank(catalogRank)+" → "+Items17Policy.Rank(rank),
                    0,1,1,1,"invRankHelp",current,
                    delegate(int value) { catalogRank=rank;catalogGeneration++;return title; });
            }
        }

        private void MerchantDefinitions(InventoryScan index,Dictionary<ItemTemplate,List<string>> sources)
        {
            if (VendorStock==null) return;
            foreach (Merchant vendor in UnityEngine.Object.FindObjectsOfType<Merchant>())
            {
                if (VisibleVendorOwner(vendor)==null) continue;
                try
                {
                    var seen=new HashSet<DropSet>();
                    var pending=new Queue<DropSet>();
                    pending.Enqueue(VendorStock.GetValue(vendor) as DropSet);
                    string label=T("merchant")+" · "+Clean(vendor.MerchantName);
                    string stockLabel="Confirmed shelf · "+Clean(vendor.MerchantName)+" · "+Clean(GUIUtils.GetSceneDisplayName(scene.name))+" · "+items17Time;
                    string source=label+" · "+T("invPossibleStock")+" · "+Clean(GUIUtils.GetSceneDisplayName(scene.name))+" · "+items17Time;
                    while (pending.Count!=0 && seen.Count<64)
                    {
                        DropSet pool=pending.Dequeue();
                        if (pool==null || !seen.Add(pool)) continue;
                        if (pool.children!=null && pool.children.Count<=64)
                            foreach (var nested in pool.children) pending.Enqueue(nested);
                        if (pool.drops==null || pool.drops.Count>128) continue;
                        foreach (Drop group in pool.drops)
                        {
                            if (group==null || group.dropItems==null || group.dropItems.Count>32) continue;
                            foreach (DropItem pick in group.dropItems)
                            {
                                if (pick==null || pick.itemTemplate==null || pick.max<1 || pick.percent<=0) continue;
                                CatalogEntry entry;
                                if (!index.ByName.TryGetValue(pick.itemTemplate.name,out entry) || entry.Conflict
                                    || entry.Item==null || entry.Item!=index.Manager.GetSharedItemTemplate(pick.itemTemplate)) continue;
                                List<string> observed;
                                if (!sources.TryGetValue(entry.Item,out observed))
                                    sources.Add(entry.Item,observed=new List<string>());
                                // Preserve the exact observed source. A vendor definition alone never proves stock.
                                if (observed.Count<5 && !observed.Contains(stockLabel) && !observed.Contains(source))
                                    observed.Add(source);
                            }
                        }
                    }
                    if (pending.Count!=0) incomplete=true;
                }
                catch (Exception) { incomplete=true; }
            }
        }

        private Dictionary<ItemTemplate,string> VisibleEquipment()
        {
            var found = new Dictionary<ItemTemplate,string>();
            foreach (NPC npc in UnityEngine.Object.FindObjectsOfType<NPC>())
            {
                if (npc==null || npc.IsDead() || npc.gameObject.scene!=scene || !npc.IsFogVisible
                    || npc.IsHidden() || !npc.gameObject.activeInHierarchy) continue;
                var equipment=npc.GetComponent<Equipment>();
                if (equipment==null) continue;
                foreach (FieldInfo member in new[]{NpcWeapon,NpcSide})
                {
                    ItemTemplate raw=member==null?null:member.GetValue(equipment) as ItemTemplate;
                    if (raw==null) continue;
                    ItemTemplate gear=invScan.Manager.GetSharedItemTemplate(raw);
                    if (gear!=null) found[gear]=T("gear")+" · "+Clean(npc.Name());
                }
            }
            return found;
        }
    }
}
