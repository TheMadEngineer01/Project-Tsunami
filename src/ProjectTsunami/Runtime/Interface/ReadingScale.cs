// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// Keep the game's own typeface, stylesheet, linked text and layout engine.
using System;
using System.Reflection;
using Candlelight.UI;
using HarmonyLib;
using inXile.UI;
using inXile.UI.ObjectWheel;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTsunami.Runtime
{
    internal sealed class ReadingScale
    {
        private static int percent = 100;
        private static bool failed;
        private Harmony patch;
        private readonly IRuntimeHost host;
        private bool changing;
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo main = typeof(ConversationWindow).GetField("mainText",Fields);
        private static readonly FieldInfo printer = typeof(ConversationWindow).GetField("_nodePrinter",Fields);
        private static readonly FieldInfo more = typeof(ConversationWindow).GetField("_partialScrollMode",Fields);
        private static readonly MethodInfo buffer = typeof(ConversationNodePrinter).GetMethod("RecalculateBuffer",Fields,null,Type.EmptyTypes,null);

        private static readonly FieldInfo ready = typeof(ConversationWindow).GetField("_initialized",Fields);
        private static readonly FieldInfo transition = typeof(ConversationWindow).GetField("_transitioningNode",Fields);
        private static readonly FieldInfo effort = typeof(ConversationWindow).GetField("_showingEffort",Fields);
        private static readonly FieldInfo task = typeof(ConversationWindow).GetField("_waitingForTask",Fields);
        private static ConversationWindow measured;
        private static HyperStringWheel watching;
        private static float measuredWidth, measuredHeight, measuredScale;
        private static int settle;
        private static bool geometryDisabled;

        internal ReadingScale(IRuntimeHost logger) { host = logger; }

        internal bool Set(int size)
        {
            if (changing || size < 100 || size > 135 || failed && size != 100) return false;
            if (percent == size && !failed) return true;
            int previous = percent;
            HyperStringWheel wheel = null;
            ConversationNodePrinter owner = null;
            Anchor anchor = new Anchor();
            changing = true;
            try
            {
                ConversationWindow window = ConversationWindow.CurrentWindow;
                if (window != null && window.Active)
                {
                    if (!TryWindow(window,out wheel,out owner)) return false;
                    if (float.IsNaN(wheel.ScrollValue) || float.IsInfinity(wheel.ScrollValue)) return false;
                    anchor = Capture(wheel);
                }
                if (size != 100 && patch == null)
                {
                    var method = typeof(HyperText).GetProperty("FontSizeToUse").GetGetMethod();
                    if (method == null || method.ReturnType != typeof(int)) return false;
                    patch = new Harmony("org.jecs.projecttsunami.readability");
                    RuntimePatches.Add(patch,method,null,new HarmonyMethod(typeof(ReadingScale),"Scale"));
                }
                percent = size;
                Refresh(wheel,owner,anchor);
                if (size == 100 && patch != null) { RuntimePatches.Remove(patch); patch = null; }
                return true;
            }
            catch (Exception err)
            {
                percent = previous;
                try { Refresh(wheel,owner,anchor); } catch { failed = true; }
                if (previous == 100 && patch != null)
                {
                    try { RuntimePatches.Remove(patch); patch = null; } catch { failed = true; }
                }
                host.Log("Wellspring","Warning","TSUNAMI_READING_UNAVAILABLE " + err.GetType().Name);
                return false;
            }
            finally { changing = false; }
        }

        // The sizing proxy and visible rows are siblings. Match them together.
        private static bool Supported(HyperText label)
        {
            Transform parent = label.transform.parent;
            if (parent != null && parent.GetComponent<HyperStringWheel>() != null &&
                parent.GetComponentInParent<ConversationWindow>() != null) return true;
            return label.GetComponentInParent<ConversationText>() != null
                || label.GetComponentInParent<JournalWindow>() != null
                || label.GetComponentInParent<BaseTooltipElement>() != null;
        }

        private static bool TryWindow(ConversationWindow window, out HyperStringWheel wheel, out ConversationNodePrinter owner)
        {
            wheel = null;
            owner = null;
            if (main == null || printer == null || buffer == null || more == null || ready == null
                || transition == null || effort == null || task == null || !window.IsTopMenu()
                || !(bool)ready.GetValue(window) || (bool)transition.GetValue(window) || (bool)effort.GetValue(window)
                || (bool)task.GetValue(window) || (bool)more.GetValue(window) || window.CurrentFlowChartPlayer == null
                || CanvasUpdateRegistry.IsRebuildingLayout() || CanvasUpdateRegistry.IsRebuildingGraphics()) return false;
            wheel = main.GetValue(window) as HyperStringWheel;
            owner = printer.GetValue(window) as ConversationNodePrinter;
            return wheel != null && wheel.isActiveAndEnabled && owner != null && !wheel.IsAnimating
                && !wheel.IsScrolling && wheel.BaseWidth > 0 && wheel.BaseHeight > 0 && wheel.EntryCount <= 256;
        }

        private struct Anchor
        {
            internal float normalized, fraction;
            internal int index;
            internal StringWheel.StringWheelItem item;
        }

        // Long lines need not wrap proportionally. Keep the same leading row and
        // relative offset within it. Endpoints stay pinned to their original edge.
        private static Anchor Capture(HyperStringWheel wheel)
        {
            float raw = wheel.ScrollValue;
            var saved = new Anchor { normalized = float.IsNaN(raw) || float.IsInfinity(raw) ? 1 : Mathf.Clamp01(raw) };
            if (wheel.EntryCount == 0 || wheel.TotalHeight <= 0
                || wheel.Alignment == StringWheel.StringWheelVerticalAlignment.BottomLeft) return saved;
            int index = wheel.ClosestEntryIndex;
            if (index < 0 || index >= wheel.EntryCount) return saved;
            var item = wheel.GetItem(index);
            if (item == null || item.CalculatedHeight <= 0) return saved;
            float y = wheel.GetAnchorHeightOfItem(index) + wheel.LineHeight*.5f;
            saved.index = index;
            saved.item = item;
            saved.fraction = Mathf.Clamp01((wheel.TargetHeight-y) / item.CalculatedHeight);
            return saved;
        }

        private static float Resolve(HyperStringWheel wheel,Anchor saved)
        {
            float total = wheel.TotalHeight;
            if (total <= 0) return saved.normalized;
            float height = total*saved.normalized;
            if (saved.normalized > 0 && saved.normalized < 1 && saved.item != null && saved.index < wheel.EntryCount
                && ReferenceEquals(wheel.GetItem(saved.index),saved.item))
                height = wheel.GetAnchorHeightOfItem(saved.index)+wheel.LineHeight*.5f+saved.fraction*saved.item.CalculatedHeight;
            // Use the game's logical selection, never a pooled panel or cached label.
            var focus = wheel.LastSelectedOption;
            if (focus != null && focus.Selectable && MonoBehaviourSingleton<InputManager>.HasInstance()
                && MonoBehaviourSingleton<InputManager>.GetInstance().IsGamepadActive())
            {
                int i = wheel.GetIndex(focus.Lookup);
                if (i >= 0 && i < wheel.EntryCount && ReferenceEquals(wheel.GetItem(i),focus))
                {
                    float top = wheel.GetAnchorHeightOfItem(i)+wheel.LineHeight*.5f;
                    float low = top+Math.Min(focus.CalculatedHeight,wheel.BaseHeight)-wheel.BaseHeight;
                    height = Mathf.Clamp(height,low,top);
                }
            }
            return Mathf.Clamp01(height/total);
        }

        private static void Reflow(HyperStringWheel wheel, ConversationNodePrinter owner, Anchor anchor)
        {
            wheel.UpdateLineHeight();
            if (wheel.EntryCount == 0) return;
            wheel.OnSizeChange();
            buffer.Invoke(owner,null);
            wheel.SetScrollValue(Resolve(wheel,anchor));
        }

        private static void Refresh(HyperStringWheel wheel, ConversationNodePrinter owner, Anchor anchor)
        {
            foreach (HyperText label in UnityEngine.Object.FindObjectsOfType(typeof(HyperText)))
            {
                if (label == null || !label.isActiveAndEnabled || !Supported(label)) continue;
                // Neither the font material nor its texture changed. Dirty only
                // the text geometry and the layout metrics that depend on it.
                label.SetLayoutDirty();
                label.SetVerticesDirty();
            }
            if (wheel != null && owner != null) Reflow(wheel,owner,anchor);
        }

        // A resized root can leave the native wheel holding old item widths.
        // Wait for a stable viewport and an idle conversation, then repair only
        // a proven mismatch. No repeated scan, text extraction or choice dispatch.
        internal static void CheckGeometry(bool canvasActive)
        {
            if (geometryDisabled || failed || (percent == 100 && !canvasActive && ReferenceEquals(measured,null))) return;
            try
            {
                var window = ConversationWindow.CurrentWindow;
                if (window == null || !window.Active || main == null || !UIManager.CreatedInstance)
                { measured = null; watching = null; settle = 0; return; }
                var wheel = window == measured && watching != null && watching.isActiveAndEnabled
                    ? watching : main.GetValue(window) as HyperStringWheel;
                if (wheel == null || !wheel.isActiveAndEnabled) return;
                float w = wheel.BaseWidth, h = wheel.BaseHeight;
                var root = UIManager.Instance.RootCanvas;
                if (root == null) return;
                float scale = root.scaleFactor;
                if (measured != window || watching != wheel || measuredWidth != w || measuredHeight != h || measuredScale != scale)
                {
                    measured = window;
                    watching = wheel;
                    measuredWidth = w;
                    measuredHeight = h;
                    measuredScale = scale;
                    settle = 2;
                    return;
                }
                if (settle <= 0)
                {
                    if (percent == 100 && !canvasActive) { measured = null; watching = null; }
                    return;
                }
                if (--settle > 0) return;
                ConversationNodePrinter owner;
                if (!TryWindow(window,out wheel,out owner)) { settle = 8; return; }
                for (int i=0;i<wheel.EntryCount;i++)
                {
                    var item = wheel.GetItem(i);
                    if (item != null && Math.Abs(w-item.Padding.Left-item.Padding.Right-item.Width) > .5f)
                    { Reflow(wheel,owner,Capture(wheel)); break; }
                }
                if (percent == 100 && !canvasActive) { measured = null; watching = null; }
            }
            catch { geometryDisabled = true; measured = null; watching = null; }
        }

        private static void Scale(HyperText __instance, ref int __result)
        {
            if (percent == 100 || failed || __result <= 0 || __result > 80) return;
            try
            {
                if (__instance != null && Supported(__instance))
                    __result = Mathf.RoundToInt(__result * (percent / 100f));
            }
            catch { failed = true; }
        }

        internal void Stop()
        {
            if (percent != 100) Set(100);
            percent = 100;
            if (patch != null) { RuntimePatches.Remove(patch); patch = null; }
            failed = false;
            measured = null;
            watching = null;
            settle = 0;
            geometryDisabled = false;
        }
    }
}
