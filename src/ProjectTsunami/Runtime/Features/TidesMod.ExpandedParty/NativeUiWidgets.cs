using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    // Each state belongs to a runtime UI instance reached through a native callback.
    // Nothing in this class mutates Resources.FindObjectsOfTypeAll templates.
    internal static class NativeUiWidgets
    {
        private sealed class State
        {
            internal Component Owner;
            internal readonly List<GameObject> Created = new List<GameObject>();
            internal readonly List<Action> Restore = new List<Action>();
            internal Transform Staging;
            internal bool Complete;
        }
        private sealed class IndexedEvent
        {
            internal UnityEventBase Event;
            internal bool Button;
            internal EventTriggerType TriggerType;
        }

        private static readonly Dictionary<int, State> states = new Dictionary<int, State>();
        private static readonly BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo persistentCalls = typeof(UnityEventBase).GetField("m_PersistentCalls", flags);
        private static readonly MethodInfo dirtyCalls = typeof(UnityEventBase).GetMethod("DirtyPersistentCalls", flags);

        internal static void VerifyMetadata()
        {
            NeedField(typeof(PortraitPanelElement), "partyMemberDisplays", typeof(PortraitWidget[]));
            NeedField(typeof(PortraitPanelElement), "partyMemberItemDropHitBoxes", typeof(InventoryPortraitItemDropAccepter[]));
            NeedField(typeof(EffortUsageWindow), "characterSelectors", typeof(RectTransform[]));
            NeedField(typeof(EffortUsageWindow), "characterPortraits", typeof(Image[]));
            NeedField(typeof(EffortUsageWindow), "allowedPerformers", typeof(List<Game.Character.PC>));
            NeedField(typeof(MoveItemWindow), "pcButtons", typeof(MaskedPCButton[]));
            NeedField(typeof(MoveItemWindow), "pcButtonSelectables", typeof(Selectable[]));
            NeedField(typeof(TradeWindow), "portraitWidgets", typeof(PortraitWidget[]));
            NeedField(typeof(LootWindow), "PCButtons", typeof(MaskedPCButton[]));
            NeedField(typeof(LootWindow), "selectedPartyMemberInventory", typeof(InXile.Inventory.ISlottedInventory));
            NeedField(typeof(LootWindow), "lootInventory", typeof(InXile.Inventory.ISlottedInventory));
            NeedField(typeof(LootWindow), "selectedPCIndex", typeof(int));
            NeedField(typeof(SaveGameEntry), "companionPortraitSprites", typeof(Image[]));
            NeedField(typeof(SaveGameEntry), "companionPortraitContainers", typeof(GameObject[]));
            if (persistentCalls == null || dirtyCalls == null)
                throw new MissingMemberException("Unity 5.4 persistent UnityEvent metadata unavailable.");
            Type group = typeof(UnityEventBase).Assembly.GetType("UnityEngine.Events.PersistentCallGroup", true);
            Type call = typeof(UnityEventBase).Assembly.GetType("UnityEngine.Events.PersistentCall", true);
            Type arguments = typeof(UnityEventBase).Assembly.GetType("UnityEngine.Events.ArgumentCache", true);
            NeedField(group, "m_Calls", null);
            NeedField(call, "m_Target", typeof(UnityEngine.Object));
            NeedField(call, "m_MethodName", typeof(string));
            NeedField(call, "m_Mode", null);
            NeedField(call, "m_CallState", null);
            NeedField(call, "m_Arguments", arguments);
            NeedField(arguments, "m_IntArgument", typeof(int));
        }

        internal static FieldInfo NeedField(Type owner, string name, Type fieldType)
        {
            FieldInfo field = null;
            for (Type type = owner; type != null && field == null; type = type.BaseType)
                field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
            if (field == null || (fieldType != null && field.FieldType != fieldType))
                throw new MissingFieldException(owner.FullName, name);
            return field;
        }

        internal static int PerformerCount(EffortUsageWindow owner)
        {
            List<Game.Character.PC> performers = Read<List<Game.Character.PC>>(owner, "allowedPerformers");
            if (performers == null) throw new InvalidOperationException("Allowed performer list is unavailable.");
            return performers.Count;
        }

        private static T Read<T>(object owner, string name)
        {
            return (T)NeedField(owner.GetType(), name, typeof(T)).GetValue(owner);
        }

        private static void Store(State state, string name, object original, object replacement)
        {
            FieldInfo field = NeedField(state.Owner.GetType(), name, original.GetType());
            field.SetValue(state.Owner, replacement);
            state.Restore.Add(delegate { if (state.Owner != null) field.SetValue(state.Owner, original); });
        }

        private static State Begin(Component owner)
        {
            if (!NativeUi.IsRuntimeUi(owner)) throw new InvalidOperationException("Expected runtime UI under the camera-backed inXile.UI root.");
            State existing;
            if (states.TryGetValue(owner.GetInstanceID(), out existing))
            {
                if (!existing.Complete) throw new InvalidOperationException("Incomplete previous UI extension.");
                return existing;
            }
            State state = new State();
            state.Owner = owner;
            states.Add(owner.GetInstanceID(), state);
            return state;
        }

        internal static void EnsurePanel(PortraitPanelElement owner)
        {
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                PortraitWidget[] oldDisplays = Read<PortraitWidget[]>(owner, "partyMemberDisplays");
                InventoryPortraitItemDropAccepter[] oldDrops = Read<InventoryPortraitItemDropAccepter[]>(owner, "partyMemberItemDropHitBoxes");
                ValidatePanel(owner, oldDisplays, oldDrops);
                PortraitWidget[] displays = new PortraitWidget[NativeUi.Capacity];
                InventoryPortraitItemDropAccepter[] drops = new InventoryPortraitItemDropAccepter[NativeUi.Capacity];
                Array.Copy(oldDisplays, displays, oldDisplays.Length);
                Array.Copy(oldDrops, drops, oldDrops.Length);
                for (int i = oldDisplays.Length; i < displays.Length; i++)
                {
                    GameObject unit = CloneBoundUnit(state, oldDisplays[0].gameObject, owner, "PortraitClick", i);
                    displays[i] = unit.GetComponent<PortraitWidget>();
                    drops[i] = unit.GetComponent<InventoryPortraitItemDropAccepter>();
                    if (displays[i] == null || drops[i] == null) throw new InvalidOperationException("Mini Portrait clone lost native display/drop components.");
                }
                Store(state, "partyMemberDisplays", oldDisplays, displays);
                Store(state, "partyMemberItemDropHitBoxes", oldDrops, drops);
                NativeUiLayout.PrepareSharedStrip(owner, displays, state.Restore);
                state.Complete = true;
                NativeUi.Info("UI_PANEL_EXTENDED instance=" + owner.GetInstanceID() + " displays=" + displays.Length + " drops=" + drops.Length + " callback=PortraitClick compressedPartyIndex=true");
            }
            catch { Rollback(state); throw; }
        }

        internal static void EnsureEffort(EffortUsageWindow owner)
        {
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                RectTransform[] oldSelectors = Read<RectTransform[]>(owner, "characterSelectors");
                Image[] oldImages = Read<Image[]>(owner, "characterPortraits");
                ValidateEffort(owner, oldSelectors, oldImages);
                RectTransform[] selectors = new RectTransform[NativeUi.Capacity];
                Image[] images = new Image[NativeUi.Capacity];
                Array.Copy(oldSelectors, selectors, oldSelectors.Length);
                Array.Copy(oldImages, images, oldImages.Length);
                string imagePath = RelativePath(oldSelectors[0], oldImages[0].transform);
                for (int i = oldSelectors.Length; i < selectors.Length; i++)
                {
                    GameObject unit = CloneBoundUnit(state, oldSelectors[0].gameObject, owner, "OnPortraitClicked", i);
                    selectors[i] = (RectTransform)unit.transform;
                    // Preserve the native Previous, selectors, Next controller
                    // sequence; appending would place a new selector after Next.
                    unit.transform.SetSiblingIndex(oldSelectors[oldSelectors.Length - 1].GetSiblingIndex() + i - oldSelectors.Length + 1);
                    images[i] = FindChild(unit.transform, imagePath).GetComponent<Image>();
                    if (images[i] == null) throw new InvalidOperationException("Effort clone lost native portrait Image.");
                }
                Store(state, "characterSelectors", oldSelectors, selectors);
                Store(state, "characterPortraits", oldImages, images);
                NativeExtendedSelectors.PrepareButtons(owner, selectors, state.Restore, true);
                state.Complete = true;
                NativeUi.Info("UI_EFFORT_EXTENDED instance=" + owner.GetInstanceID() + " selectors=" + selectors.Length + " images=" + images.Length + " callback=OnPortraitClicked allowedPerformerIndex=true");
            }
            catch { Rollback(state); throw; }
        }

        internal static void EnsureRecipients(MoveItemWindow owner)
        {
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                MaskedPCButton[] oldButtons = Read<MaskedPCButton[]>(owner, "pcButtons");
                if (oldButtons == null || oldButtons.Length != 4) throw new InvalidOperationException("Expected four native recipient buttons.");
                ValidateBindings(owner, Components(oldButtons), "OnCharacterClicked");
                MaskedPCButton[] buttons = new MaskedPCButton[NativeUi.Capacity];
                Array.Copy(oldButtons, buttons, oldButtons.Length);
                for (int i = oldButtons.Length; i < buttons.Length; i++)
                    buttons[i] = CloneBoundUnit(state, oldButtons[0].gameObject, owner, "OnCharacterClicked", i).GetComponent<MaskedPCButton>();
                Selectable[] oldSelectables = Read<Selectable[]>(owner, "pcButtonSelectables");
                if (oldSelectables == null) throw new InvalidOperationException("MoveItem native Awake has not initialized recipient Selectables.");
                Selectable[] selectables = new Selectable[buttons.Length];
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i] == null) throw new InvalidOperationException("Recipient clone lost native MaskedPCButton.");
                    selectables[i] = buttons[i].GetComponent<Selectable>();
                    if (selectables[i] == null) throw new InvalidOperationException("Recipient has no native Selectable.");
                }
                Store(state, "pcButtons", oldButtons, buttons);
                Store(state, "pcButtonSelectables", oldSelectables, selectables);
                NativeRecipientGrid.Prepare(owner, buttons, state.Restore);
                state.Complete = true;
                NativeUi.Info("UI_RECIPIENTS_EXTENDED instance=" + owner.GetInstanceID() + " buttons=" + buttons.Length + " selectables=" + selectables.Length + " callback=OnCharacterClicked actualPartySlot=true");
            }
            catch { Rollback(state); throw; }
        }

        internal static void EnsureSaveRow(SaveGameEntry owner)
        {
            Image[] oldImages = Read<Image[]>(owner, "companionPortraitSprites");
            GameObject[] oldContainers = Read<GameObject[]>(owner, "companionPortraitContainers");
            // The native New Save Entry intentionally has empty arrays.
            if (oldImages != null && oldContainers != null && oldImages.Length == 0 && oldContainers.Length == 0) return;
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                ValidateSaveRow(oldImages, oldContainers);
                Image[] images = new Image[NativeUi.Capacity - 1];
                GameObject[] containers = new GameObject[images.Length];
                Array.Copy(oldImages, images, oldImages.Length);
                Array.Copy(oldContainers, containers, oldContainers.Length);
                string imagePath = RelativePath(oldContainers[0].transform, oldImages[0].transform);
                RectTransform original = oldContainers[0].transform as RectTransform;
                for (int i = oldImages.Length; i < images.Length; i++)
                {
                    GameObject unit = CloneInactive(state, oldContainers[0]);
                    unit.name = "TidesMod Companion Portrait " + (i + 1);
                    unit.transform.SetParent(oldContainers[0].transform.parent, false);
                    containers[i] = unit;
                    images[i] = FindChild(unit.transform, imagePath).GetComponent<Image>();
                    if (images[i] == null) throw new InvalidOperationException("Save-row clone lost Image.");
                    RectTransform rect = unit.transform as RectTransform;
                    if (rect == null || original == null) throw new InvalidOperationException("Expected save portrait RectTransform.");
                    // Preserve native size while placing the extra portraits in a second row.
                    // Parent/row reservation is handled by NativeUiLayout, not arbitrary image scaling.
                }
                Store(state, "companionPortraitSprites", oldImages, images);
                Store(state, "companionPortraitContainers", oldContainers, containers);
                NativeUiLayout.ReserveSavePortraitRows(owner, containers, state.Restore);
                state.Complete = true;
                NativeUi.Info("UI_SAVE_ROW_EXTENDED instance=" + owner.GetInstanceID() + " companionSlots=" + images.Length + " playerSeparate=true");
            }
            catch { Rollback(state); throw; }
        }

        internal static void EnsureTrade(TradeWindow owner)
        {
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                PortraitWidget[] original = Read<PortraitWidget[]>(owner, "portraitWidgets");
                ValidateTrade(owner, original);
                PortraitWidget[] portraits = new PortraitWidget[NativeUi.Capacity];
                Array.Copy(original, portraits, original.Length);
                for (int i = original.Length; i < portraits.Length; i++)
                {
                    GameObject unit = CloneBoundUnit(state, original[0].gameObject, owner, "OnPortraitClicked", i);
                    portraits[i] = unit.GetComponent<PortraitWidget>();
                    if (portraits[i] == null || unit.GetComponent<InventoryPortraitItemDropAccepter>() == null)
                        throw new InvalidOperationException("Merchant clone lost native portrait/drop components.");
                }
                Store(state, "portraitWidgets", original, portraits);
                NativeExtendedSelectors.PrepareTrade(owner, portraits, state.Restore);
                // Native SetPartyMemberPortraits assigns each current PCInventory
                // and merchant-specific OnItemDroppedOnPortrait callback itself.
                state.Complete = true;
                NativeUi.Info("UI_TRADE_EXTENDED instance=" + owner.GetInstanceID() + " portraits=" + portraits.Length + " callback=OnPortraitClicked livingPartyIndex=true merchantQualification=false");
            }
            catch { Rollback(state); throw; }
        }

        internal static void EnsureLoot(LootWindow owner)
        {
            State state = Begin(owner);
            if (state.Complete) return;
            try
            {
                MaskedPCButton[] original = Read<MaskedPCButton[]>(owner, "PCButtons");
                ValidateLoot(owner, original);
                MaskedPCButton[] buttons = new MaskedPCButton[NativeUi.Capacity];
                Array.Copy(original, buttons, original.Length);
                for (int i = original.Length; i < buttons.Length; i++)
                    buttons[i] = CloneBoundUnit(state, original[0].gameObject, owner, "ClickPCButton", i).GetComponent<MaskedPCButton>();
                RectTransform[] cells = new RectTransform[buttons.Length];
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i] == null) throw new InvalidOperationException("Loot clone lost its native MaskedPCButton.");
                    cells[i] = (RectTransform)buttons[i].transform;
                }
                Store(state, "PCButtons", original, buttons);
                NativeExtendedSelectors.PrepareButtons(owner, cells, state.Restore, false);
                state.Complete = true;
                NativeUi.Info("UI_LOOT_EXTENDED instance=" + owner.GetInstanceID() + " buttons=" + buttons.Length
                    + " callback=ClickPCButton actualPartySlot=true nativeCombatEligibilityPreserved=true");
            }
            catch { Rollback(state); throw; }
        }

        internal static bool PreflightLoadedTemplates(out string reason)
        {
            try
            {
                bool panel = false, effort = false, recipient = false, save = false, trade = false, loot = false;
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(PortraitPanelElement)))
                {
                    PortraitPanelElement owner = item as PortraitPanelElement;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    ValidatePanel(owner, Read<PortraitWidget[]>(owner, "partyMemberDisplays"), Read<InventoryPortraitItemDropAccepter[]>(owner, "partyMemberItemDropHitBoxes"));
                    panel = true; break;
                }
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(EffortUsageWindow)))
                {
                    EffortUsageWindow owner = item as EffortUsageWindow;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    ValidateEffort(owner, Read<RectTransform[]>(owner, "characterSelectors"), Read<Image[]>(owner, "characterPortraits"));
                    effort = true; break;
                }
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(MoveItemWindow)))
                {
                    MoveItemWindow owner = item as MoveItemWindow;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    MaskedPCButton[] buttons = Read<MaskedPCButton[]>(owner, "pcButtons");
                    if (buttons == null || buttons.Length != 4) throw new InvalidOperationException("Expected four recipient template buttons.");
                    ValidateBindings(owner, Components(buttons), "OnCharacterClicked");
                    recipient = true; break;
                }
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(SaveGameEntry)))
                {
                    SaveGameEntry owner = item as SaveGameEntry;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    Image[] images = Read<Image[]>(owner, "companionPortraitSprites");
                    if (images == null || images.Length == 0) continue;
                    ValidateSaveRow(images, Read<GameObject[]>(owner, "companionPortraitContainers"));
                    save = true; break;
                }
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(TradeWindow)))
                {
                    TradeWindow owner = item as TradeWindow;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    ValidateTrade(owner, Read<PortraitWidget[]>(owner, "portraitWidgets"));
                    trade = true; break;
                }
                foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(typeof(LootWindow)))
                {
                    LootWindow owner = item as LootWindow;
                    if (owner == null || NativeUi.IsRuntimeUi(owner)) continue;
                    ValidateLoot(owner, Read<MaskedPCButton[]>(owner, "PCButtons"));
                    loot = true; break;
                }
                bool scrollbar = NativeUiLayout.SharedScrollbarAvailable;
                reason = "panel=" + panel + " effort=" + effort + " recipient=" + recipient + " save=" + save + " trade=" + trade + " loot=" + loot + " scrollbarStyle=" + scrollbar;
                return panel && effort && recipient && save && trade && loot && scrollbar;
            }
            catch (Exception error) { reason = error.GetType().Name + ":" + error.Message; return false; }
        }

        private static void ValidatePanel(PortraitPanelElement owner, PortraitWidget[] displays, InventoryPortraitItemDropAccepter[] drops)
        {
            if (displays == null || drops == null || displays.Length != 4 || drops.Length != 4)
                throw new InvalidOperationException("Expected paired native shared portrait arrays of four.");
            for (int i = 0; i < displays.Length; i++)
                if (displays[i] == null || drops[i] == null || displays[i].gameObject != drops[i].gameObject)
                    throw new InvalidOperationException("Shared portrait/drop references do not point to the same native unit.");
            ValidateBindings(owner, Components(displays), "PortraitClick");
        }

        private static void ValidateEffort(EffortUsageWindow owner, RectTransform[] selectors, Image[] images)
        {
            if (selectors == null || images == null || selectors.Length != 4 || images.Length != 4)
                throw new InvalidOperationException("Expected paired effort arrays of four.");
            for (int i = 0; i < selectors.Length; i++)
            {
                if (selectors[i] == null || images[i] == null) throw new InvalidOperationException("Null effort selector/Image.");
                RelativePath(selectors[i], images[i].transform);
            }
            ValidateBindings(owner, Components(selectors), "OnPortraitClicked");
            NativeUiLayout.ValidateEffortProfile(owner, selectors);
        }

        private static void ValidateSaveRow(Image[] images, GameObject[] containers)
        {
            if (images == null || containers == null || images.Length != 3 || containers.Length != 3)
                throw new InvalidOperationException("Expected three native companion save portraits/containers.");
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null || containers[i] == null) throw new InvalidOperationException("Null save portrait/container.");
                RelativePath(containers[i].transform, images[i].transform);
            }
        }

        private static void ValidateTrade(TradeWindow owner, PortraitWidget[] portraits)
        {
            if (portraits == null || portraits.Length != 4)
                throw new InvalidOperationException("Expected four native merchant portraits; actual merchant template capacity requires measurement.");
            for (int i = 0; i < portraits.Length; i++)
                if (portraits[i] == null || portraits[i].GetComponent<InventoryPortraitItemDropAccepter>() == null)
                    throw new InvalidOperationException("Merchant portrait has no paired native drop accepter.");
            ValidateBindings(owner, Components(portraits), "OnPortraitClicked");
        }

        private static void ValidateLoot(LootWindow owner, MaskedPCButton[] buttons)
        {
            if (buttons == null || buttons.Length != 4)
                throw new InvalidOperationException("Expected four shipped native loot buttons.");
            ValidateBindings(owner, Components(buttons), "ClickPCButton");
        }

        private static Component[] Components<T>(T[] source) where T : Component
        {
            Component[] result = new Component[source.Length];
            for (int i = 0; i < source.Length; i++) result[i] = source[i];
            return result;
        }

        private static void ValidateBindings(Component owner, Component[] units, string method)
        {
            if (units.Length == 0) throw new InvalidOperationException("No native units.");
            Transform parent = units[0] == null ? null : units[0].transform.parent;
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] == null || units[i].transform.parent != parent) throw new InvalidOperationException("Native units have inconsistent parents.");
                if (ReindexBindings(units[i].gameObject, owner, method, i, false) != ExpectedBindings(owner, method))
                    throw new InvalidOperationException("Unexpected native indexed " + method + " callback shape on slot " + i + ".");
            }
        }

        private static GameObject CloneBoundUnit(State state, GameObject source, Component owner, string method, int index)
        {
            GameObject unit = CloneInactive(state, source);
            unit.name = "TidesMod " + source.name + " slot " + index;
            unit.transform.SetParent(source.transform.parent, false);
            if (ReindexBindings(unit, owner, method, index, true) != ExpectedBindings(owner, method))
                throw new InvalidOperationException("Clone callback could not be rebound uniquely.");
            return unit;
        }

        private static GameObject CloneInactive(State state, GameObject source)
        {
            if (state.Staging == null)
            {
                GameObject staging = new GameObject("TidesMod Inactive UI Staging");
                staging.SetActive(false);
                staging.transform.SetParent(state.Owner.transform, false);
                state.Created.Add(staging);
                state.Staging = staging.transform;
            }
            // Unity 5.4 supports this non-generic parent overload. Parenting is
            // part of instantiation, so an active source never enables a root clone
            // with stale target/index data before we can deactivate and rebind it.
            GameObject unit = (GameObject)UnityEngine.Object.Instantiate(source, state.Staging, false);
            state.Created.Add(unit);
            unit.SetActive(false);
            return unit;
        }

        private static int ReindexBindings(GameObject unit, Component owner, string method, int index, bool write)
        {
            List<IndexedEvent> events = new List<IndexedEvent>();
            foreach (Button button in unit.GetComponentsInChildren<Button>(true))
                events.Add(new IndexedEvent { Event = button.onClick, Button = true });
            foreach (EventTrigger trigger in unit.GetComponentsInChildren<EventTrigger>(true))
            {
                // Reading the serialized field avoids EventTrigger.triggers allocating a new list during preflight.
                FieldInfo field = trigger.GetType().GetField("m_Delegates", flags);
                if (field == null) throw new MissingFieldException("EventTrigger.m_Delegates");
                IList entries = field.GetValue(trigger) as IList;
                if (entries != null) foreach (EventTrigger.Entry entry in entries)
                    if (entry != null && entry.callback != null)
                        events.Add(new IndexedEvent { Event = entry.callback, TriggerType = entry.eventID });
            }
            int matched = 0, primary = 0, selection = 0;
            foreach (IndexedEvent indexedEvent in events)
            {
                UnityEventBase unityEvent = indexedEvent.Event;
                object group = persistentCalls.GetValue(unityEvent);
                if (group == null) continue;
                IList calls = NeedField(group.GetType(), "m_Calls", null).GetValue(group) as IList;
                if (calls == null) continue;
                foreach (object call in calls)
                {
                    UnityEngine.Object target = (UnityEngine.Object)NeedField(call.GetType(), "m_Target", typeof(UnityEngine.Object)).GetValue(call);
                    string callMethod = (string)NeedField(call.GetType(), "m_MethodName", typeof(string)).GetValue(call);
                    if (target != owner) continue;
                    object mode = NeedField(call.GetType(), "m_Mode", null).GetValue(call);
                    object callState = NeedField(call.GetType(), "m_CallState", null).GetValue(call);
                    bool primaryCall = indexedEvent.Button && callMethod == method;
                    bool selectionCall = !indexedEvent.Button && indexedEvent.TriggerType == EventTriggerType.Select
                        && owner is MoveItemWindow && method == "OnCharacterClicked" && callMethod == "SelectCharacter";
                    if ((!primaryCall && !selectionCall) || mode == null || mode.ToString() != "Int")
                        throw new InvalidOperationException("Unreviewed callback to native owner: " + callMethod + " mode=" + mode);
                    if (callState == null || callState.ToString() == "Off")
                        throw new InvalidOperationException("Native indexed callback is disabled: " + callMethod);
                    object arguments = NeedField(call.GetType(), "m_Arguments", null).GetValue(call);
                    if (arguments == null) throw new InvalidOperationException("Missing callback ArgumentCache.");
                    FieldInfo intArgument = NeedField(arguments.GetType(), "m_IntArgument", typeof(int));
                    if (write) intArgument.SetValue(arguments, index);
                    else if ((int)intArgument.GetValue(arguments) != index) throw new InvalidOperationException("Native indexed callback does not match array slot.");
                    matched++;
                    if (primaryCall) primary++;
                    if (selectionCall) selection++;
                }
                if (write) dirtyCalls.Invoke(unityEvent, null);
            }
            int expectedSelection = ExpectedBindings(owner, method) - 1;
            if (primary != 1 || selection != expectedSelection)
                throw new InvalidOperationException("Native indexed event shape differs from measured primary/selection callbacks.");
            return matched;
        }

        private static int ExpectedBindings(Component owner, string method)
        {
            return owner is MoveItemWindow && method == "OnCharacterClicked" ? 2 : 1;
        }

        private static string RelativePath(Transform ancestor, Transform child)
        {
            string path = string.Empty;
            Transform current = child;
            while (current != null && current != ancestor)
            {
                path = current.name + (path.Length == 0 ? string.Empty : "/" + path);
                current = current.parent;
            }
            if (current != ancestor) throw new InvalidOperationException("Native reference is outside cloned UI unit.");
            return path;
        }

        private static Transform FindChild(Transform root, string path)
        {
            Transform result = path.Length == 0 ? root : root.Find(path);
            if (result == null) throw new InvalidOperationException("Missing native clone child: " + path);
            return result;
        }

        private static void Rollback(State state)
        {
            for (int i = state.Restore.Count - 1; i >= 0; i--) state.Restore[i]();
            foreach (GameObject unit in state.Created) if (unit != null) { unit.SetActive(false); UnityEngine.Object.Destroy(unit); }
            if (state.Owner != null) states.Remove(state.Owner.GetInstanceID());
        }

        internal static void Cleanup(bool canRestore)
        {
            if (!canRestore)
            {
                NativeUi.Info("UI_CLEANUP_RESTART_REQUIRED expandedRosterPresent=true runtimeObjectsRetained=true");
                return;
            }
            List<State> copy = new List<State>(states.Values);
            foreach (State state in copy) Rollback(state);
            states.Clear();
        }
    }
}
