using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    // Used only by the two measured native 110x111 and 160x160 selector rows.
    // Native buttons, callbacks, eligibility and controller icons stay intact.
    public sealed class NativeSelectorStrip : MonoBehaviour
    {
        private RectTransform[] cells;
        private RectTransform content;
        private ScrollRect scroll;
        private Scrollbar scrollbar;
        private float cellWidth, cellHeight, gap, viewportWidth;
        private int lastCount = -1, pendingIndex = -1;
        private GameObject lastFocusedObject;

        internal static float PlannedViewportWidth(bool effort)
        {
            return effort ? 4f * 110f + 3f * 16f : 4f * 160f + 3f * 24f;
        }

        internal void Bind(RectTransform host, RectTransform[] nativeCells, Scrollbar style, bool effort)
        {
            if (host == null || nativeCells == null || nativeCells.Length < 5 || nativeCells.Length > 8 || style == null)
                throw new InvalidOperationException("Missing prepared native selector strip.");
            cells = nativeCells;
            cellWidth = effort ? 110f : 160f; cellHeight = effort ? 111f : 160f;
            gap = effort ? 16f : 24f; viewportWidth = PlannedViewportWidth(effort);
            LayoutElement size = host.gameObject.AddComponent<LayoutElement>();
            size.minWidth = viewportWidth; size.preferredWidth = viewportWidth;
            size.minHeight = cellHeight; size.preferredHeight = cellHeight;
            size.flexibleWidth = 0f; size.flexibleHeight = 0f;
            GameObject viewportObject = new GameObject("Native Selector Viewport", typeof(RectTransform));
            viewportObject.transform.SetParent(host, false);
            RectTransform viewport = (RectTransform)viewportObject.transform;
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero; viewport.offsetMax = Vector2.zero;
            viewport.pivot = new Vector2(0f, 0.5f);
            Image hitArea = viewportObject.AddComponent<Image>(); hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
            viewportObject.AddComponent<RectMask2D>();
            GameObject contentObject = new GameObject("Native Selector Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewport, false);
            content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 0.5f); content.anchorMax = content.anchorMin;
            content.pivot = new Vector2(0f, 0.5f); content.anchoredPosition = Vector2.zero;
            foreach (RectTransform cell in cells) cell.SetParent(content, false);

            GameObject barObject = (GameObject)UnityEngine.Object.Instantiate(style.gameObject, host, false);
            barObject.SetActive(false);
            barObject.name = "Native Selector Scrollbar";
            scrollbar = barObject.GetComponent<Scrollbar>();
            scrollbar.onValueChanged = new Scrollbar.ScrollEvent();
            Navigation navigation = scrollbar.navigation; navigation.mode = Navigation.Mode.None; scrollbar.navigation = navigation;
            RectTransform bar = (RectTransform)barObject.transform;
            bar.anchorMin = new Vector2(0f, 0.5f); bar.anchorMax = bar.anchorMin;
            bar.pivot = new Vector2(0.5f, 0.5f);
            float thickness = Mathf.Clamp(((RectTransform)style.transform).rect.width, 16f, 48f);
            bar.sizeDelta = new Vector2(thickness, viewportWidth);
            bar.anchoredPosition = new Vector2(viewportWidth * 0.5f, -cellHeight * 0.5f - 12f - thickness * 0.5f);
            bar.localScale = Vector3.one; bar.localRotation = Quaternion.Euler(0f, 0f, -90f);
            scroll = host.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.inertia = false;
            scroll.scrollSensitivity = 40f; scroll.horizontalScrollbar = scrollbar;
            scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            Rebuild();
        }

        internal void SelectIndex(int index)
        {
            // An explicit native character selection outranks stale EventSystem
            // focus. Wheel/drag must also remain free while focus is unchanged.
            EventSystem events = EventSystem.current;
            lastFocusedObject = events == null ? null : events.currentSelectedGameObject;
            pendingIndex = index; Rebuild();
        }

        private void LateUpdate()
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events == null ? null : events.currentSelectedGameObject;
            bool focusChanged = !object.ReferenceEquals(selected, lastFocusedObject);
            lastFocusedObject = selected;
            if (focusChanged && selected != null && cells != null)
                for (int i = 0; i < cells.Length; i++)
                    if (cells[i] != null && (selected.transform == cells[i] || selected.transform.IsChildOf(cells[i])))
                    { pendingIndex = i; break; }
            Rebuild();
        }

        private void Rebuild()
        {
            if (content == null || cells == null) return;
            int active = 0, selectedOrdinal = -1;
            for (int i = 0; i < cells.Length; i++)
            {
                RectTransform cell = cells[i];
                if (cell == null || !cell.gameObject.activeSelf) continue;
                cell.anchorMin = new Vector2(0f, 0.5f); cell.anchorMax = cell.anchorMin;
                cell.pivot = new Vector2(0.5f, 0.5f); cell.sizeDelta = new Vector2(cellWidth, cellHeight);
                cell.anchoredPosition = new Vector2(cellWidth * 0.5f + active * (cellWidth + gap), 0f);
                if (i == pendingIndex) selectedOrdinal = active;
                active++;
            }
            float width = active * cellWidth + Mathf.Max(0, active - 1) * gap;
            content.sizeDelta = new Vector2(Mathf.Max(viewportWidth, width), cellHeight);
            if (lastCount != active)
            {
                lastCount = active;
                scrollbar.gameObject.SetActive(width > viewportWidth + 0.5f);
                NativeUi.Info("UI_SELECTOR_STRIP_REFRESH active=" + active + " nativeCell=" + cellWidth + "x" + cellHeight
                    + " viewportWidth=" + viewportWidth + " contentWidth=" + width);
            }
            if (selectedOrdinal >= 0)
            {
                float maximum = Mathf.Max(0f, width - viewportWidth);
                float current = -content.anchoredPosition.x;
                float left = selectedOrdinal * (cellWidth + gap), right = left + cellWidth;
                float destination = current;
                if (left < current) destination = left;
                else if (right > current + viewportWidth) destination = right - viewportWidth;
                scroll.horizontalNormalizedPosition = maximum <= 0f ? 0f : Mathf.Clamp01(destination / maximum);
            }
            pendingIndex = -1;
        }
    }
}
