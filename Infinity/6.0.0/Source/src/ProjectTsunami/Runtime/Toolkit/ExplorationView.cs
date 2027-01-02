// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using inXile.UI;
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static CanvasScaler exCanvas;
        private static Vector2 exDefaultResolution, exLastResolution;
        private static int exLiveScale = 100;
        private static bool exLostScale;
        private static Vector3 exPanTail;
        private static float exZoomTail;
        private static int exZoomFrame = -1, exPanFrame = -1;
        private static readonly FieldInfo exOffset = typeof(CameraControl).GetField("position_offset",BindingFlags.NonPublic|BindingFlags.Instance);

        private static bool ExPanHook()
        {
            return exOffset != null && exOffset.FieldType == typeof(Vector3)
                && ExHook("pan",typeof(CameraControl),"PerformPanningAndEdgeScrolling",null,"ExPanAfter");
        }

        private static bool ExZoomHook()
        {
            return ExHook("zoom",typeof(SyncCameraOrthoSettings),"SetZoomLevelDelta","ExZoomBefore",null,typeof(float))
                && ExHook("settle",typeof(CameraControl),"DoUpdate",null,"ExSettleZoom");
        }

        private static bool ExManual(CameraControl control)
        {
            return !exOpen && control != null && control == CameraControl.Instance && control.PlayerControlEnabled
                && !control.IsCameraBusy && exFocused && !GameState.Paused && ExClear()
                && !CombatInProgress() && !Windows.IsAnyWindowVisible();
        }

        // Apply only to the input delta, upstream of native bounds and camera shake.
        private static void ExPanAfter(CameraControl __instance)
        {
            if (ex.Pan == 0) return;
            try
            {
                if (!ExManual(__instance) || !__instance.PanningAllowed)
                {
                    exPanTail = Vector3.zero;
                    return;
                }
                Vector3 delta = (Vector3)exOffset.GetValue(__instance);
                if (Time.frameCount != exPanFrame+1 || Vector3.Dot(exPanTail,delta) < 0) exPanTail = Vector3.zero;
                exPanFrame = Time.frameCount;
                Vector3 total = delta + exPanTail;
                float t = ExplorationPolicy.Blend(ex.Pan,Time.unscaledDeltaTime);
                Vector3 part = total.sqrMagnitude < 0.0000001f ? total : total*t;
                exOffset.SetValue(__instance,part);
                exPanTail = total - part;
            }
            catch { ex.Pan = 0; exPanTail = Vector3.zero; exErrors++; }
        }

        private static bool ExManualZoom(CameraControl control)
        {
            return ExManual(control) && control.PlayerScrollEnabled && control.OrthoSettings != null
                && !UIManager.OwnMouseScroll && MonoBehaviourSingleton<InputManager>.HasInstance()
                && !MonoBehaviourSingleton<InputManager>.GetInstance().IsOverGui();
        }

        private static void ExZoomBefore(SyncCameraOrthoSettings __instance, ref float __0)
        {
            if (ex.Zoom == 0 || __0 == 0) return;
            try
            {
                CameraControl control = CameraControl.Instance;
                if (!ExManualZoom(control) || __instance != control.OrthoSettings)
                {
                    exZoomTail = 0;
                    return;
                }
                if (Time.frameCount != exZoomFrame+1 || exZoomTail*__0 < 0) exZoomTail = 0;
                float z = __instance.GetZoomLevel();
                float total = z-Mathf.Clamp(z-__0-exZoomTail,__instance.GetMinZoom(),__instance.GetMaxZoom());
                exZoomFrame = Time.frameCount;
                __0 = total*ExplorationPolicy.Blend(ex.Zoom,Time.unscaledDeltaTime);
                exZoomTail = total-__0;
            }
            catch { ex.Zoom = 0; exZoomTail = 0; exErrors++; }
        }

        private static void ExSettleZoom(CameraControl __instance)
        {
            if (exZoomTail == 0 || Time.frameCount == exZoomFrame) return;
            try
            {
                if (ex.Zoom == 0 || Time.frameCount != exZoomFrame+1 || !ExManualZoom(__instance))
                {
                    exZoomTail = 0;
                    return;
                }
                exZoomFrame = Time.frameCount;
                SyncCameraOrthoSettings zoom = __instance.OrthoSettings;
                float amount = Math.Abs(exZoomTail) < .0001f ? exZoomTail
                    : exZoomTail*ExplorationPolicy.Blend(ex.Zoom,Time.unscaledDeltaTime);
                zoom.SetZoomLevel(zoom.GetZoomLevel()-amount,true);
                exZoomTail -= amount;
            }
            catch { ex.Zoom = 0; exZoomTail = 0; exErrors++; }
        }

        private static readonly MethodInfo exResize = typeof(CanvasScaler).GetMethod("HandleScaleWithScreenSize",
            BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null);

        // CanvasScaler normally consumes the reference resolution in its next Update.
        // Let Unity apply it on the same edit so the raycaster and root share one scale.
        private static void ExSetReference(CanvasScaler canvas,Vector2 resolution)
        {
            canvas.referenceResolution = resolution;
            if (canvas.isActiveAndEnabled && exResize != null && !CanvasUpdateRegistry.IsRebuildingLayout()
                && !CanvasUpdateRegistry.IsRebuildingGraphics()) exResize.Invoke(canvas,null);
        }

        private static void ExRestoreCanvas()
        {
            var canvas = exCanvas;
            exLiveScale = 100;
            exCanvas = null;
            if (canvas == null || canvas.referenceResolution != exLastResolution) return;
            // If the canvas changed modes, relinquish it without applying our handler
            // to the new mode. A later switch back must not retain our preset.
            if (canvas.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                && canvas.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand && ExRoot(canvas))
                ExSetReference(canvas,exDefaultResolution);
            else canvas.referenceResolution = exDefaultResolution;
        }

        private static bool ExRoot(CanvasScaler canvas)
        {
            if (canvas == null || exResize == null || canvas.GetType() != typeof(CanvasScaler)
                || !UIManager.CreatedInstance || UIManager.Instance.CanvasScaler != canvas) return false;
            Canvas root = UIManager.Instance.RootCanvas;
            return root != null && root.gameObject == canvas.gameObject && root.isRootCanvas
                && root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera != null;
        }

        private static bool ExScalable(CanvasScaler canvas)
        {
            return ExRoot(canvas) && canvas.isActiveAndEnabled && canvas.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                && canvas.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand
                && canvas.referenceResolution.x > 0 && canvas.referenceResolution.y > 0;
        }

        private static bool ExCompatibleScale(CanvasScaler canvas)
        {
            if (!ExScalable(canvas)) return false;
            Vector2 native = new Vector2(UIManager.ReferenceResolutionWidth,UIManager.ReferenceResolutionHeight);
            return canvas.referenceResolution == (canvas == exCanvas ? exLastResolution : native);
        }

        private static void ExCanvasUpdate()
        {
            bool wasScaled = exCanvas != null;
            int width = Screen.width, height = Screen.height;
            if (ex.Ui != 100 && UIManager.CreatedInstance && UIManager.Instance.RootCanvas != null)
            {
                int display = UIManager.Instance.RootCanvas.targetDisplay;
                if (display > 0 && display < Display.displays.Length)
                {
                    width = Display.displays[display].renderingWidth;
                    height = Display.displays[display].renderingHeight;
                }
            }
            int scale = ExplorationPolicy.EffectiveCanvas(PreviewScale17(),width,height);
            if (scale == 100 || !UIManager.CreatedInstance || !ExStandard()
                || Windows.IsWindowActiveInHierarchy(typeof(MovieWindow))
                // The full inventory occupies the native reference frame. Expand fits its
                // limiting axis exactly. An enlarged root crops portraits and drag targets.
                // Relinquish only our zoom here. The saved preference resumes on close.
                || scale > 100 && Windows.IsWindowActiveInHierarchy(typeof(InventoryWindow)))
            {
                if (!ReferenceEquals(exCanvas,null)) ExRestoreCanvas();
            }
            else ExApplyCanvas(UIManager.Instance.CanvasScaler,scale);
            ReadingScale.CheckGeometry(wasScaled || exCanvas != null);
        }

        private static void ExApplyCanvas(CanvasScaler canvas,int scale)
        {
            if (canvas != exCanvas) ExRestoreCanvas();
            if (!ExScalable(canvas))
            {
                if (!ReferenceEquals(exCanvas,null)) ExRestoreCanvas();
                return;
            }
            if (exLostScale) return;
            if (!ExCompatibleScale(canvas))
            {
                // Respect a pre-existing override as well as a later ownership change.
                exLostScale = true;
                exCanvas = null;
                exLiveScale = 100;
                return;
            }
            if (exLiveScale == scale) return;
            if (exCanvas == null)
            {
                exCanvas = canvas;
                exDefaultResolution = canvas.referenceResolution;
            }
            exLastResolution = exDefaultResolution * (100f / scale);
            ExSetReference(canvas,exLastResolution);
            exLiveScale = scale;
        }

        private void ExDisplayMenu()
        {
            CameraSmoothing17();
            See(T("exResolution"),N(Screen.width)+" × "+N(Screen.height)+" · "+(Screen.fullScreen ? T("exFull") : T("exWindow")));
            if (UIManager.CreatedInstance && ExScalable(UIManager.Instance.CanvasScaler))
            {
                bool compatible = ExCompatibleScale(UIManager.Instance.CanvasScaler);
                if (!compatible && ex.Ui == 100) See(T("exScale"),T("exExternal"));
                else ExSetting("Scale",delegate {return ex.Ui == 0 ? 0 : (ex.Ui-80)/5;},
                    delegate(int n){ previewOwner17=null;zoomStatus17="";ex.Ui = n == 0 ? 0 : 80+n*5; exLostScale = false; ExCanvasUpdate(); },
                    compatible ? 0 : 4,compatible ? 7 : 4,ex.Ui == 100 ? 0 : 4,N(exLiveScale)+"% · "+T("exPresets"),"interface",
                    delegate {return UIManager.CreatedInstance && ExScalable(UIManager.Instance.CanvasScaler)
                        && (!compatible || ExCompatibleScale(UIManager.Instance.CanvasScaler));});
                if (exLostScale && ex.Ui != 100) See(T("exScale"),T("exExternal"));
            }
            else See(T("exScale"),T("unavailable"));
            See(T("exType"),T("exSizeHelp"));
            See(T("exState"),ExplorationStatus());
        }
    }
}
