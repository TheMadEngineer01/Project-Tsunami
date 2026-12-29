// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-015 / COM-006. Compiled into both the bridge and runtime. No static
// reference between the two, and no dependency on a manager in BepInEx-only mode.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ProjectTsunami.Runtime
{
    internal static class LoaderPolicy
    {
        internal const string BridgeName = "ProjectTsunami.LoaderCoexistence";
        internal const string BridgeType = "ProjectTsunami.LoaderCoexistence.Entry";
        internal const string BridgeFile = "BepInEx/plugins/ProjectTsunamiBridge/" + BridgeName + ".dll";
        internal const string Marker = "BepInEx/config/org.jecs.projecttsunami.coexistence.enabled";
        internal const string Mod = "Mods/ProjectTsunami/";
        internal const string Managed = "TidesOfNumenera_Data/Managed/";
        internal const string Manager = Managed + "UnityModManager/";
        internal const string Core = "BepInEx/core/";
        internal const string BepAdapter = "ProjectTsunami.BepInEx";
        internal const string UmmAdapter = "ProjectTsunami.UnityModManager";
        internal const string Shared = "ProjectTsunami.Runtime";
        internal const string Harmony = "0Harmony";
        internal const string Profile = "ProjectTsunami/5.1.0/BepInEx-5.4.23.5/UMM-0.33.4";
        private const string HarmonyXHash = "1A21CC03424FC82C3DD1346905D16494536B9595AE4162228D99FB7C285C1031";
        private const string ManagerHash = "C5ED5617457F597D7BEFB272F9FE311D7128C647FD427A114C197BEA13475239";
        private const string DnlibHash = "54C7968CFBDDA0E9FDDFA0F844D2DBEF3BB3A5A4D2D7462D5413EAC3FD0614CA";

        internal static string PathAt(string root, string file)
        {
            return Path.GetFullPath(Path.Combine(root, file));
        }

        internal static void Same(string expected, string actual, string label)
        {
            if (string.IsNullOrEmpty(actual) || !Path.IsPathRooted(actual) ||
                !string.Equals(Path.GetFullPath(expected), Path.GetFullPath(actual), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected location for " + label + ".");
        }

        private static string Hash(string root, string relative)
        {
            string path = PathAt(root, relative);
            for (DirectoryInfo dir = new DirectoryInfo(Path.GetDirectoryName(path)); dir != null; dir = dir.Parent)
                if ((dir.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                    throw new InvalidOperationException("An ordinary directory is required for " + relative + ".");
            if (!File.Exists(path) || (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidOperationException("Missing or non-ordinary file " + relative + ".");
            using (Stream stream = File.OpenRead(path))
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
        }

        private static void Pin(string root, string path, string digest)
        {
            if (!string.Equals(Hash(root, path), digest, StringComparison.Ordinal))
                throw new InvalidOperationException("Unexpected version of " + path + ".");
        }

        private static void Exclude(string root, string path)
        {
            string target = PathAt(root, path);
            if (File.Exists(target) || Directory.Exists(target))
                throw new InvalidOperationException("Conflicting file " + path + ". Restore a supported layout and restart.");
        }

        // This marker catches accidental mixing of release builds. It is not a signature.
        internal static void CheckPayload(string root)
        {
            string manifest = Profile + "\n" + Hash(root, BridgeFile) + "\n" + Hash(root, Mod + Shared + ".dll")
                + "\n" + Hash(root, Mod + UmmAdapter + ".dll") + "\n" + Hash(root, Mod + "Info.json") + "\n";
            using (SHA256 sha = SHA256.Create())
                Pin(root, Marker, BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(manifest))).Replace("-", ""));
        }

        internal static void CheckStandaloneFiles(string root)
        {
            // The standalone BepInEx plugin may run before the bridge's Awake.
            // Decline an incomplete conversion in either order, even before discovery.
            Exclude(root, Marker);
            Exclude(root, BridgeFile);
        }

        internal static void CheckMixedFiles(string root)
        {
            CheckPayload(root);
            foreach (string other in new string[] {
                "version.dll", "winmm.dll", "dinput8.dll", "doorstop.dll",
                Manager + "0Harmony.dll", Managed + "0Harmony.dll", Managed + "UnityModManager.dll",
                Managed + "dnlib.dll", Mod + "0Harmony.dll", "BepInEx/plugins/ProjectTsunami/" + BepAdapter + ".dll",
                "BepInEx/plugins/ProjectTsunami/" + Shared + ".dll" })
                Exclude(root, other);
            Pin(root, "winhttp.dll", "8C6CDBC38836DEE87E3368F5DE1994D7C0CCEBF29E4CE7ABA3C0981F9375412C");
            Pin(root, "doorstop_config.ini", "4D5C6DFA0F771C6A5B1B0C559ACA0BD0ECE7D08B08FFF894708DC3B73CE73CFC");
            Pin(root, ".doorstop_version", "75A2F501000D4FE28F74BC7EE66DAE5581959D28B6C44F0C1B0C05CD5BA261E6");
            Pin(root, Core + "BepInEx.Preloader.dll", "55D3895351A9D16B63B6F35F1C01B44AC650979E853D0BD3A442B92A082AF64F");
            Pin(root, Core + "BepInEx.dll", "8255B28902886085C578B9E427D3073C97002DB85176D2090CDEDA90EF14CE70");
            Pin(root, Core + "0Harmony.dll", HarmonyXHash);
            Pin(root, Manager + "UnityModManager.dll", ManagerHash);
            Pin(root, Manager + "dnlib.dll", DnlibHash);
            Pin(root, Manager + "Config.xml", "99AAEBA2B938D59AFD941803EF24D2DBB4D273E52EF40D371E459A581BA39A19");
        }

        // Allow exactly one recognized host. No case-insensitive collisions, retired
        // modules, or unmanaged fallback from an incomplete coexistence install.
        internal static void CheckLayout(string layout, IEnumerable<string> names, Version provider)
        {
            bool preparing = layout == "Preparing";
            bool mixed = layout == "Coexistence";
            bool bep = layout == "BepInEx";
            bool umm = layout == "UnityModManager";
            if (!preparing && !mixed && !bep && !umm)
                throw new InvalidOperationException("Unrecognized loader adapter.");
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                int count;
                counts.TryGetValue(name, out count);
                counts[name] = count + 1;
            }
            RequireCount(counts, "BepInEx", !umm);
            RequireCount(counts, "UnityModManager", umm || mixed);
            RequireCount(counts, BridgeName, preparing || mixed);
            RequireCount(counts, Shared, !preparing);
            RequireCount(counts, BepAdapter, bep);
            RequireCount(counts, UmmAdapter, umm || mixed);
            RequireCount(counts, Harmony, true);
            if (umm) RequireCount(counts, "BepInEx.Preloader", false);
            foreach (string name in new string[] { "TidesMod.Core", "TidesMod.ExpandedParty",
                "TidesMod.Coexistence", "TidesMod.CompanionContent", "TidesMod.Qualification" })
                RequireCount(counts, name, false);
            Version version = umm ? new Version(2, 2, 2, 0) : new Version(2, 9, 0, 0);
            if (!version.Equals(provider))
                throw new InvalidOperationException("A single Harmony provider at version " + version + " is required.");
        }

        private static void RequireCount(Dictionary<string, int> counts, string name, bool required)
        {
            int count;
            counts.TryGetValue(name, out count);
            if (count != (required ? 1 : 0))
                throw new InvalidOperationException("Unexpected assembly count for " + name + ": " + count + ".");
        }

        internal static List<string> AssemblyNames()
        {
            List<string> names = new List<string>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                names.Add(assembly.GetName().Name);
            return names;
        }

        internal static Assembly Loaded(string name, string expectedPath, Version expected)
        {
            Assembly found = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                AssemblyName actual = assembly.GetName();
                if (!string.Equals(actual.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                if (found != null || !expected.Equals(actual.Version))
                    throw new InvalidOperationException("Conflicting loaded assembly " + name + ".");
                Same(expectedPath, assembly.Location, name);
                found = assembly;
            }
            if (found == null) throw new InvalidOperationException("Missing loaded assembly " + name + ".");
            return found;
        }

        internal static void CheckBepProvider(string root, Assembly bridge, Assembly harmony)
        {
            Loaded("BepInEx", PathAt(root, Core + "BepInEx.dll"), new Version(5, 4, 23, 5));
            if (!ReferenceEquals(Loaded(BridgeName, PathAt(root, BridgeFile), new Version(5, 1, 0, 0)), bridge)
                || !ReferenceEquals(Loaded(Harmony, PathAt(root, Core + "0Harmony.dll"), new Version(2, 9, 0, 0)), harmony))
                throw new InvalidOperationException("Unexpected bridge or HarmonyX binding.");
        }

        internal static void RequireHost(string selected, string config, Assembly runtime, Assembly harmony)
        {
            if (selected == "Preparing") throw new InvalidOperationException("A bridge cannot host Tsunami.");
            CheckLayout(selected, AssemblyNames(), harmony.GetName().Version);
            if (selected != "Coexistence")
            {
                string basePath = selected == "BepInEx"
                    ? PathAt(config, "../..")
                    : Environment.CurrentDirectory;
                CheckStandaloneFiles(basePath);
                return;
            }
            string root = Environment.CurrentDirectory;
            Same(PathAt(root, Mod + "Config"), config, "coexistence config");
            Same(PathAt(root, Mod + Shared + ".dll"), runtime.Location, "coexistence runtime");
            CheckMixedFiles(root);
            Assembly manager = Loaded("UnityModManager", PathAt(root, Manager + "UnityModManager.dll"), new Version(0, 33, 4, 0));
            Assembly bridge = Loaded(BridgeName, PathAt(root, BridgeFile), new Version(5, 1, 0, 0));
            CheckBepProvider(root, bridge, harmony);
            MethodInfo claim = bridge.GetType(BridgeType, true).GetMethod("TryClaim", BindingFlags.Public | BindingFlags.Static,
                null, new Type[] { typeof(Assembly), typeof(Assembly), typeof(Assembly) }, null);
            if (claim == null || !true.Equals(claim.Invoke(null, new object[] { manager, runtime, harmony })))
                throw new InvalidOperationException("The Tsunami bridge is missing, inactive or already claimed.");
        }
    }
}
