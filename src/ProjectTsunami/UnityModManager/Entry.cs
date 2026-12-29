// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using UnityEngine;
using Manager = UnityModManagerNet.UnityModManager;

namespace ProjectTsunami.UnityModManager
{
    public static class Entry
    {
        private const string RuntimeAssemblyName = "ProjectTsunami.Runtime";
        private const string RuntimeFileName = RuntimeAssemblyName + ".dll";
        private const string ManagerHash = "C5ED5617457F597D7BEFB272F9FE311D7128C647FD427A114C197BEA13475239";
        private const string HarmonyHash = "9611251F080E4855CD9D5FA54B5E56034DF25B70B374C49BA09550B08A1BF875";

        public static bool Load(Manager.ModEntry entry)
        {
            if (entry == null || entry.Logger == null)
                return false;

            try
            {
                string modPath = RequireOrdinaryDirectory(entry.Path);
                string configPath = Path.Combine(modPath, "Config");
                if (File.Exists(configPath))
                    throw new InvalidOperationException("The configuration directory path is occupied by a file.");
                if (Directory.Exists(configPath))
                    RequireOrdinaryDirectory(configPath);

                bool mixed = VerifyLoader();
                Assembly runtime = BindRuntime(modPath);
                ResolveEventHandler resolver = delegate(object sender, ResolveEventArgs args)
                {
                    return string.Equals(args.Name, runtime.FullName, StringComparison.Ordinal) ? runtime : null;
                };

                // UMM 0.33.4 may load the adapter from its generated .cache
                // through Assembly.LoadFile. Bind only the inspected sibling
                // runtime during startup, even if ordinary sibling probing fails.
                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                bool started;
                try
                {
                    started = StartRuntime(entry, configPath, mixed);
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }

                if (!started)
                    return false;

                entry.OnToggle = RequireRestartForDisable;
                entry.OnUnload = RequireRestartForUnload;
                entry.Logger.Log("Project Tsunami is loaded through Unity Mod Manager. Configuration changes and removal take effect after restart.");
                return true;
            }
            catch (Exception error)
            {
                entry.Logger.Error("Project Tsunami could not start: " + error.GetBaseException().Message);
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool StartRuntime(Manager.ModEntry entry, string configPath, bool mixed)
        {
            return Runtime.TsunamiRuntime.Start(new ModManagerHost(entry, configPath, mixed));
        }

        private static bool VerifyLoader()
        {
            Assembly manager = typeof(Manager).Assembly;
            string expectedManagerPath = Path.Combine(Application.dataPath, "Managed");
            expectedManagerPath = Path.Combine(expectedManagerPath, "UnityModManager");
            expectedManagerPath = Path.Combine(expectedManagerPath, "UnityModManager.dll");
            if (!SamePath(manager.Location, expectedManagerPath)
                || !new Version(0, 33, 4, 0).Equals(manager.GetName().Version)
                || !string.Equals(HashOrdinaryFile(expectedManagerPath), ManagerHash, StringComparison.Ordinal))
                throw new InvalidOperationException("The pinned, local Unity Mod Manager 0.33.4 installation is required.");

            Assembly harmony = null;
            bool bep = false, bridge = false, preloader = false;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (NameIs(name, "BepInEx")) bep = true;
                if (NameIs(name, "BepInEx.Preloader")) preloader = true;
                if (NameIs(name, "ProjectTsunami.LoaderCoexistence")) bridge = true;
                if (NameIs(name, "ProjectTsunami.BepInEx")
                    || NameIs(name, "TidesMod.Core") || NameIs(name, "TidesMod.ExpandedParty")
                    || NameIs(name, "TidesMod.Coexistence") || NameIs(name, "TidesMod.CompanionContent"))
                    throw new InvalidOperationException("A conflicting Tsunami adapter or legacy module is active.");
                if (!NameIs(name, "0Harmony"))
                    continue;
                if (harmony != null)
                    throw new InvalidOperationException("Multiple Harmony 2 assemblies are active in this process.");
                harmony = assembly;
            }

            // TSU-015. The runtime rechecks the bridge handshake and exact shared provider.
            if (bep || preloader || bridge)
            {
                if (!bep || !bridge || harmony == null || !new Version(2, 9, 0, 0).Equals(harmony.GetName().Version))
                    throw new InvalidOperationException("Mixed loaders require the Tsunami coexistence package and one shared HarmonyX.");
                return true;
            }
            string expectedHarmonyPath = Path.Combine(Path.GetDirectoryName(expectedManagerPath), "0Harmony.dll");
            if (harmony == null || !SamePath(harmony.Location, expectedHarmonyPath)
                || !new Version(2, 2, 2, 0).Equals(harmony.GetName().Version)
                || !string.Equals(HashOrdinaryFile(expectedHarmonyPath), HarmonyHash, StringComparison.Ordinal))
                throw new InvalidOperationException("Unity Mod Manager's pinned legacy Harmony 2.2.2 provider is required.");
            return false;
        }

        private static Assembly BindRuntime(string modPath)
        {
            string path = Path.Combine(modPath, RuntimeFileName);
            string before = HashOrdinaryFile(path);
            AssemblyName reference = null;
            foreach (AssemblyName name in typeof(Entry).Assembly.GetReferencedAssemblies())
            {
                if (!NameIs(name.Name, RuntimeAssemblyName))
                    continue;
                if (reference != null)
                    throw new InvalidOperationException("The adapter declares duplicate runtime dependencies.");
                reference = name;
            }

            if (reference == null
                || !string.Equals(AssemblyName.GetAssemblyName(path).FullName, reference.FullName, StringComparison.Ordinal))
                throw new InvalidOperationException("The packaged runtime does not match the assembly referenced by this adapter.");

            Assembly runtime = FindBoundRuntime(path, reference);
            if (runtime == null)
            {
                Assembly.LoadFrom(path);
                runtime = FindBoundRuntime(path, reference);
            }
            if (runtime == null || !string.Equals(before, HashOrdinaryFile(path), StringComparison.Ordinal))
                throw new InvalidOperationException("The runtime file changed or could not be bound to its packaged location.");
            return runtime;
        }

        private static Assembly FindBoundRuntime(string path, AssemblyName reference)
        {
            Assembly result = null;
            foreach (Assembly candidate in AppDomain.CurrentDomain.GetAssemblies())
            {
                AssemblyName name = candidate.GetName();
                if (!NameIs(name.Name, RuntimeAssemblyName))
                    continue;
                if (result != null || !SamePath(candidate.Location, path)
                    || !string.Equals(name.FullName, reference.FullName, StringComparison.Ordinal))
                    throw new InvalidOperationException("A different or duplicate Project Tsunami runtime is already loaded.");
                result = candidate;
            }
            return result;
        }

        private static string RequireOrdinaryDirectory(string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory))
                throw new InvalidOperationException("A fully qualified mod directory is required.");
            DirectoryInfo current = new DirectoryInfo(Path.GetFullPath(directory));
            string normalized = current.FullName;
            while (current != null)
            {
                if ((File.GetAttributes(current.FullName) & (FileAttributes.ReparsePoint | FileAttributes.Directory))
                    != FileAttributes.Directory)
                    throw new InvalidOperationException("Mod and dependency paths must use ordinary directories.");
                current = current.Parent;
            }
            return normalized;
        }

