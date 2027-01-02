// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ProjectTsunami.Runtime
{
    internal sealed class UnifiedPreferences
    {
        internal const string FileName = "ProjectTsunami.settings";
        private const int MaximumBytes = 65536;
        private readonly string directory;
        internal string RootDirectory { get { return directory; } }
        private Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);

        internal UnifiedPreferences(string path)
        {
            directory = ModuleConfiguration.OrdinaryPath(path);
        }

        internal string Load()
        {
            string path = Path.Combine(directory, FileName);
            try
            {
                using (FileStream input = OpenOrdinary(path))
                {
                    if (input == null) return null;
                    string data = ReadUtf8(input, MaximumBytes);
                    Dictionary<string, string> observed = new Dictionary<string, string>(StringComparer.Ordinal);
                    using (StringReader reader = new StringReader(data))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (line.Length == 0 || line[0] == '#') continue;
                            int equal = line.IndexOf('=');
                            if (equal < 1 || equal == line.Length - 1)
                                throw new InvalidDataException("Invalid unified configuration entry.");
                            string key = line.Substring(0, equal);
                            string value = line.Substring(equal + 1);
                            if (!ValidKey(key) || !ValidValue(value) || observed.ContainsKey(key))
                                throw new InvalidDataException("Invalid or repeated unified configuration key.");
                            observed.Add(key, value);
                        }
                    }
                    values = observed;
                }
                return null;
            }
            catch (IOException failure) { return failure.Message; }
            catch (InvalidDataException failure) { return failure.Message; }
            catch (UnauthorizedAccessException failure) { return failure.Message; }
            catch (DecoderFallbackException failure) { return failure.Message; }
        }

        internal string Read(string key, string fallback)
        {
            string value;
            return values.TryGetValue(key, out value) ? value : fallback;
        }

        internal void Save(IDictionary<string, string> changes)
        {
            SortedDictionary<string, string> next = new SortedDictionary<string, string>(values, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> item in changes)
            {
                if (!ValidKey(item.Key) || !ValidValue(item.Value))
                    throw new InvalidDataException("Invalid unified configuration value.");
                next[item.Key] = item.Value;
            }
            StringBuilder data = new StringBuilder("# Project Tsunami\n");
            foreach (KeyValuePair<string, string> item in next)
                data.Append(item.Key).Append('=').Append(item.Value).Append('\n');
            byte[] bytes = new UTF8Encoding(false, true).GetBytes(data.ToString());
            if (bytes.Length > MaximumBytes) throw new InvalidDataException("Unified configuration exceeds its size limit.");

            Directory.CreateDirectory(ModuleConfiguration.OrdinaryPath(directory));
            string path = ModuleConfiguration.OrdinaryPath(Path.Combine(directory, FileName));
            string temporary = Path.Combine(directory, ".tsunami-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(bytes, 0, bytes.Length);
                ModuleConfiguration.OrdinaryPath(path);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                values = new Dictionary<string, string>(next, StringComparer.Ordinal);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        internal static FileStream OpenOrdinary(string path)
        {
            string full = ModuleConfiguration.OrdinaryPath(path);
            try
            {
                FileAttributes attributes = File.GetAttributes(full);
                if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                    throw new InvalidDataException("Expected an ordinary Project Tsunami file.");
                return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        internal static string ReadUtf8(Stream input, int maximum)
        {
            byte[] bytes = new byte[maximum + 1];
            int total = 0;
            while (total < bytes.Length)
            {
                int read = input.Read(bytes, total, bytes.Length - total);
                if (read == 0) break;
                total += read;
            }
            if (total > maximum) throw new InvalidDataException("Project Tsunami input exceeded its byte limit.");
            return new UTF8Encoding(false, true).GetString(bytes, 0, total).TrimStart('\uFEFF');
        }

        internal static bool ValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 140) return false;
            foreach (char character in key)
                if (!((character >= 'A' && character <= 'Z') || (character >= 'a' && character <= 'z')
                    || (character >= '0' && character <= '9') || character == '.' || character == '-')) return false;
            return true;
        }

        private static bool ValidValue(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 100) return false;
            foreach (char character in value)
                if (!(character >= 32 && character <= 126) || character == '=') return false;
            return true;
        }
    }

    internal sealed class PanelSetting
    {
        internal readonly string Module, Section, Name, Key, Current;
        internal readonly double Minimum, Maximum, Step;
        internal readonly bool IsBoolean;
        internal bool Protected { get { return Module == "org.jecs.tidesmod.core"; } }

        internal PanelSetting(string module, string section, string name, bool value)
            : this(module, section, name, value ? "true" : "false", 0, 1, 1, true) { }

        internal PanelSetting(string module, string section, string name, double value, double min, double max, double step)
            : this(module, section, name, value.ToString("0.##", CultureInfo.InvariantCulture), min, max, step, false) { }

        private PanelSetting(string module, string section, string name, string current, double min, double max, double step, bool boolean)
        {
            Module = module;
            Section = section;
            Name = name;
            Key = module + "." + section + "." + name;
            Current = current;
            Minimum = min;
            Maximum = max;
            Step = step;
            IsBoolean = boolean;
        }

        internal string ReadSaved(UnifiedPreferences preferences)
        {
            string value;
            return TryNormalize(preferences.Read(Key, Current), out value) ? value : Current;
        }

        internal bool TryNormalize(string raw, out string value)
        {
            value = null;
            if (IsBoolean)
            {
                bool parsed;
                if (!bool.TryParse(raw, out parsed)) return false;
                value = parsed ? "true" : "false";
                return true;
            }
            double number;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                || double.IsNaN(number) || double.IsInfinity(number)
                || number < Minimum || number > Maximum || (Step == 1 && Math.Floor(number) != number)) return false;
            value = number.ToString("0.##", CultureInfo.InvariantCulture);
            return true;
        }
    }
}
