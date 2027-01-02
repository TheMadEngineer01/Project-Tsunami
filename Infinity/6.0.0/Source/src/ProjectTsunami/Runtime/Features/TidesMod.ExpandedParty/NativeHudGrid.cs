using System;
using System.Collections.Generic;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    // Deliberately does not derive LayoutGroup: Unity 5.4 disallows a second
    // LayoutGroup even when the original HorizontalLayoutGroup is disabled.
    // Keeping the original component permits a bounded runtime rollback.
    public sealed class NativeHudGrid : UIBehaviour, ILayoutGroup, ILayoutElement
    {
        private PartyElement owner;
        private RectTransform leftFrame;
        private Vector2 originalLeftFramePosition;
        private int maximum;
        private readonly Dictionary<int, NativeRectState> originalRects = new Dictionary<int, NativeRectState>();
        private const float CellWidth = 600f;
        private const float CellHeight = 249f;

        internal void Bind(PartyElement party, RectTransform frame, int capacity)
        {
            owner = party;
            leftFrame = frame;
            maximum = capacity;
            originalLeftFramePosition = frame.anchoredPosition;
            MarkDirty();
        }

        internal void RestoreFrame()
        {
            if (leftFrame != null) leftFrame.anchoredPosition = originalLeftFramePosition;
            foreach (NativeRectState original in originalRects.Values) original.Restore(false);
            originalRects.Clear();
        }

        internal void MarkDirty()
        {
            RectTransform rect = transform as RectTransform;
            if (rect != null && !CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(rect);
        }

        protected override void OnEnable() { base.OnEnable(); MarkDirty(); }
        protected override void OnRectTransformDimensionsChange() { MarkDirty(); }
        protected override void OnTransformParentChanged() { base.OnTransformParentChanged(); MarkDirty(); }
        protected override void OnDidApplyAnimationProperties() { MarkDirty(); }
        private void OnTransformChildrenChanged() { MarkDirty(); }

        private int Count { get { return owner == null ? 0 : owner.PortraitElements.Count; } }
        private int Rows { get { return Count == 0 ? 0 : (Count + 3) / 4; } }

        private RectTransform Spacer
        {
            get
            {
                Transform child = transform.Find("Screen Safe Space Spacer");
                return child == null ? null : child as RectTransform;
            }
        }

        private float SpacerWidth
        {
            get
            {
                RectTransform spacer = Spacer;
                return spacer != null && spacer.gameObject.activeSelf ? LayoutUtility.GetMinWidth(spacer) : 0f;
            }
        }

        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
        public float minWidth { get { return preferredWidth; } }
        public float preferredWidth { get { return Mathf.Min(4, Count) * CellWidth + SpacerWidth; } }
        public float flexibleWidth { get { return 0f; } }
        public float minHeight { get { return preferredHeight; } }
        public float preferredHeight { get { return Rows * CellHeight; } }
        public float flexibleHeight { get { return 0f; } }
        public int layoutPriority { get { return 1; } }
        public void SetLayoutHorizontal() { Arrange(); }
        public void SetLayoutVertical() { Arrange(); }

        private void Arrange()
        {
            if (owner == null) return;
            int count = Count;
            if (count > maximum || count > 8)
            {
                NativeUi.Fault("HUD layout", new InvalidOperationException("Active portrait count exceeds prepared capacity."));
                return;
            }
            float leftInset = SpacerWidth;
            for (int i = 0; i < count; i++)
            {
                PortraitElement portrait = owner.PortraitElements[i];
                if (portrait == null) continue;
                RectTransform rect = portrait.transform as RectTransform;
                if (rect == null) continue;
                if (!originalRects.ContainsKey(rect.GetInstanceID())) originalRects.Add(rect.GetInstanceID(), new NativeRectState(rect));
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = Vector2.zero;
                rect.sizeDelta = new Vector2(CellWidth, CellHeight);
                rect.anchoredPosition = new Vector2(leftInset + (i % 4) * CellWidth, (i / 4) * CellHeight);
            }
            RectTransform spacerRect = Spacer;
            if (spacerRect != null && spacerRect.gameObject.activeSelf)
            {
                if (!originalRects.ContainsKey(spacerRect.GetInstanceID())) originalRects.Add(spacerRect.GetInstanceID(), new NativeRectState(spacerRect));
                spacerRect.anchorMin = Vector2.zero;
                spacerRect.anchorMax = Vector2.zero;
                spacerRect.pivot = Vector2.zero;
                spacerRect.anchoredPosition = Vector2.zero;
                spacerRect.sizeDelta = new Vector2(leftInset, preferredHeight);
            }
            // The entire native frame owns both toolbar rows and End Turn.
            // Move that frame, never each individual callback/control separately.
            if (leftFrame != null)
                leftFrame.anchoredPosition = originalLeftFramePosition + new Vector2(0f, Mathf.Max(0, Rows - 1) * CellHeight);
        }
    }
}
