using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    internal sealed class NativeRectState
    {
        private readonly RectTransform rect;
        private readonly Transform parent;
        private readonly int sibling;
        private readonly Vector2 anchorsMin, anchorsMax, pivot, size, position;
        private readonly Vector3 scale;
        private readonly Quaternion rotation;
        internal NativeRectState(RectTransform value)
        {
            rect = value; parent = value.parent; sibling = value.GetSiblingIndex();
            anchorsMin = value.anchorMin; anchorsMax = value.anchorMax;
            pivot = value.pivot; size = value.sizeDelta; position = value.anchoredPosition;
            scale = value.localScale; rotation = value.localRotation;
        }
        internal void Restore(bool hierarchy)
        {
            if (rect == null) return;
            if (hierarchy && parent != null) { rect.SetParent(parent, false); rect.SetSiblingIndex(sibling); }
            rect.anchorMin = anchorsMin; rect.anchorMax = anchorsMax; rect.pivot = pivot;
            rect.sizeDelta = size; rect.anchoredPosition = position;
            rect.localScale = scale; rect.localRotation = rotation;
        }
    }

    // Native widgets stay intact. This component supplies measured arrangement
    // and preferred size to the existing parent layout, without adding a second
    // forbidden LayoutGroup subclass or changing the game's slot/click semantics.
    public sealed class NativeSlotGrid : UIBehaviour, ILayoutGroup, ILayoutElement
    {
        private GameObject[] units;
        private float cellWidth, cellHeight, gapX, gapY, fixedWidth;
        private RectOffset padding;
        private int columns;
        private int lastCount = -1;

        internal void Bind(GameObject[] objects, float width, float height, float horizontalGap, float verticalGap,
            RectOffset edges, int maximumColumns, float preferredFixedWidth)
        {
            units = objects; cellWidth = width; cellHeight = height;
            gapX = horizontalGap; gapY = verticalGap; padding = edges;
            columns = maximumColumns; fixedWidth = preferredFixedWidth;
            MarkDirty();
        }
        internal void MarkDirty()
        {
            RectTransform rect = transform as RectTransform;
            if (rect != null && !CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        protected override void OnEnable() { base.OnEnable(); MarkDirty(); }
        protected override void OnRectTransformDimensionsChange() { MarkDirty(); }
        private void LateUpdate() { if (Count != lastCount) MarkDirty(); }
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
        private int Rows { get { return Count == 0 ? 0 : (Count + columns - 1) / columns; } }
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
        public float minWidth { get { return preferredWidth; } }
        public float preferredWidth
        {
            get { return fixedWidth > 0f ? fixedWidth : padding == null ? 0f : padding.horizontal + Mathf.Min(columns, Count) * cellWidth + Mathf.Max(0, Mathf.Min(columns, Count) - 1) * gapX; }
        }
        public float flexibleWidth { get { return 0f; } }
        public float minHeight { get { return preferredHeight; } }
        public float preferredHeight { get { return padding == null ? 0f : padding.vertical + Rows * cellHeight + Mathf.Max(0, Rows - 1) * gapY; } }
        public float flexibleHeight { get { return 0f; } }
        public int layoutPriority { get { return 2; } }
        public void SetLayoutHorizontal() { Arrange(); }
        public void SetLayoutVertical() { Arrange(); }
        private void Arrange()
        {
            if (units == null || padding == null) return;
            RectTransform root = transform as RectTransform;
            if (root == null) return;
            int count = Count;
            lastCount = count;
            float usable = Mathf.Max(preferredWidth, root.rect.width) - padding.horizontal;
            int ordinal = 0;
            foreach (GameObject unit in units)
            {
                if (unit == null || !unit.activeSelf) continue;
                RectTransform rect = unit.transform as RectTransform;
                if (rect == null) throw new InvalidOperationException("Measured native grid unit is not RectTransform.");
                int row = ordinal / columns, column = ordinal % columns;
                int inRow = Mathf.Min(columns, count - row * columns);
                float rowWidth = inRow * cellWidth + Mathf.Max(0, inRow - 1) * gapX;
                float left = padding.left + (usable - rowWidth) * 0.5f;
                float top = preferredHeight * 0.5f - padding.top;
                rect.anchorMin = new Vector2(0f, 0.5f); rect.anchorMax = rect.anchorMin;
                rect.sizeDelta = new Vector2(cellWidth, cellHeight);
                rect.anchoredPosition = new Vector2(left + column * (cellWidth + gapX) + cellWidth * rect.pivot.x,
                    top - row * (cellHeight + gapY) - cellHeight * (1f - rect.pivot.y));
                ordinal++;
            }
        }
    }
}
