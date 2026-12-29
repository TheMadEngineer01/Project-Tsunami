// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using ProjectTsunami.Runtime;
using System;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace TidesMod.Core
{
    // Qualification instrumentation only. This plugin changes no game state or saves.
    internal sealed class Plugin : RuntimeModule
    {
        internal override string ModuleId { get { return PluginId; } }
        public const string PluginId = "org.jecs.tidesmod.core";
        public const string PluginName = "TidesMod Core";
        public const string PluginVersion = "0.1.1";
        private static ModuleLog probeLog;
        private static bool probeObserved;
        private Harmony harmony;
        private Setting<bool> coreEnabled;
        private Setting<bool> qualificationProbe;
        private Setting<bool> saveLoadDiagnostics;
        private Setting<bool> captureScreenshot;
        private Setting<float> screenshotDelay;
        private DateTime screenshotDueAt;
        private DateTime screenshotCheckDueAt;
        private string screenshotPath;
        private bool screenshotRequested;
        private bool screenshotChecked;
        private bool screenshotTimerInitialized;

        internal override void Initialize()
        {
            coreEnabled = Config.Bind("General", "Enabled", true,
                "Enable Core qualification instrumentation. Restart the game after changing this setting.");
            qualificationProbe = Config.Bind("Diagnostics", "QualificationProbe", true,
                "Install a harmless postfix on the game's UIManager.Update and log its first execution. No game state is changed.");
            saveLoadDiagnostics = Config.Bind("Diagnostics", "SaveLoadDiagnostics", true,
                "Observe the game's save/load start and completion notifications. Records actual success flags; never initiates or alters a save/load.");
            captureScreenshot = Config.Bind("Diagnostics", "CaptureQualificationScreenshot", false,
                "Opt in to one engine-rendered screenshot beneath this project's logs/runtime. Useful if desktop capture cannot see this game.");
            screenshotDelay = Config.Bind("Diagnostics", "ScreenshotDelaySeconds", 20f,
                "Delay from plugin initialization before the optional screenshot; clamped to 5-120 seconds.");
            Logger.LogInfo("CORE_LOADED version=" + PluginVersion + " runtime=" + Environment.Version
                + " unity=" + UnityEngine.Application.unityVersion);
            if (!coreEnabled.Value)
            {
                Logger.LogInfo("CORE_DISABLED No Harmony patches installed.");
                return;
            }
            if (!qualificationProbe.Value)
            {
                Logger.LogInfo("PROBE_DISABLED No Harmony patches installed.");
                return;
            }
            try
            {
                Type targetType = AccessTools.TypeByName("inXile.UI.UIManager");
                MethodInfo target = targetType == null ? null : AccessTools.DeclaredMethod(targetType, "Update", Type.EmptyTypes);
                if (target == null || target.IsStatic || target.ReturnType != typeof(void) || target.GetMethodBody() == null)
                    throw new MissingMethodException("Expected instance void inXile.UI.UIManager.Update() with a managed body.");
                probeLog = Logger;
                harmony = new Harmony(PluginId);
                RuntimePatches.Add(harmony, target, null, new HarmonyMethod(typeof(Plugin), "ObserveUiUpdate"));
                Logger.LogInfo("HARMONY_PATCH_INSTALLED target=" + target.DeclaringType.FullName + "." + target.Name
                    + " harmony=" + typeof(Harmony).Assembly.GetName().Version);
                if (saveLoadDiagnostics.Value)
                {
                    PatchNotification("NotifyStartSaving", Type.EmptyTypes, "ObserveSaveStarted");
                    PatchNotification("NotifySavingComplete", new Type[] { typeof(bool) }, "ObserveSaveComplete");
                    PatchNotification("NotifyStartLoading", Type.EmptyTypes, "ObserveLoadStarted");
                    PatchNotification("NotifyLoadingDataComplete", new Type[] { typeof(bool) }, "ObserveLoadComplete");
                    Logger.LogInfo("SAVE_LOAD_DIAGNOSTICS_INSTALLED notifications=4 stateChanges=false");
                }
            }
            catch (Exception error)
            {
                Logger.LogError("QUALIFICATION_FAULT Could not install the no-op game probe: " + error);
                if (harmony != null) RuntimePatches.Remove(harmony);
            }
        }

        private void PatchNotification(string methodName, Type[] arguments, string observer)
        {
            Type notificationType = AccessTools.TypeByName("InXile.SaveLoad.SaveLoadExecutor");
            MethodInfo method = notificationType == null ? null : AccessTools.DeclaredMethod(notificationType, methodName, arguments);
            if (method == null || !method.IsStatic || method.ReturnType != typeof(void) || method.GetMethodBody() == null)
                throw new MissingMethodException("Expected static void InXile.SaveLoad.SaveLoadExecutor." + methodName);
            RuntimePatches.Add(harmony, method, null, new HarmonyMethod(typeof(Plugin), observer));
        }

        private static void ObserveSaveStarted() { probeLog.LogInfo("SAVE_STARTED notification=SaveLoadExecutor.NotifyStartSaving"); }
        private static void ObserveSaveComplete(bool __0) { probeLog.LogInfo("SAVE_COMPLETED success=" + __0); }
        private static void ObserveLoadStarted() { probeLog.LogInfo("LOAD_STARTED notification=SaveLoadExecutor.NotifyStartLoading"); }
        private static void ObserveLoadComplete(bool __0) { probeLog.LogInfo("LOAD_DATA_COMPLETED success=" + __0 + " scope=deserializationNotification"); }

        internal override void Tick()
        {
            if (!coreEnabled.Value || !captureScreenshot.Value) return;
            // Awake can run from the early BepInEx Application cctor hook, before
            // Unity's native Time subsystem exists. Start the diagnostic timer only
            // after Unity invokes Update, and use the managed clock throughout.
            if (!screenshotTimerInitialized)
            {
                screenshotTimerInitialized = true;
                float delay = Math.Max(5f, Math.Min(120f, screenshotDelay.Value));
                screenshotDueAt = DateTime.UtcNow.AddSeconds(delay);
                Logger.LogInfo("SCREENSHOT_SCHEDULED delaySeconds=" + delay + " phase=Update");
                return;
            }
            if (!screenshotRequested && DateTime.UtcNow >= screenshotDueAt)
            {
                screenshotRequested = true;
                try
                {
                    string directory = ModuleConfiguration.OrdinaryPath(Path.Combine(Config.DirectoryPath, "Evidence"));
                    Directory.CreateDirectory(directory);
                    screenshotPath = Path.Combine(directory, "core-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ") + ".png");
                    UnityEngine.Application.CaptureScreenshot(screenshotPath);
                    screenshotCheckDueAt = DateTime.UtcNow.AddSeconds(5);
                    Logger.LogInfo("SCREENSHOT_REQUESTED path=" + screenshotPath);
                }
                catch (Exception error)
                {
                    screenshotChecked = true;
                    Logger.LogError("SCREENSHOT_FAULT " + error);
                }
            }
            if (screenshotRequested && !screenshotChecked && DateTime.UtcNow >= screenshotCheckDueAt)
            {
                screenshotChecked = true;
                if (File.Exists(screenshotPath))
                    Logger.LogInfo("SCREENSHOT_WRITTEN path=" + screenshotPath + " bytes=" + new FileInfo(screenshotPath).Length);
                else
                    Logger.LogWarning("SCREENSHOT_NOT_FOUND path=" + screenshotPath + "; capture request alone does not prove a valid image.");
            }
        }

        // A void postfix with no arguments cannot replace the result, skip the original,
        // or write its arguments. Logging happens once, after the actual game callback.
        private static void ObserveUiUpdate()
        {
            if (probeObserved) return;
            probeObserved = true;
            probeLog.LogInfo("HARMONY_PATCH_EXECUTED target=inXile.UI.UIManager.Update count=1 gameStateUnchanged=true");
        }

        internal override void ApplicationQuit()
        {
            Logger.LogInfo("CORE_APPLICATION_QUIT probeObserved=" + probeObserved);
        }

        internal override void Stop()
        {
            if (harmony != null)
            {
                RuntimePatches.Remove(harmony);
                Logger.LogInfo("CORE_UNPATCHED owner=" + PluginId);
            }
            probeLog = null;
        }
    }
}
