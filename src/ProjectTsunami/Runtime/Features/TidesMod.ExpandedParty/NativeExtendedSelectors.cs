using System;
using System.Collections.Generic;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    internal static class NativeExtendedSelectors
    {
        private sealed class State
        {
            internal NativeSelectorStrip Buttons;
            internal NativePortraitStrip Portraits;
        }
        private static readonly Dictionary<int, State> states = new Dictionary<int, State>();

        internal static void Select(Component owner, int index)
        {
            State state;
            if (owner == null || !states.TryGetValue(owner.GetInstanceID(), out state)) return;
            if (state.Buttons != null) state.Buttons.SelectIndex(index);
            if (state.Portraits != null) state.Portraits.SelectIndex(index);
        }

        internal static void PrepareTrade(TradeWindow owner, PortraitWidget[] portraits, List<Action> restore)
        {
            RectTransform row = portraits[0].transform.parent as RectTransform;
            HorizontalLayoutGroup layout = row == null ? null : row.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter fitter = row == null ? null : row.GetComponent<ContentSizeFitter>();
            if (row == null || row.name != "Portrait Container" || row.parent == null || row.parent.name != "Bar Sprite"
                || row.parent.parent == null || row.parent.parent.name != "Party Panel" || row.parent.parent.parent == null
                || row.parent.parent.parent.name != "Content Container" || row.parent.parent.parent.parent != owner.transform
                || layout == null || !layout.enabled || layout.spacing != 48f || layout.childAlignment != TextAnchor.UpperLeft
                || layout.childForceExpandWidth || layout.childForceExpandHeight || !Padding(layout.padding, 0, 0, 0, 0)
                || fitter == null || !fitter.enabled || fitter.horizontalFit != ContentSizeFitter.FitMode.PreferredSize
                || fitter.verticalFit != ContentSizeFitter.FitMode.PreferredSize)
                throw new InvalidOperationException("Merchant selector differs from shipped native four-portrait profile.");
            List<NativeRectState> originals = new List<NativeRectState>();
            foreach (PortraitWidget portrait in portraits)
            {
                LayoutElement cell = portrait == null ? null : portrait.GetComponent<LayoutElement>();
                if (cell == null || !cell.enabled || cell.ignoreLayout || cell.preferredWidth != 200f || cell.preferredHeight != 200f
                    || portrait.transform.parent != row)
                    throw new InvalidOperationException("Merchant selector lost its native 200x200 cells.");
                originals.Add(new NativeRectState((RectTransform)portrait.transform));
            }
            RequireNoClipping(row, owner.transform);
            Scrollbar style = RequireScrollbar();
            NativeRectState rowState = new NativeRectState(row);
            GameObject host = null;
            bool restored = false;
            restore.Add(delegate
            {
                if (restored) return; restored = true;
                foreach (NativeRectState original in originals) original.Restore(true);
                if (host != null) { host.SetActive(false); UnityEngine.Object.Destroy(host); }
                rowState.Restore(false);
                if (layout != null) layout.enabled = true;
                if (fitter != null) fitter.enabled = true;
                if (owner != null) states.Remove(owner.GetInstanceID());
            });
            layout.enabled = false; fitter.enabled = false;
            row.sizeDelta = new Vector2(944f, 200f);
            host = new GameObject("TidesMod Native Merchant Portrait Strip", typeof(RectTransform));
            host.SetActive(false); host.transform.SetParent(row, false);
            RectTransform rect = (RectTransform)host.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; rect.pivot = new Vector2(0f, 0.5f);
            NativePortraitStrip strip = host.AddComponent<NativePortraitStrip>();
            strip.Bind(rect, portraits, style, 48f, 944f);
            states.Add(owner.GetInstanceID(), new State { Portraits = strip });
            host.SetActive(true);
            NativeUi.Info("UI_MERCHANT_STRIP_PREPARED nativeCell=200x200 gap=48 visibleSlots=4 livingPartyIndicesPreserved=true visualQualification=false");
        }

        internal static void PrepareButtons(Component owner, RectTransform[] cells, List<Action> restore, bool effort)
        {
            RectTransform row = cells[0].parent as RectTransform;
            HorizontalLayoutGroup layout = row == null ? null : row.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter fitter = row == null ? null : row.GetComponent<ContentSizeFitter>();
            float width = effort ? 110f : 160f, height = effort ? 111f : 160f, gap = effort ? 16f : 24f;
            if (row == null || row.name != (effort ? "Character Selection Container" : "PC Container")
                || layout == null || !layout.enabled || layout.spacing != gap || layout.childForceExpandWidth || layout.childForceExpandHeight
                || layout.childAlignment != (effort ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter)
                || !Padding(layout.padding, effort ? 72 : 0, effort ? 48 : 0, 0, 0)
                || fitter == null || !fitter.enabled || fitter.horizontalFit != ContentSizeFitter.FitMode.PreferredSize
                || fitter.verticalFit != (effort ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize))
                throw new InvalidOperationException("Native selector row layout differs from measured profile.");
            if (!effort && (row.parent == null || row.parent.name != "Content Container" || row.parent.parent != owner.transform
                || Mathf.Abs(((RectTransform)row.parent).rect.width - 1120f) > 1f))
                throw new InvalidOperationException("Loot selector content differs from shipped 1120-unit window.");
            Scrollbar style = RequireScrollbar();
            HashSet<int> cellIds = new HashSet<int>();
            List<NativeRectState> originals = new List<NativeRectState>();
            foreach (RectTransform cell in cells)
            {
                LayoutElement size = cell == null ? null : cell.GetComponent<LayoutElement>();
                if (cell == null || cell.parent != row || !cellIds.Add(cell.GetInstanceID()) || size == null || !size.enabled
                    || size.ignoreLayout || size.preferredWidth != width || size.preferredHeight != height)
                    throw new InvalidOperationException("Native selector cell profile/identity mismatch.");
                originals.Add(new NativeRectState(cell));
            }
            int icons = 0;
            for (int i = 0; i < row.childCount; i++)
            {
                Transform child = row.GetChild(i);
                if (cellIds.Contains(child.GetInstanceID())) continue;
                LayoutElement size = child.GetComponent<LayoutElement>();
                if (size != null && size.enabled && size.ignoreLayout) continue;
                string previous = effort ? "Previous Character Icon (Controller Only)" : "Previous Character Keybind";
                string next = effort ? "Next Character Icon (Controller Only)" : "Next Character Keybind";
                if (size == null || !size.enabled || size.ignoreLayout || (child.name != previous && child.name != next)
                    || size.preferredWidth != width || size.preferredHeight != (effort ? 96f : height))
                    throw new InvalidOperationException("Unknown selector-row layout participant.");
                icons++;
            }
            if (icons != 2) throw new InvalidOperationException("Expected both native controller icons.");
            GameObject host = null;
            bool restored = false;
            restore.Add(delegate
            {
                if (restored) return; restored = true;
                foreach (NativeRectState original in originals) original.Restore(true);
                if (host != null) { host.SetActive(false); UnityEngine.Object.Destroy(host); }
                if (owner != null) states.Remove(owner.GetInstanceID());
            });
            int sibling = cells[0].GetSiblingIndex();
            host = new GameObject("TidesMod Native Selector Strip", typeof(RectTransform));
            host.SetActive(false); host.transform.SetParent(row, false); host.transform.SetSiblingIndex(sibling);
            NativeSelectorStrip strip = host.AddComponent<NativeSelectorStrip>();
            strip.Bind((RectTransform)host.transform, cells, style, effort);
            states.Add(owner.GetInstanceID(), new State { Buttons = strip });
            host.SetActive(true);
            NativeUi.Info("UI_NATIVE_SELECTOR_STRIP_PREPARED owner=" + owner.GetType().Name + " nativeCell=" + width + "x" + height
                + " visibleSlots=4 controllerIconsRetained=true visualQualification=false");
        }

        private static bool Padding(RectOffset value, int left, int right, int top, int bottom)
        { return value != null && value.left == left && value.right == right && value.top == top && value.bottom == bottom; }

        private static Scrollbar RequireScrollbar()
        {
            Scrollbar style = NativePortraitStrip.FindNativeScrollbar();
            if (style == null) throw new InvalidOperationException("Reviewed native scrollbar style unavailable.");
            return style;
        }

        private static void RequireNoClipping(Transform child, Transform owner)
        {
            for (Transform current = child; current != null; current = current.parent)
            {
                if (current.GetComponent<Mask>() != null || current.GetComponent<RectMask2D>() != null)
                    throw new InvalidOperationException("Unreviewed merchant selector clipping ancestor.");
                if (current == owner) return;
            }
            throw new InvalidOperationException("Selector not owned by native window.");
        }
    }
}
