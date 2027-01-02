// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    public static class TsunamiRuntime
    {
        public const string Version = "6.0.0";
        private static int attempted;

        public static bool Start(IRuntimeHost host)
        {
            if (host == null) throw new ArgumentNullException("host");
            if (Interlocked.CompareExchange(ref attempted, 1, 0) != 0)
            {
                host.Log("Tideforge", "Error", "Project Tsunami has already attempted startup in this process. Restart the game.");
                return false;
            }

            RuntimeDriver driver = null;
            GameObject owner = null;
            try
            {
                if (!Path.IsPathRooted(host.ConfigurationDirectory))
                    throw new InvalidOperationException("The configuration directory must be absolute.");

                // TSU-015 / COM-006. A mixed process needs the verified, opt-in bridge.
                host.Log("Tideforge","Info","TSUNAMI_START_CHECK version="+Version+" loader="+host.LoaderName);
                LoaderPolicy.RequireHost(host.LoaderName, host.ConfigurationDirectory,
                    typeof(TsunamiRuntime).Assembly, typeof(HarmonyLib.Harmony).Assembly);
                StorefrontProfile.RequireSupportedBuild();
                if (!InfinityToolkit.Hub.Accept("Tsunami"))
                    throw new InvalidOperationException("Infinity could not verify this Torment installation and its managed assemblies.");
                host.Log("Tideforge", "Info", "TSUNAMI_LOADER_READY version=" + Version + " loader=" + host.LoaderName
                    + " harmony=" + typeof(HarmonyLib.Harmony).Assembly.GetName().Version);

                owner = new GameObject("Project Tsunami Runtime");
                UnityEngine.Object.DontDestroyOnLoad(owner);
                driver = owner.AddComponent<RuntimeDriver>();
                driver.InitializeModules(new RuntimeLog(host));
                return true;
            }
            catch (Exception error)
            {
                host.Log("Tideforge", "Error", "TSUNAMI_START_FAILED " + error);
                if (driver != null) driver.StopModules();
                if (owner != null) UnityEngine.Object.Destroy(owner);
                return false;
            }
        }

    }

    public sealed class RuntimeDriver : MonoBehaviour
    {
        private IRuntimeHost host;
        private RuntimeModule[] modules;
        private int initialized;
        private UnifiedPanel panel;
        private bool panelFaulted, infinityStarted, infinityFault;

        internal void InitializeModules(RuntimeLog runtimeHost)
        {
            host = runtimeHost;
            UnifiedPreferences preferences = new UnifiedPreferences(host.ConfigurationDirectory);
            string preferenceError = preferences.Load();
            if (preferenceError != null) host.Log("Wellspring", "Warning", "TSUNAMI_PREFERENCES_FALLBACK " + preferenceError);
            modules = new RuntimeModule[] {
                new TidesMod.Core.Plugin(),
                new TidesMod.ExpandedParty.Plugin(),
                new TidesMod.Coexistence.Plugin(),
                new TidesMod.CompanionContent.Plugin()
            };

            // Read all configuration files before installing patches. Each module validates its typed settings.
            foreach (RuntimeModule module in modules) module.Attach(host, preferences);
            for (int i = 0; i < modules.Length; i++)
            {
                RuntimeModule module = modules[i];
                // Include the current module in rollback if initialization fails.
                initialized = i + 1;
                module.Initialize();
                if (module.InitializationFailed)
                    throw new InvalidOperationException("A required module failed startup: " + module.ModuleId);
                host.Log("Tideforge", "Info", "TSUNAMI_MODULE_INITIALIZED id=" + module.ModuleId);
            }
            host.Log("Wellspring", "Info", "TSUNAMI_CONFIGURATION_READY profiles=4 loadPolicy=restart-only");
            try
            {
                panel = new UnifiedPanel(preferences, runtimeHost, modules, preferenceError);
                infinityStarted = true;
                CastoffBridge.Begin(runtimeHost,panel);
                host.Log("Wellspring", "Info", "TSUNAMI_PANEL_READY hotkey=" + panel.Chord());
            }
            catch (Exception error) { DisablePanel(error); }
        }

        private void OnApplicationFocus(bool focused) { NativeToolkit.ExplorationFocus(focused); if (!focused) EnemyTurns.Tick(true); }

        private void Update()
        {
            for (int i = 0; i < initialized; i++) modules[i].Tick();
            if (panel == null || panelFaulted) return;
            if (!infinityFault)
            {
                try { if (CastoffBridge.Tick(panel,host)) return; }
                catch (Exception)
                {
                    infinityFault = true;
                    EnemyTurns.End();
                    UnifiedPanel.StopAdditions();
                    panel.LeaveHub();
                    host.Log("Wellspring", "Warning", "Infinity input controls unavailable. Original panel remains available.");
                }
            }
            try { panel.Tick(); }
            catch (Exception error) { DisablePanel(error); }
        }

        private void OnGUI()
        {
            if (panel == null || panelFaulted) return;
            if (!infinityFault)
            {
                try { InfinityToolkit.Hub.Draw(); }
                catch (ExitGUIException) { throw; }
                catch (Exception)
                {
                    infinityFault = true;
                    EnemyTurns.End();
                    UnifiedPanel.StopAdditions();
                    panel.LeaveHub();
                    host.Log("Wellspring", "Warning", "Infinity overlay unavailable. Original panel remains available.");
                }
            }
            try { panel.Draw(); }
            catch (ExitGUIException) { throw; }
            catch (Exception error) { DisablePanel(error); }
        }

        private void DisablePanel(Exception error)
        {
            EnemyTurns.End();
            panelFaulted = true;
            host.Log("Wellspring", "Error", "TSUNAMI_PANEL_FAILED " + error);
            StopPanel();
        }

        private void StopPanel()
        {
            if (panel == null) return;
            UnifiedPanel closing = panel;
            panel = null;
            try { closing.Stop(); }
            catch (Exception error) { host.Log("Wellspring", "Error", "TSUNAMI_PANEL_STOP_FAULT " + error); }
        }

        private void OnApplicationQuit()
        {
            for (int i = initialized - 1; i >= 0; i--)
            {
                try { modules[i].ApplicationQuit(); }
                catch (Exception error) { host.Log("Wellspring", "Error", "TSUNAMI_QUIT_FAULT " + modules[i].ModuleId + " " + error); }
            }
            StopModules();
        }

        private void OnDestroy() { StopModules(); }

        internal void StopModules()
        {
            if (infinityStarted)
            {
                infinityStarted = false;
                try { CastoffBridge.End(); } catch (Exception) { host.Log("Wellspring","Warning","Infinity shutdown incomplete."); }
            }
            StopPanel();
            while (initialized > 0)
            {
                RuntimeModule module = modules[--initialized];
                try { module.Stop(); }
                catch (Exception error) { host.Log("Wellspring", "Error", "TSUNAMI_STOP_FAULT " + module.ModuleId + " " + error); }
            }
        }
    }
}
