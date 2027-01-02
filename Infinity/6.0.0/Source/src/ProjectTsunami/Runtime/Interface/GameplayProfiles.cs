// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-013, COM-002/007/008/009. Strict, portable, gameplay-only snapshots.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class GameplayProfiles
    {
        private const string Header = "# Project Tsunami gameplay 2";
        private const string Extension = ".tsunami";
        private readonly string directory;
        private readonly Dictionary<string,PanelSetting> allowed = new Dictionary<string,PanelSetting>(StringComparer.Ordinal);
        internal GameplayProfiles(string root, IEnumerable<PanelSetting> options)
        {
            directory = Path.Combine(root,"Profiles");
            foreach (PanelSetting setting in options)
                if (!setting.Protected) allowed.Add(setting.Key,setting);
        }

        internal static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 32 || name != name.Trim() || name[0] == '-') return false;
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && c != ' ' && c != '-' && c != '_') return false;
            string upper = name.ToUpperInvariant();
            if (upper == "CON" || upper == "NUL" || upper == "AUX" || upper == "PRN") return false;
            return !(upper.Length == 4 && (upper.StartsWith("COM",StringComparison.Ordinal)
                || upper.StartsWith("LPT",StringComparison.Ordinal)) && (char.IsDigit(upper[3]) || "¹²³".IndexOf(upper[3]) >= 0));
        }

        private string FileFor(string name)
        {
            if (!ValidName(name)) throw new InvalidDataException();
            return ModuleConfiguration.OrdinaryPath(Path.Combine(directory, name + Extension));
        }

        internal string[] List()
        {
            string path = ModuleConfiguration.OrdinaryPath(directory);
            if (!Directory.Exists(path)) return new string[0];
            var names = new List<string>();
            foreach (string file in Directory.GetFiles(path,"*" + Extension,SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (ValidName(name) && string.Equals(Path.GetExtension(file),Extension,StringComparison.OrdinalIgnoreCase)
                    && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) names.Add(name);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names.ToArray();
        }

        internal void Export(string name, UnifiedPreferences settings){WriteSnapshot17(name,settings,false);}
        private void WriteSnapshot17(string name, UnifiedPreferences settings,bool first)
        {
            string path = FileFor(name);
            var entries = new SortedDictionary<string,string>(StringComparer.Ordinal);
            foreach (PanelSetting s in allowed.Values) entries.Add(s.Key,!first?s.ReadSaved(settings):
                s.Section=="salvage"?s.Current:s.Name=="MaximumActivePartySize"?"4":s.Name=="ScreenshotDelaySeconds"?"20":
                s.Name=="IdleThresholdMultiplier" || s.Name=="RandomIntervalMultiplier"?"1":"false");
            if (entries.Count == 0 || entries.Count > 128) throw new InvalidDataException();
            var text = new StringBuilder(Header + "\n");
            foreach (var kv in entries) text.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
            byte[] raw = new UTF8Encoding(false,true).GetBytes(text.ToString());
            if (raw.Length > 32768) throw new InvalidDataException();
            Directory.CreateDirectory(ModuleConfiguration.OrdinaryPath(directory));
            string temp = Path.Combine(directory, ".tsunami-" + Guid.NewGuid().ToString("N") + ".tmp");
            bool created = false;
            try
            {
                using (var f = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { created = true; f.Write(raw,0,raw.Length); }
                File.Move(temp,FileFor(name)); // Existing profiles are never silently replaced.
                created = false;
            }
            finally { if (created && File.Exists(temp)) File.Delete(temp); }
        }

        internal Dictionary<string,string> Import(string name)
        {
            var result = new Dictionary<string,string>(StringComparer.Ordinal);
            string text;
            using (FileStream f = UnifiedPreferences.OpenOrdinary(FileFor(name)))
            {
                if (f == null) throw new FileNotFoundException();
                text = UnifiedPreferences.ReadUtf8(f,32768);
            }
            using (var lines = new StringReader(text))
            {
                if (lines.ReadLine() != Header) throw new InvalidDataException();
                string line;
                while ((line=lines.ReadLine()) != null)
                {
                    int pos = line.IndexOf('=');
                    if (pos <= 0 || line.Length > 240 || result.Count >= 128) throw new InvalidDataException();
                    string key = line.Substring(0,pos);
                    string raw = line.Substring(pos+1);
                    string normalized;
                    PanelSetting option;
                    if (!allowed.TryGetValue(key,out option) || result.ContainsKey(key)
                        || !option.TryNormalize(raw,out normalized) || raw != normalized) throw new InvalidDataException();
                    result.Add(key,normalized);
                }
            }
            if (result.Count > 0) NativeToolkit.InventorySeedProfile(result);
            if (result.Count == 0 || result.Count != allowed.Count) throw new InvalidDataException();
            return result;
        }
    }
}
