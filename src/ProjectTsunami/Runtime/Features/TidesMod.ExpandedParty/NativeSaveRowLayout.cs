using System;
using System.Collections.Generic;
using System.Reflection;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    internal static class NativeSaveRowLayout
    {
        internal static void Prepare(SaveGameEntry owner, GameObject[] companionContainers, List<Action> restore)
        {
            if (owner == null || companionContainers == null || restore == null)
                throw new ArgumentNullException("owner/companionContainers/restore");
            // Native NewSaveGameEntry has no portrait arrays and a different row
            // profile. It is deliberately outside this ordinary-row adapter.
            if (companionContainers.Length == 0) return;
            if (!NativeUi.IsRuntimeUi(owner))
                throw new InvalidOperationException("Save-row layout requires the native runtime UI hierarchy.");
            if (companionContainers.Length < 4 || companionContainers.Length > 7)
                throw new InvalidOperationException("Expected four through seven prepared companion portrait containers.");

            RectTransform row = owner.transform as RectTransform;
            GameObject panelObject = ReadField(owner, "portraitContainer") as GameObject;
            Image playerImage = ReadField(owner, "playerPortraitSprite") as Image;
            RectTransform panel = panelObject == null ? null : panelObject.transform as RectTransform;
            RectTransform content = panel == null ? null : panel.parent as RectTransform;
            RectTransform list = row == null ? null : row.parent as RectTransform;
            if (row == null || panel == null || playerImage == null || content == null || list == null
                || panel.name != "Portraits Panel" || content.name != "Content Container" || content.parent != row
                || list.name != "Save Entry List" || list.GetComponent<SaveGameEntryScrollList>() == null)
                throw new InvalidOperationException("Save-row ownership differs from the measured ordinary native profile.");
            if (panel.GetComponent<NativeSavePortraitGrid>() != null)
                throw new InvalidOperationException("Save-row layout already has an owned controller.");

            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            HorizontalLayoutGroup contentLayout = content.GetComponent<HorizontalLayoutGroup>();
            HorizontalLayoutGroup portraitLayout = panel.GetComponent<HorizontalLayoutGroup>();
            VerticalLayoutGroup listLayout = list.GetComponent<VerticalLayoutGroup>();
            ContentSizeFitter listFitter = list.GetComponent<ContentSizeFitter>();
            LayoutElement rowElement = row.GetComponent<LayoutElement>();
            LayoutElement panelElement = panel.GetComponent<LayoutElement>();
            if (!HorizontalProfile(rowLayout, TextAnchor.MiddleLeft, 48f, 24, 24, 24, 24)
                || !HorizontalProfile(contentLayout, TextAnchor.MiddleLeft, 48f, 48, 32, 24, 24)
                || !HorizontalProfile(portraitLayout, TextAnchor.MiddleCenter, 16f, 0, 0, 0, 0)
                || rowElement == null || !rowElement.enabled || rowElement.ignoreLayout
                || !Close(rowElement.minHeight, 320f) || !Close(rowElement.preferredHeight, 320f)
                || panelElement == null || !panelElement.enabled || panelElement.ignoreLayout
                || !Close(panelElement.minWidth, 1164f) || !Close(panelElement.preferredWidth, 1044f)
                || !Close(panelElement.preferredHeight, 260f)
                || listLayout == null || !listLayout.enabled || listLayout.childAlignment != TextAnchor.UpperLeft
                || !Close(listLayout.spacing, 10f) || !Padding(listLayout.padding, 10, 10, 0, 0)
                || !listLayout.childForceExpandWidth || listLayout.childForceExpandHeight
                || listFitter == null || !listFitter.enabled
                || listFitter.horizontalFit != ContentSizeFitter.FitMode.Unconstrained
                || listFitter.verticalFit != ContentSizeFitter.FitMode.PreferredSize)
                throw new InvalidOperationException("Save-row/list layout components differ from measured QA4 report 063.");

            Transform playerUnit = playerImage.transform;
            while (playerUnit != null && playerUnit.parent != panel) playerUnit = playerUnit.parent;
            if (playerUnit == null) throw new InvalidOperationException("Separate native player image has no direct portrait unit.");
            GameObject[] units = new GameObject[companionContainers.Length + 1];
            units[0] = playerUnit.gameObject;
            Array.Copy(companionContainers, 0, units, 1, companionContainers.Length);
            HashSet<int> known = new HashSet<int>();
            List<NativeRectState> rectangles = new List<NativeRectState>();
            rectangles.Add(new NativeRectState(row));
            rectangles.Add(new NativeRectState(content));
            rectangles.Add(new NativeRectState(panel));
            foreach (GameObject unit in units)
            {
                RectTransform rect = unit == null ? null : unit.transform as RectTransform;
                LayoutElement cell = unit == null ? null : unit.GetComponent<LayoutElement>();
                if (rect == null || rect.parent != panel || !known.Add(unit.GetInstanceID())
                    || cell == null || !cell.enabled || cell.ignoreLayout
                    || !Close(cell.minWidth, 249f) || !Close(cell.preferredWidth, 249f)
                    || !Close(cell.minHeight, 249f) || !Close(cell.preferredHeight, 249f)
                    || rect.localScale != Vector3.one)
                    throw new InvalidOperationException("Save portrait unit lost the native separate 249x249 cell profile.");
                rectangles.Add(new NativeRectState(rect));
            }
            for (int i = 0; i < panel.childCount; i++)
            {
                GameObject child = panel.GetChild(i).gameObject;
                if (known.Contains(child.GetInstanceID())) continue;
                LayoutElement decoration = child.GetComponent<LayoutElement>();
                if (decoration == null || !decoration.ignoreLayout)
                    throw new InvalidOperationException("An unreviewed layout-controlled child occupies the native portrait band.");
            }

            bool originalEnabled = portraitLayout.enabled;
            float originalMinHeight = rowElement.minHeight;
            float originalPreferredHeight = rowElement.preferredHeight;
            NativeSavePortraitGrid grid = null;
            // Register before disabling the native group or adding a component.
            // NativeUiWidgets executes this delegate before destroying its clones.
            restore.Add(delegate
            {
                if (grid != null) { grid.enabled = false; UnityEngine.Object.Destroy(grid); }
                if (rowElement != null) { rowElement.minHeight = originalMinHeight; rowElement.preferredHeight = originalPreferredHeight; }
                foreach (NativeRectState rectangle in rectangles) rectangle.Restore(false);
                if (portraitLayout != null) portraitLayout.enabled = originalEnabled;
                if (row != null && !CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(row);
            });
            portraitLayout.enabled = false;
            grid = panel.gameObject.AddComponent<NativeSavePortraitGrid>();
            grid.Bind(units, rowElement, originalMinHeight, originalPreferredHeight,
                rowLayout.padding.vertical + contentLayout.padding.vertical);
            NativeUi.Info("UI_SAVE_ROW_LAYOUT_PREPARED instance=" + owner.GetInstanceID()
                + " cells=" + units.Length + " separatePlayer=true cell=249x249 columns=4 gap=16 nativeRowHeight=320 twoRowHeight=610"
                + " nativeListLayoutPreserved=true textButtonsPreserved=true visualQualification=false");
        }

        private static object ReadField(object owner, string name)
        {
            for (Type type = owner.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(owner);
            }
            throw new MissingFieldException(owner.GetType().FullName, name);
        }

        private static bool HorizontalProfile(HorizontalLayoutGroup value, TextAnchor alignment, float spacing, int left, int right, int top, int bottom)
        {
            return value != null && value.enabled && value.childAlignment == alignment && Close(value.spacing, spacing)
                && !value.childForceExpandWidth && !value.childForceExpandHeight && Padding(value.padding, left, right, top, bottom);
        }
        private static bool Padding(RectOffset value, int left, int right, int top, int bottom)
        { return value != null && value.left == left && value.right == right && value.top == top && value.bottom == bottom; }
        private static bool Close(float first, float second) { return Mathf.Abs(first - second) < 0.01f; }
    }

    // Retain the disabled native HorizontalLayoutGroup for restoration. A second
    // LayoutGroup subclass is forbidden by Unity 5.4's component constraints.
    public sealed class NativeSavePortraitGrid : UIBehaviour, ILayoutGroup, ILayoutElement
    {
        private GameObject[] units;
        private LayoutElement row;
        private float originalMinHeight, originalPreferredHeight, rowPadding;
        private int lastCount = -1;
        private bool faulted;
        private const float Cell = 249f;
        private const float Gap = 16f;
        private const float BandWidth = 1164f;

        internal void Bind(GameObject[] objects, LayoutElement rowElement, float minimum, float preferred, float verticalPadding)
        {
            units = objects; row = rowElement; originalMinHeight = minimum; originalPreferredHeight = preferred; rowPadding = verticalPadding;
            ReserveHeight();
            MarkDirty();
        }

        private int Count
        {
            get
            {
                if (units == null) return 0;
                int count = 0;
                foreach (GameObject unit in units) if (unit != null && unit.activeSelf) count++;
                return count;
            }
        }
        private int Rows { get { return (Count + 3) / 4; } }
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { ReserveHeight(); }
        public float minWidth { get { return BandWidth; } }
        public float preferredWidth { get { return BandWidth; } }
        public float flexibleWidth { get { return 0f; } }
        public float minHeight { get { return preferredHeight; } }
        public float preferredHeight { get { return Rows == 0 ? 0f : Rows * Cell + Mathf.Max(0, Rows - 1) * Gap; } }
        public float flexibleHeight { get { return 0f; } }
        public int layoutPriority { get { return 2; } }
        public void SetLayoutHorizontal() { Arrange(); }
        public void SetLayoutVertical() { Arrange(); }

        protected override void OnEnable() { base.OnEnable(); MarkDirty(); }
        protected override void OnRectTransformDimensionsChange() { MarkDirty(); }
        protected override void OnTransformParentChanged() { base.OnTransformParentChanged(); MarkDirty(); }
        private void LateUpdate()
        {
            int count = Count;
            if (count == lastCount) return;
            lastCount = count;
            ReserveHeight();
            MarkDirty();
        }
        private void MarkDirty()
        {
            RectTransform rect = transform as RectTransform;
            if (rect != null && !CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        private void ReserveHeight()
        {
            if (row == null || faulted) return;
            float minimum = Rows > 1 ? Mathf.Max(originalMinHeight, preferredHeight + rowPadding) : originalMinHeight;
            float preferred = Rows > 1 ? Mathf.Max(originalPreferredHeight, preferredHeight + rowPadding) : originalPreferredHeight;
            if (row.minHeight != minimum) row.minHeight = minimum;
            if (row.preferredHeight != preferred) row.preferredHeight = preferred;
        }
        private void Arrange()
        {
            if (units == null || faulted) return;
            RectTransform root = transform as RectTransform;
            if (root == null || Count > 8)
            {
                faulted = true;
                NativeUi.Fault("save-row layout", new InvalidOperationException("Native save portrait grid lost its bounded RectTransform profile."));
                return;
            }
            int count = Count;
            float width = Mathf.Max(BandWidth, root.rect.width);
            int ordinal = 0;
            foreach (GameObject unit in units)
            {
                if (unit == null || !unit.activeSelf) continue;
                RectTransform rect = unit.transform as RectTransform;
                if (rect == null)
                {
                    faulted = true;
                    NativeUi.Fault("save-row layout", new InvalidOperationException("Native portrait unit lost RectTransform."));
                    return;
                }
                int line = ordinal / 4, column = ordinal % 4;
                int inLine = Mathf.Min(4, count - line * 4);
                float left = (width - inLine * Cell - Mathf.Max(0, inLine - 1) * Gap) * 0.5f;
                rect.anchorMin = new Vector2(0f, 0.5f); rect.anchorMax = rect.anchorMin;
                rect.sizeDelta = new Vector2(Cell, Cell);
                rect.anchoredPosition = new Vector2(left + column * (Cell + Gap) + Cell * rect.pivot.x,
                    preferredHeight * 0.5f - line * (Cell + Gap) - Cell * (1f - rect.pivot.y));
                ordinal++;
            }
        }
    }
}
