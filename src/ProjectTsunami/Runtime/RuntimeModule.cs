// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace ProjectTsunami.Runtime
{
    public interface IRuntimeHost
    {
        string LoaderName { get; }
        string ConfigurationDirectory { get; }
        void Log(string module, string level, string message);
    }

    internal abstract class RuntimeModule
    {
        internal abstract string ModuleId { get; }
        protected ModuleConfiguration Config { get; private set; }
        protected ModuleLog Logger { get; private set; }

        internal void Attach(IRuntimeHost host)
        {
            Attach(host, null);
        }

        internal void Attach(IRuntimeHost host, UnifiedPreferences preferences)
        {
            Logger = new ModuleLog(host, ModuleId);
            Config = new ModuleConfiguration(host.ConfigurationDirectory, ModuleId, preferences);
        }

        internal IEnumerable<PanelSetting> PanelSettings { get { return Config.PanelSettings; } }
        internal bool InitializationFailed { get { return Logger.HasErrors; } }
        internal abstract void Initialize();
        internal virtual void Tick() { }
        internal virtual void ApplicationQuit() { }
        internal abstract void Stop();
    }

    internal sealed class ModuleLog
    {
        private readonly IRuntimeHost host;
        private readonly string module;

        internal ModuleLog(IRuntimeHost host, string module)
        {
            this.host = host;
            this.module = module;
        }

        internal bool HasErrors { get; private set; }
        internal void LogInfo(string message) { host.Log(module, "Info", message); }
        internal void LogWarning(string message) { host.Log(module, "Warning", message); }
        internal void LogError(string message)
        {
            HasErrors = true;
            host.Log(module, "Error", message);
        }
    }

    internal sealed class Setting<T>
    {
        internal Setting(T value) { Value = value; }
        internal T Value { get; private set; }
    }

    // Both loader profiles use the October keys. Settings are read once per
    // process and users edit them while the game is closed.
    internal sealed class ModuleConfiguration
    {
        private const int MaximumBytes = 65536;
        private readonly Dictionary<string, string> entries = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly string path;
        private readonly string module;
        private readonly UnifiedPreferences preferences;
        private readonly List<PanelSetting> panelSettings = new List<PanelSetting>();

        internal ModuleConfiguration(string directory, string module, UnifiedPreferences preferences)
        {
            this.module = module;
            this.preferences = preferences;
            DirectoryPath = OrdinaryPath(directory);
            path = Path.Combine(DirectoryPath, module + ".cfg");
            if (File.Exists(path))
            {
                OrdinaryPath(path);
                Read();
            }
        }

        internal static string OrdinaryPath(string path)
        {
            string fullPath = Path.GetFullPath(path);
            for (string part = fullPath; part != null; part = Path.GetDirectoryName(part))
            {
                try
                {
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("Reparse point in Project Tsunami path: " + part);
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
            return fullPath;
        }

        internal string DirectoryPath { get; private set; }
        internal IEnumerable<PanelSetting> PanelSettings { get { return panelSettings; } }

        private void Read()
        {
            using (FileStream file = File.OpenRead(path))
            {
                if (file.Length > MaximumBytes) throw new InvalidDataException("Configuration is too large: " + path);
                byte[] bytes = new byte[(int)file.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int count = file.Read(bytes, read, bytes.Length - read);
                    if (count == 0) throw new EndOfStreamException("Configuration changed during read: " + path);
                    read += count;
                }

                string section = null;
                using (StringReader reader = new StringReader(new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF')))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                        if (line[0] == '[' && line[line.Length - 1] == ']')
                        {
                            section = line.Substring(1, line.Length - 2).Trim();
                            if (section.Length == 0) throw new InvalidDataException("Empty configuration section: " + path);
                            continue;
                        }

                        int equals = line.IndexOf('=');
                        if (section == null || equals < 1 || line.Substring(0, equals).Trim().Length == 0)
                            throw new InvalidDataException("Malformed configuration entry: " + path);
                        string key = Key(section, line.Substring(0, equals).Trim());
                        if (entries.ContainsKey(key)) throw new InvalidDataException("Duplicate configuration entry: " + path);
                        entries.Add(key, line.Substring(equals + 1).Trim());
                    }
                }
            }
        }

        private static string Key(string section, string name) { return section + "\0" + name; }

        internal Setting<bool> Bind(string section, string name, bool fallback, string description)
        {
            string raw;
            bool value = fallback;
            if (entries.TryGetValue(Key(section, name), out raw) && !bool.TryParse(raw, out value))
                throw Invalid(section, name);
            PanelSetting option = new PanelSetting(module, section, name, value);
            value = bool.Parse(Override(option));
            return new Setting<bool>(value);
        }

        internal Setting<int> Bind(string section, string name, int fallback, string description, int minimum, int maximum)
        {
            string raw;
            int value = fallback;
            if (entries.TryGetValue(Key(section, name), out raw)
                && !int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) throw Invalid(section, name);
            value = Math.Min(maximum, Math.Max(minimum, value));
            return new Setting<int>(int.Parse(Override(new PanelSetting(module, section, name, value, minimum, maximum, 1)),
                CultureInfo.InvariantCulture));
        }

        internal Setting<float> Bind(string section, string name, float fallback, string description)
        {
            string raw;
            float value = fallback;
            if (entries.TryGetValue(Key(section, name), out raw)
                && (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || float.IsNaN(value) || float.IsInfinity(value))) throw Invalid(section, name);
            bool banter = section == "Banter";
            PanelSetting option = new PanelSetting(module, section, name, value, banter ? 0.5 : 5,
                banter ? 1 : 120, banter ? 0.05 : 1);
            string overridden = Override(option);
            return new Setting<float>(overridden == option.Current ? value
                : float.Parse(overridden, CultureInfo.InvariantCulture));
        }

        private string Override(PanelSetting option)
        {
            string chosen = preferences == null || option.Protected ? option.Current : option.ReadSaved(preferences);
            if (chosen == option.Current) panelSettings.Add(option);
            else if (option.IsBoolean) panelSettings.Add(new PanelSetting(module, option.Section, option.Name, bool.Parse(chosen)));
            else panelSettings.Add(new PanelSetting(module, option.Section, option.Name,
                double.Parse(chosen, CultureInfo.InvariantCulture), option.Minimum, option.Maximum, option.Step));
            return chosen;
        }

        private InvalidDataException Invalid(string section, string name)
        {
            return new InvalidDataException("Invalid setting [" + section + "] " + name + ": " + path);
        }
    }

    internal static class RuntimePatches
    {
        internal static void Add(Harmony harmony, MethodBase original, HarmonyMethod prefix, HarmonyMethod postfix)
        {
            harmony.Patch(original, prefix, postfix, null, null);
        }

        internal static void Remove(Harmony harmony) { harmony.UnpatchAll(harmony.Id); }
    }
}
