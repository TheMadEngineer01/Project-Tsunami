// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-015 / COM-006. BepInEx is the only bootstrap. UMM remains the sole mod host.

using System;
using System.IO;
using System.Reflection;
using System.Threading;
using BepInEx;
using HarmonyLib;
using ProjectTsunami.Runtime;

[assembly: AssemblyTitle("Project Tsunami Loader Coexistence")]
[assembly: AssemblyVersion("6.0.0.0")]
[assembly: AssemblyFileVersion("6.0.0.0")]

namespace ProjectTsunami.LoaderCoexistence
{
    [BepInPlugin("org.jecs.projecttsunami.bridge", "Project Tsunami Loader Coexistence", "6.0.0")]
    [BepInProcess("TidesOfNumenera.exe")]
    public sealed class Entry : BaseUnityPlugin
    {
        private const int Starting = 1, Armed = 2, Claimed = 3, Closed = 4;
        private static int state;
        private static Assembly manager;
        private static MethodInfo menu;

        private void Awake()
        {
            if (Interlocked.CompareExchange(ref state, Starting, 0) != 0)
            {
                Logger.LogError("TSUNAMI_BRIDGE_REJECTED Duplicate startup request.");
                return;
            }

            try
            {
                string root = Paths.GameRootPath;
                LoaderPolicy.Same(root, Environment.CurrentDirectory, "working directory");
                LoaderPolicy.Same(LoaderPolicy.PathAt(root, "TidesOfNumenera.exe"), Paths.ExecutablePath, "game");
                if (IntPtr.Size != 8) throw new InvalidOperationException("The x64 Mono installation is required.");
                LoaderPolicy.CheckMixedFiles(root);
                Assembly harmony = typeof(Harmony).Assembly;
                LoaderPolicy.CheckLayout("Preparing", LoaderPolicy.AssemblyNames(), harmony.GetName().Version);
                LoaderPolicy.CheckBepProvider(root, typeof(Entry).Assembly, harmony);
                StorefrontProfile.RequireSupportedBuild();
                menu = typeof(Conditionals).Assembly.GetType("MainMenu", true).GetMethod("Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (menu == null || menu.ReturnType != typeof(void) || CountStartupPatches() != 0)
                    throw new InvalidOperationException("The native menu entry is unavailable or already owned by UMM.");
                LoadPinned(root, "dnlib", new Version(3, 1, 0, 0));
                manager = LoadPinned(root, "UnityModManager", new Version(0, 33, 4, 0));

                // The native game assembly is already resident here. The stock manager's
                // Main() would wait for an assembly-load event which has already happened.
                // Use its public startup path with the same hook-selection flag as Doorstop.
                MethodInfo run = manager.GetType("UnityModManagerNet.Injector", true).GetMethod("Run",
                    BindingFlags.Static | BindingFlags.Public, null, new Type[] { typeof(bool) }, null);
                if (run == null || run.ReturnType != typeof(void))
                    throw new InvalidOperationException("UMM startup method unavailable.");
                run.Invoke(null, new object[] { true });
                LoaderPolicy.CheckBepProvider(root, typeof(Entry).Assembly, harmony);
                if (CountStartupPatches() != 1)
                    throw new InvalidOperationException("UMM did not install its single MainMenu.Awake postfix.");
                Interlocked.Exchange(ref state, Armed);
                Logger.LogInfo("TSUNAMI_BRIDGE_READY version=6.0.0 bep=5.4.23.5 umm=0.33.4 harmony=2.9.0.0 hook=MainMenu.Awake:After host=UnityModManager");
            }
            catch (Exception error)
            {
                Interlocked.Exchange(ref state, Closed);
                Logger.LogError("TSUNAMI_BRIDGE_REJECTED " + error.GetBaseException().Message);
            }
        }

        private static Assembly LoadPinned(string root, string name, Version expected)
        {
            string path = LoaderPolicy.PathAt(root, LoaderPolicy.Manager + name + ".dll");
            Assembly assembly = Assembly.LoadFrom(path);
            if (!ReferenceEquals(LoaderPolicy.Loaded(name, path, expected), assembly))
                throw new InvalidOperationException("Unexpected manager binding for " + name + ".");
            return assembly;
        }

        private static int CountStartupPatches()
        {
            Patches patches = Harmony.GetPatchInfo(menu);
            if (patches == null) return 0;
            int count = 0;
            foreach (Patch patch in patches.Postfixes)
            {
                if (patch.owner != "UnityModManager") continue;
                MethodInfo method = patch.PatchMethod;
                if (manager == null || method == null || method.DeclaringType == null ||
                    !ReferenceEquals(method.DeclaringType.Assembly, manager) ||
                    method.DeclaringType.FullName != "UnityModManagerNet.Injector" || method.Name != "Postfix_Start")
                    throw new InvalidOperationException("Unexpected owner of the UMM startup hook.");
                count++;
            }
            return count;
        }

        // Called once by the exact UMM-hosted runtime. Never starts a second panel.
        public static bool TryClaim(Assembly owner, Assembly runtime, Assembly harmony)
        {
            if (!ReferenceEquals(owner, manager) || manager == null || runtime == null ||
                !ReferenceEquals(harmony, typeof(Harmony).Assembly) || CountStartupPatches() != 1)
                return false;
            if (!ReferenceEquals(runtime, LoaderPolicy.Loaded(LoaderPolicy.Shared,
                LoaderPolicy.PathAt(Paths.GameRootPath, LoaderPolicy.Mod + LoaderPolicy.Shared + ".dll"), new Version(6, 0, 0, 0))))
                return false;
            return Interlocked.CompareExchange(ref state, Claimed, Armed) == Armed;
        }

        private void OnDestroy()
        {
            // UMM owns and manages its own startup postfix. We install no Harmony patches.
            Interlocked.Exchange(ref state, Closed);
            manager = null;
            menu = null;
        }
    }
}