        private static string HashOrdinaryFile(string path)
        {
            RequireOrdinaryDirectory(Path.GetDirectoryName(path));
            if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                throw new InvalidOperationException("Mod and dependency paths must use ordinary files.");
            using (FileStream input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", string.Empty);
        }

        private static bool SamePath(string left, string right)
        {
            return !string.IsNullOrEmpty(left)
                && string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }

        private static bool NameIs(string actual, string expected)
        {
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool RequireRestartForDisable(Manager.ModEntry entry, bool enabled)
        {
            if (enabled)
                return true;
            entry.Logger.Warning("Close the game before disabling Project Tsunami. Keep expanded-party saves for use with the enabled mod.");
            return false;
        }

        private static bool RequireRestartForUnload(Manager.ModEntry entry)
        {
            entry.Logger.Warning("Close the game before updating or removing Project Tsunami.");
            return false;
        }

        private sealed class ModManagerHost : Runtime.IRuntimeHost
        {
            private readonly Manager.ModEntry entry;
            private readonly string configPath;
            private readonly bool mixed;

            internal ModManagerHost(Manager.ModEntry entry, string configPath, bool mixed)
            {
                this.entry = entry;
                this.configPath = configPath;
                this.mixed = mixed;
            }

            public string LoaderName { get { return mixed ? "Coexistence" : "UnityModManager"; } }

            public string ConfigurationDirectory { get { return configPath; } }

            public void Log(string module, string level, string message)
            {
                string text = "[" + module + "] " + message;
                if (string.Equals(level, "Error", StringComparison.OrdinalIgnoreCase))
                    entry.Logger.Error(text);
                else if (string.Equals(level, "Warning", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(level, "Warn", StringComparison.OrdinalIgnoreCase))
                    entry.Logger.Warning(text);
                else
                    entry.Logger.Log(text);
            }
        }
    }
}

