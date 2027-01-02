using System;
using System.Collections.Generic;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    public sealed class NativePortraitStrip : MonoBehaviour
    {
        private PortraitWidget[] widgets;
        private RectTransform content;
        private ScrollRect scroll;
        private Scrollbar scrollbar;
        private int lastCount = -1;
        private int pendingIndex = -1;
        private const float Cell = 200f;
        private float gap = 46f, viewWidth = 938f;

        internal static Scrollbar FindNativeScrollbar()
        {
            foreach (UnityEngine.Object value in Resources.FindObjectsOfTypeAll(typeof(Scrollbar)))
            {
                Scrollbar candidate = value as Scrollbar;
                if (candidate == null || candidate.name != "SkillsScrollbar" || candidate.handleRect == null
                    || candidate.direction != Scrollbar.Direction.BottomToTop || candidate.onValueChanged.GetPersistentEventCount() != 0) continue;
                Transform parent = candidate.transform.parent;
                if (parent == null || parent.name != "Skills Panel" || parent.parent == null || parent.parent.name != "Content Container"
                    || parent.parent.parent == null || !parent.parent.parent.name.StartsWith("CharacterInfoWindow", StringComparison.Ordinal)) continue;
                bool pure = true;
                foreach (Component component in candidate.GetComponentsInChildren<Component>(true))
                    if (component == null || !(component is RectTransform || component is CanvasRenderer || component is Image || component is Scrollbar)) pure = false;
                if (pure) return candidate;
            }
            return null;
        }

        internal void Bind(RectTransform root, PortraitWidget[] nativeWidgets, Scrollbar style)
        {
            Bind(root, nativeWidgets, style, 46f, 938f);
        }

        internal void Bind(RectTransform root, PortraitWidget[] nativeWidgets, Scrollbar style, float nativeGap, float nativeViewWidth)
        {
            if ((nativeGap != 46f || nativeViewWidth != 938f) && (nativeGap != 48f || nativeViewWidth != 944f))
                throw new InvalidOperationException("Unreviewed native portrait strip profile.");
            gap = nativeGap; viewWidth = nativeViewWidth;
            widgets = nativeWidgets;
            GameObject viewportObject = new GameObject("Portrait Viewport", typeof(RectTransform));
            viewportObject.transform.SetParent(root, false);
            RectTransform viewport = (RectTransform)viewportObject.transform;
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero; viewport.offsetMax = Vector2.zero;
            viewport.pivot = new Vector2(0f, 0.5f);
            Image raycast = viewportObject.AddComponent<Image>(); raycast.color = Color.clear; raycast.raycastTarget = true;
            viewportObject.AddComponent<RectMask2D>();
            GameObject contentObject = new GameObject("Native Portrait Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewport, false);
            content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 0.5f); content.anchorMax = content.anchorMin;
            content.pivot = new Vector2(0f, 0.5f); content.anchoredPosition = Vector2.zero;
            foreach (PortraitWidget widget in widgets) widget.transform.SetParent(content, false);

            // Host is inactive during Bind, so the original vertical native style
            // never enables with copied callbacks. Rotate its pure Image/Scrollbar
            // subtree to horizontal; local BottomToTop now maps to screen right.
            GameObject barObject = (GameObject)UnityEngine.Object.Instantiate(style.gameObject, root, false);
            barObject.SetActive(false);
            barObject.name = "Native Portrait Scrollbar";
            scrollbar = barObject.GetComponent<Scrollbar>();
            scrollbar.onValueChanged = new Scrollbar.ScrollEvent();
            Navigation navigation = scrollbar.navigation; navigation.mode = Navigation.Mode.None; scrollbar.navigation = navigation;
            RectTransform bar = (RectTransform)barObject.transform;
            bar.anchorMin = new Vector2(0f, 0.5f); bar.anchorMax = bar.anchorMin; bar.pivot = new Vector2(0.5f, 0.5f);
            float thickness = Mathf.Clamp(((RectTransform)style.transform).rect.width, 16f, 48f);
            bar.sizeDelta = new Vector2(thickness, viewWidth);
            bar.anchoredPosition = new Vector2(viewWidth * 0.5f, -Cell * 0.5f - 12f - thickness * 0.5f);
            bar.localScale = Vector3.one; bar.localRotation = Quaternion.Euler(0f, 0f, -90f);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.inertia = false; scroll.scrollSensitivity = 40f;
            scroll.horizontalScrollbar = scrollbar; scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            Rebuild();
        }

        internal void SelectIndex(int index) { pendingIndex = index; Rebuild(); }
        private void LateUpdate() { Rebuild(); }
        internal void Rebuild()
        {
            if (content == null || widgets == null) return;
            int active = 0;
            foreach (PortraitWidget widget in widgets)
            {
                if (widget == null || !widget.gameObject.activeSelf) continue;
                RectTransform rect = (RectTransform)widget.transform;
                rect.anchorMin = new Vector2(0f, 0.5f); rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f); rect.sizeDelta = new Vector2(Cell, Cell);
                rect.anchoredPosition = new Vector2(Cell * 0.5f + active * (Cell + gap), 0f);
                active++;
            }
            float width = active * Cell + Mathf.Max(0, active - 1) * gap;
            if (active != lastCount)
            {
                lastCount = active; content.sizeDelta = new Vector2(Mathf.Max(viewWidth, width), Cell);
                scrollbar.gameObject.SetActive(width > viewWidth + 0.5f);
                NativeUi.Info("UI_PORTRAIT_STRIP_REFRESH active=" + active + " viewport=" + viewWidth + "x200 contentWidth=" + width + " visibleScrollbar=" + scrollbar.gameObject.activeSelf);
            }
            if (pendingIndex >= 0 && pendingIndex < widgets.Length && widgets[pendingIndex].gameObject.activeSelf)
            {
                float maximum = Mathf.Max(0f, width - viewWidth);
                float current = -content.anchoredPosition.x;
                float left = pendingIndex * (Cell + gap), right = left + Cell;
                float destination = current;
                if (left < current) destination = left;
                else if (right > current + viewWidth) destination = right - viewWidth;
                scroll.horizontalNormalizedPosition = maximum <= 0f ? 0f : Mathf.Clamp01(destination / maximum);
                pendingIndex = -1;
            }
        }
    }
}
