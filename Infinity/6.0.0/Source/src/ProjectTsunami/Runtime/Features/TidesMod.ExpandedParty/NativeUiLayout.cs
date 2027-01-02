using System;
using System.Collections.Generic;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    // Profiles retain measured native cells/footprints for capacities five through eight. Readiness
    // authorizes controlled testing; actual frames/input at every capacity
    // require separate qualification records.
    internal static class NativeUiLayout
    {
        private sealed class HudState
        {
            internal PartyElement Owner;
            internal HorizontalLayoutGroup Original;
            internal NativeHudGrid Grid;
            internal bool WasEnabled;
        }
        private static readonly Dictionary<int, HudState> hudStates = new Dictionary<int, HudState>();
        private sealed class StripState
        {
            internal NativePortraitStrip Strip;
            internal Action Restore;
        }
        private static readonly Dictionary<int, StripState> panelStrips = new Dictionary<int, StripState>();
        internal static bool SupportsCapacity(int value) { return value >= 5 && value <= 8; }
        internal static bool RequiredProfilesReady { get { return SupportsCapacity(NativeUi.Capacity); } }

        internal static bool PrepareHud(PartyElement owner, int capacity, out string reason)
        {
            if (owner == null || owner.Portraits == null || capacity < 5 || capacity > 8)
            {
                reason = "runtime HUD/portrait container unavailable";
                return false;
            }
            HudState state;
            if (hudStates.TryGetValue(owner.GetInstanceID(), out state))
            {
                if (state.Grid == null) throw new InvalidOperationException("Owned HUD grid disappeared.");
                state.Grid.MarkDirty();
                reason = "bounded four-column native-size HUD profile prepared; runtime feature qualification pending";
                return true;
            }
            if (owner.PortraitElements.Count == 0)
            {
                reason = "awaiting first native HUD portrait layout";
                return false;
            }
            HorizontalLayoutGroup row = owner.Portraits.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter rowFit = owner.Portraits.GetComponent<ContentSizeFitter>();
            RectTransform parent = owner.Portraits.parent as RectTransform;
            VerticalLayoutGroup stack = parent == null ? null : parent.GetComponent<VerticalLayoutGroup>();
            ContentSizeFitter stackFit = parent == null ? null : parent.GetComponent<ContentSizeFitter>();
            if (parent == null || parent.name != "Portrait Container" || parent.parent != owner.transform
                || row == null || !row.enabled || row.spacing != 0f || row.childAlignment != TextAnchor.LowerLeft
                || row.childForceExpandWidth || row.childForceExpandHeight || !ZeroPadding(row.padding)
                || rowFit == null || !rowFit.enabled || rowFit.horizontalFit != ContentSizeFitter.FitMode.PreferredSize
                || rowFit.verticalFit != ContentSizeFitter.FitMode.Unconstrained
                || stack == null || !stack.enabled || stack.spacing != 0f || stack.childAlignment != TextAnchor.UpperLeft
                || stack.childForceExpandWidth || stack.childForceExpandHeight || !ZeroPadding(stack.padding)
                || stackFit == null || !stackFit.enabled || stackFit.horizontalFit != ContentSizeFitter.FitMode.PreferredSize
                || stackFit.verticalFit != ContentSizeFitter.FitMode.PreferredSize)
                throw new InvalidOperationException("Live HUD layout ownership differs from measured QA3 profile.");
            for (Transform ancestor = owner.Portraits; ancestor != null; ancestor = ancestor.parent)
                if (ancestor.GetComponent<Mask>() != null || ancestor.GetComponent<RectMask2D>() != null)
                    throw new InvalidOperationException("Unreviewed clipping ancestor on HUD.");
            RectTransform first = owner.PortraitElements[0].transform as RectTransform;
            if (first == null || Mathf.Abs(first.rect.width - 600f) > 1f || Mathf.Abs(first.rect.height - 249f) > 1f)
            {
                reason = "waiting for native 600x249 portrait cell to receive layout";
                return false;
            }
            RectTransform frame = owner.transform.Find("Left Frame Container") as RectTransform;
            VerticalLayoutGroup frameLayout = frame == null ? null : frame.GetComponent<VerticalLayoutGroup>();
            if (frame == null || frameLayout == null || frameLayout.childAlignment != TextAnchor.LowerLeft
                || frameLayout.spacing != -48f || owner.AbilityRow == null || owner.ItemRow == null
                || owner.AbilityRow.transform.parent == null || owner.AbilityRow.transform.parent.name != "Toolbar Container"
                || owner.AbilityRow.transform.parent.parent != frame || owner.ItemRow.transform.parent != owner.AbilityRow.transform.parent
                || owner.EndTurnButton == null || owner.EndTurnButton.transform.parent.parent != frame)
                throw new InvalidOperationException("Native toolbar/crisis frame differs from reviewed source profile.");
            state = new HudState();
            state.Owner = owner;
            state.Original = row;
            state.WasEnabled = row.enabled;
            row.enabled = false;
            try
            {
                state.Grid = owner.Portraits.gameObject.AddComponent<NativeHudGrid>();
                state.Grid.Bind(owner, frame, capacity);
                hudStates.Add(owner.GetInstanceID(), state);
            }
            catch
            {
                if (state.Grid != null) { state.Grid.enabled = false; UnityEngine.Object.Destroy(state.Grid); }
                row.enabled = state.WasEnabled;
                throw;
            }
            NativeUi.Info("UI_HUD_LAYOUT_PREPARED instance=" + owner.GetInstanceID() + " cell=600x249 columns=4 nativeInnerLayoutPreserved=true parentVerticalStackPreserved=true leftFrameBase=" + frame.anchoredPosition + " upperRowFrameLift=249 perExtraRow=true visualQualification=false");
            reason = "bounded four-column native-size HUD profile prepared; runtime feature qualification pending";
            return true;
        }

        private static bool ZeroPadding(RectOffset padding)
        {
            return padding != null && padding.left == 0 && padding.right == 0 && padding.top == 0 && padding.bottom == 0;
        }

        internal static bool SharedScrollbarAvailable { get { return NativePortraitStrip.FindNativeScrollbar() != null; } }

        internal static void PrepareSharedStrip(PortraitPanelElement owner, PortraitWidget[] widgets, List<Action> restore)
        {
            if (panelStrips.ContainsKey(owner.GetInstanceID())) return;
            RectTransform parent = widgets[0].transform.parent as RectTransform;
            HorizontalLayoutGroup row = parent == null ? null : parent.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter fitter = parent == null ? null : parent.GetComponent<ContentSizeFitter>();
            if (parent == null || parent.name != "Portrait Container" || row == null || !row.enabled
                || row.childAlignment != TextAnchor.UpperLeft || row.spacing != 46f || !ZeroPadding(row.padding)
                || row.childForceExpandWidth || row.childForceExpandHeight || fitter == null || !fitter.enabled
                || fitter.horizontalFit != ContentSizeFitter.FitMode.PreferredSize || fitter.verticalFit != ContentSizeFitter.FitMode.PreferredSize)
                throw new InvalidOperationException("Shared portrait band differs from QA4 measured profile.");
            List<NativeRectState> originals = new List<NativeRectState>();
            foreach (PortraitWidget widget in widgets)
            {
                LayoutElement cell = widget.GetComponent<LayoutElement>();
                if (cell == null || !cell.enabled || cell.preferredWidth != 200f || cell.preferredHeight != 200f)
                    throw new InvalidOperationException("Shared portrait native cell differs from measured 200x200.");
                originals.Add(new NativeRectState((RectTransform)widget.transform));
            }
            Scrollbar style = NativePortraitStrip.FindNativeScrollbar();
            if (style == null) throw new InvalidOperationException("Reviewed pure native SkillsScrollbar style is unavailable.");
            NativeRectState parentState = new NativeRectState(parent);
            bool rowEnabled = row.enabled, fitterEnabled = fitter.enabled, restored = false;
            GameObject root = null;
            Action undo = delegate
            {
                if (restored) return;
                restored = true;
                foreach (NativeRectState original in originals) original.Restore(true);
                if (root != null) { root.SetActive(false); UnityEngine.Object.Destroy(root); }
                parentState.Restore(false);
                if (row != null) row.enabled = rowEnabled;
                if (fitter != null) fitter.enabled = fitterEnabled;
                if (owner != null) panelStrips.Remove(owner.GetInstanceID());
                if (parent != null) LayoutRebuilder.MarkLayoutForRebuild(parent);
            };
            restore.Add(undo);
            try
            {
                row.enabled = false; fitter.enabled = false;
                parent.sizeDelta = new Vector2(938f, 200f);
                root = new GameObject("TidesMod Native Portrait Strip", typeof(RectTransform));
                root.SetActive(false);
                root.transform.SetParent(parent, false);
                RectTransform rect = (RectTransform)root.transform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0f, 0.5f);
                rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                NativePortraitStrip strip = root.AddComponent<NativePortraitStrip>();
                strip.Bind(rect, widgets, style);
                panelStrips.Add(owner.GetInstanceID(), new StripState { Strip = strip, Restore = undo });
                root.SetActive(true);
                NativeUi.Info("UI_SHARED_STRIP_PREPARED instance=" + owner.GetInstanceID() + " nativeCell=200x200 gap=46 visibleSlots=4 viewportWidth=938 visibleNativeScrollbarOnOverflow=true wheelDrag=true controllerUsesNativeCycle=true visualQualification=false");
            }
            catch { undo(); throw; }
        }

        internal static void RefreshSharedStrip(PortraitPanelElement owner)
        {
            StripState state;
            if (owner != null && panelStrips.TryGetValue(owner.GetInstanceID(), out state) && state.Strip != null) state.Strip.Rebuild();
        }

        internal static void ScrollSharedSelection(PortraitPanelElement owner, Game.Character.PC selected)
        {
            StripState state;
            if (owner == null || selected == null || !panelStrips.TryGetValue(owner.GetInstanceID(), out state) || state.Strip == null) return;
            for (int index = 0; index < owner.partyMembers.Count; index++)
                if (owner.partyMembers[index] != null && owner.partyMembers[index].GetComponent<Game.Character.PC>() == selected)
                { state.Strip.SelectIndex(index); return; }
        }

        internal static void ReserveSavePortraitRows(SaveGameEntry owner, GameObject[] companionContainers, List<Action> restore)
        {
            NativeSaveRowLayout.Prepare(owner, companionContainers, restore);
        }

        internal static void ValidateEffortProfile(EffortUsageWindow owner, RectTransform[] selectors)
        {
            // This runs BEFORE cloning/reparenting. The shipped row has FOUR
            // serialized selectors, two native controller icons and one ignored
            // frame decoration. Capacity is inside the fixed scrolling host.
            if (owner == null || selectors == null || selectors.Length != 4 || !SupportsCapacity(NativeUi.Capacity))
                throw new InvalidOperationException("Effort requires the four authored selectors and a bounded R05 capacity.");
            RectTransform row = selectors[0] == null ? null : selectors[0].parent as RectTransform;
            HorizontalLayoutGroup layout = row == null ? null : row.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter fitter = row == null ? null : row.GetComponent<ContentSizeFitter>();
            RectTransform mask = row == null ? null : row.parent as RectTransform;
            if (row == null || row.name != "Character Selection Container" || layout == null || !layout.enabled
                || layout.childAlignment != TextAnchor.MiddleLeft || layout.spacing != 16f
                || layout.childForceExpandWidth || layout.childForceExpandHeight || layout.padding == null
                || layout.padding.left != 72 || layout.padding.right != 48 || layout.padding.top != 0 || layout.padding.bottom != 0
                || fitter == null || !fitter.enabled || fitter.horizontalFit != ContentSizeFitter.FitMode.PreferredSize
                || fitter.verticalFit != ContentSizeFitter.FitMode.Unconstrained || mask == null || mask.name != "Mask Sprite"
                || mask.GetComponent<Mask>() == null || !Finite(mask.rect.width) || !Finite(mask.rect.height)
                || mask.rect.width < 1200f || mask.rect.height < 400f
                || row.anchorMin != Vector2.zero || row.anchorMax != Vector2.zero || row.pivot != new Vector2(0f, 0.5f)
                || row.localScale != Vector3.one || mask.localScale != Vector3.one
                || !Finite(row.rect.height) || Mathf.Abs(row.rect.height - 148f) > 1f)
                throw new InvalidOperationException("Effort selector row/mask differs from shipped native profile.");
            HashSet<int> selectorIds = new HashSet<int>();
            foreach (RectTransform selector in selectors)
            {
                LayoutElement cell = selector == null ? null : selector.GetComponent<LayoutElement>();
                if (selector == null || selector.parent != row || !selectorIds.Add(selector.gameObject.GetInstanceID())
                    || selector.localScale != Vector3.one || cell == null || !cell.enabled || cell.ignoreLayout
                    || cell.preferredWidth != 110f || cell.preferredHeight != 111f)
                    throw new InvalidOperationException("Effort selector differs from measured native 110x111 cell.");
            }
            HashSet<string> controllerNames = new HashSet<string>();
            for (int childIndex = 0; childIndex < row.childCount; childIndex++)
            {
                Transform child = row.GetChild(childIndex);
                if (selectorIds.Contains(child.gameObject.GetInstanceID())) continue;
                LayoutElement element = child.GetComponent<LayoutElement>();
                if (element != null && element.enabled && element.ignoreLayout) continue;
                if (element == null || !element.enabled || element.ignoreLayout
                    || (child.name != "Previous Character Icon (Controller Only)" && child.name != "Next Character Icon (Controller Only)")
                    || !controllerNames.Add(child.name) || element.preferredWidth != 110f || element.preferredHeight != 96f
                    || child.localScale != Vector3.one)
                    throw new InvalidOperationException("Unreviewed effort-row layout participant: " + child.name);
            }
            if (controllerNames.Count != 2) throw new InvalidOperationException("Effort row requires both distinct native controller icons.");
            RectTransform animated = (RectTransform)NativeUiWidgets.NeedField(typeof(EffortUsageWindow), "characterPanelContainer", typeof(RectTransform)).GetValue(owner);
            Vector2 deployed = (Vector2)NativeUiWidgets.NeedField(typeof(EffortUsageWindow), "characterPanelDeployedPosition", typeof(Vector2)).GetValue(owner);
            // Authored pre-strip: padding120 + six native110 cells + five16 gaps =860.
            float authoredWidth = layout.padding.horizontal + (selectors.Length + controllerNames.Count) * 110f
                + (selectors.Length + controllerNames.Count - 1) * layout.spacing;
            // Planned outer row: the488-wide FOUR-visible host, both110-wide
            // icons, two16 gaps and unchanged120 padding also occupy860.
            // Five/eight actors change only the host's inner scroll content.
            float hostWidth = NativeSelectorStrip.PlannedViewportWidth(true);
            float plannedWidth = layout.padding.horizontal + hostWidth + controllerNames.Count * 110f
                + controllerNames.Count * layout.spacing;
            // The native row pivots at its left/middle. Reserve worst-case48
            // scrollbar thickness +12 gap below the111-high host inside400 mask.
            float halfHostHeight = 111f * 0.5f;
            float lowerEdge = deployed.y - halfHostHeight - 12f - 48f;
            float upperEdge = deployed.y + Mathf.Max(148f, 111f) * 0.5f;
            if (animated != row || deployed != new Vector2(69f, 220f) || hostWidth != 488f
                || authoredWidth != 860f || plannedWidth != authoredWidth
                || deployed.x < 0f || deployed.x + authoredWidth > mask.rect.width
                || deployed.x + plannedWidth > mask.rect.width || lowerEdge < 0f || upperEdge > mask.rect.height)
                throw new InvalidOperationException("Effort authored row or planned four-visible host falls outside its native deployed mask.");
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        internal static void Cleanup(bool canRestore)
        {
            if (!canRestore) return;
            List<StripState> strips = new List<StripState>(panelStrips.Values);
            foreach (StripState state in strips) state.Restore();
            panelStrips.Clear();
            foreach (HudState state in hudStates.Values)
            {
                if (state.Grid != null)
                {
                    state.Grid.RestoreFrame();
                    state.Grid.enabled = false;
                    UnityEngine.Object.Destroy(state.Grid);
                }
                if (state.Original != null) state.Original.enabled = state.WasEnabled;
                if (state.Owner != null) LayoutRebuilder.MarkLayoutForRebuild(state.Owner.Portraits);
            }
            hudStates.Clear();
        }
    }
}
