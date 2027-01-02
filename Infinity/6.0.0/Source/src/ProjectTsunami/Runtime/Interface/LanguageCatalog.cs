// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace ProjectTsunami.Runtime
{
    internal sealed class LanguageCatalog
    {
        internal static readonly string[] Locales = { "en", "fr", "de", "es-ES", "pl", "ru" };
        private static readonly string[] DisplayNames = { "English", "Français", "Deutsch", "Español (España)", "Polski", "Русский" };
        internal const string Auto = "auto";
        private const int MaximumCatalogCandidates = 128;
        private const int MaximumCommunityLocales = 24;
        private readonly string directory;
        private readonly Action<string, string> report;
        private readonly Dictionary<string, string> english;
        private readonly Dictionary<string, CommunityLocale> community =
            new Dictionary<string, CommunityLocale>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> current;
        internal string Locale { get; private set; }
        internal IList<string> AvailableLocales { get; private set; }
        internal bool UsesFallback { get; private set; }

        private sealed class CommunityLocale
        {
            internal readonly string Id, Name;
            internal readonly Dictionary<string, string> Text;

            internal CommunityLocale(string id, string name, Dictionary<string, string> text)
            {
                Id = id;
                Name = name;
                Text = text;
            }
        }

        internal LanguageCatalog(string directory, Action<string, string> report)
        {
            this.directory = directory;
            this.report = report;
            english = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string key in EnglishPanelText.Keys) english.Add(key, EnglishPanelText.Get(key));
            Dictionary<string, string> external = TryLoad("en");
            if (external != null)
            {
                foreach (KeyValuePair<string, string> item in external)
                    if (english.ContainsKey(item.Key) && ValidFormat(english[item.Key], item.Value))
                        english[item.Key] = item.Value;
            }
            AvailableLocales = Discover().AsReadOnly();
            Select("en");
        }

        internal string NormalizePreference(string value)
        {
            if (string.Equals(value, Auto, StringComparison.OrdinalIgnoreCase)) return Auto;
            string locale = FindLocale(value);
            if (locale != null) return locale;
            if (!ValidCommunityId(value)) return Auto;
            report("Warning", "TSUNAMI_LOCALE_PREFERENCE_UNAVAILABLE locale=" + value);
            return value;
        }

        internal string FindLocale(string value)
        {
            foreach (string shipped in Locales)
                if (string.Equals(shipped, value, StringComparison.OrdinalIgnoreCase)) return shipped;
            CommunityLocale found;
            return value != null && community.TryGetValue(value, out found) ? found.Id : null;
        }

        internal string DisplayName(string locale)
        {
            int shipped = Array.IndexOf(Locales, locale);
            return shipped >= 0 ? DisplayNames[shipped] : community[locale].Name;
        }

        internal static string GameLocale(string name)
        {
            switch ((name ?? string.Empty).ToLowerInvariant())
            {
                case "french": case "fr": return "fr";
                case "german": case "de": return "de";
                case "spanish": case "es": case "es-es": return "es-ES";
                case "polish": case "pl": return "pl";
                case "russian": case "ru": return "ru";
                default: return "en";
            }
        }

        internal void Select(string locale)
        {
            locale = FindLocale(locale);
            if (locale == null) throw new ArgumentException("Unsupported Project Tsunami locale.");
            if (locale == Locale) return;
            Locale = locale;
            CommunityLocale selected;
            current = locale == "en" ? null : community.TryGetValue(locale, out selected) ? selected.Text : TryLoad(locale);
            UsesFallback = locale != "en" && current == null;
            if (current == null && locale != "en") report("Warning", "TSUNAMI_LOCALE_FALLBACK locale=" + locale);
            else if (current != null)
            {
                int missing = 0;
                foreach (KeyValuePair<string, string> item in english)
                {
                    string translated;
                    if (current.TryGetValue(item.Key, out translated) && ValidFormat(item.Value, translated)) continue;
                    current.Remove(item.Key);
                    missing++;
                }
                UsesFallback = missing != 0;
                if (missing != 0) report("Warning", "TSUNAMI_LOCALE_PARTIAL_FALLBACK locale=" + locale + " entries=" + missing);
            }
            report("Info", "TSUNAMI_LOCALE_SELECTED locale=" + locale);
        }

        internal string Text(string key)
        {
            string value;
            if (current != null && current.TryGetValue(key, out value)) return value;
            return english.TryGetValue(key, out value) ? value : key;
        }

        internal string Format(string key, params object[] arguments)
        {
            return string.Format(Culture(), Text(key), arguments);
        }

        internal CultureInfo Culture()
        {
            try { return CultureInfo.CreateSpecificCulture(Locale); }
            catch (ArgumentException) { return CultureInfo.InvariantCulture; }
        }

        private List<string> Discover()
        {
            List<string> available = new List<string>(Locales);
            string[] paths;
            try
            {
                string root = ModuleConfiguration.OrdinaryPath(directory);
                if (!Directory.Exists(root)) return available;
                paths = Directory.GetFiles(root, "*.xml", SearchOption.TopDirectoryOnly);
            }
            catch (IOException failure) { return DiscoveryFailed(available, failure.Message); }
            catch (InvalidDataException failure) { return DiscoveryFailed(available, failure.Message); }
            catch (UnauthorizedAccessException failure) { return DiscoveryFailed(available, failure.Message); }
            if (paths.Length > MaximumCatalogCandidates)
                return DiscoveryFailed(available, "Localization directory contains too many catalog files.");

            Array.Sort(paths, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                if (!string.Equals(Path.GetExtension(path), ".xml", StringComparison.OrdinalIgnoreCase)) continue;
                string id = Path.GetFileNameWithoutExtension(path);
                if (!ValidCommunityId(id) || FindLocale(id) != null) continue;
                if (community.Count == MaximumCommunityLocales)
                {
                    report("Warning", "TSUNAMI_COMMUNITY_LOCALE_LIMIT maximum=" + MaximumCommunityLocales);
                    break;
                }
                string name;
                Dictionary<string, string> text = TryLoad(path, id, true, out name);
                if (text == null) continue;
                if (!HasUsableTranslation(text))
                {
                    report("Warning", "TSUNAMI_LOCALE_REJECTED " + id + " No usable interface entries.");
                    continue;
                }
                community.Add(id, new CommunityLocale(id, name, text));
                available.Add(id);
                report("Info", "TSUNAMI_COMMUNITY_LOCALE_AVAILABLE locale=" + id);
            }
            return available;
        }

        private List<string> DiscoveryFailed(List<string> available, string reason)
        {
            report("Warning", "TSUNAMI_COMMUNITY_LOCALE_DISCOVERY_FAILED " + reason);
            return available;
        }

        private bool HasUsableTranslation(Dictionary<string, string> text)
        {
            foreach (KeyValuePair<string, string> item in text)
            {
                string original;
                if (english.TryGetValue(item.Key, out original) && ValidFormat(original, item.Value)) return true;
            }
            return false;
        }

        private static bool ValidCommunityId(string locale)
        {
            if (locale == null || locale.Length < 2 || locale.Length > 35) return false;
            string[] parts = locale.Split('-');
            if (parts[0].Length < 2 || parts[0].Length > 3) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length < 2 || parts[i].Length > 8) return false;
                foreach (char value in parts[i])
                    if (!(value >= 'A' && value <= 'Z' || value >= 'a' && value <= 'z'
                        || i != 0 && value >= '0' && value <= '9')) return false;
            }
            return true;
        }

        private Dictionary<string, string> TryLoad(string locale)
        {
            string unused;
            return TryLoad(Path.Combine(directory, locale + ".xml"), locale, false, out unused);
        }

        private Dictionary<string, string> TryLoad(string path, string locale, bool communityCatalog, out string name)
        {
            name = null;
            try { return Read(path, locale, communityCatalog, out name); }
            catch (IOException failure) { report("Warning", "TSUNAMI_LOCALE_REJECTED " + locale + " " + failure.Message); }
            catch (InvalidDataException failure) { report("Warning", "TSUNAMI_LOCALE_REJECTED " + locale + " " + failure.Message); }
            catch (UnauthorizedAccessException failure) { report("Warning", "TSUNAMI_LOCALE_REJECTED " + locale + " " + failure.Message); }
            catch (XmlException failure) { report("Warning", "TSUNAMI_LOCALE_REJECTED " + locale + " " + failure.Message); }
            catch (DecoderFallbackException failure) { report("Warning", "TSUNAMI_LOCALE_REJECTED " + locale + " " + failure.Message); }
            return null;
        }

        internal static Dictionary<string, string> Read(string path, string locale)
        {
            string unused;
            return Read(path, locale, false, out unused);
        }

        private static Dictionary<string, string> Read(string path, string locale, bool communityCatalog, out string name)
        {
            name = null;
            string text;
            using (FileStream input = UnifiedPreferences.OpenOrdinary(path))
            {
                if (input == null) return null;
                text = UnifiedPreferences.ReadUtf8(input, 384 * 1024);
            }
            if (text.StartsWith("<?xml", StringComparison.Ordinal))
            {
                int close = text.IndexOf("?>", StringComparison.Ordinal);
                if (close < 0 || close > 160) throw new InvalidDataException("Invalid XML declaration.");
                string declaration = text.Substring(0, close);
                int encoding = declaration.IndexOf("encoding", StringComparison.Ordinal);
                if (encoding >= 0)
                {
                    int equal = declaration.IndexOf('=', encoding);
                    string quoted = equal < 0 ? string.Empty : declaration.Substring(equal + 1).Trim();
                    if (quoted.Length < 7 || quoted[0] != quoted[6]
                        || (quoted[0] != '\'' && quoted[0] != '"')
                        || !string.Equals(quoted.Substring(1, 5), "utf-8", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Only UTF-8 localization catalogs are supported.");
                }
            }
            XmlReaderSettings settings = new XmlReaderSettings();
            settings.IgnoreWhitespace = true;
            settings.IgnoreComments = true;
            settings.XmlResolver = null;
            settings.ProhibitDtd = true;
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
            using (XmlReader document = XmlReader.Create(new StringReader(text), settings))
            {
                if (document.MoveToContent() != XmlNodeType.Element || document.Name != "localization"
                    || document.AttributeCount != (communityCatalog ? 2 : 1)
                    || document.GetAttribute("locale") != locale || document.IsEmptyElement)
                    throw new InvalidDataException("Unexpected localization root or locale.");
                if (communityCatalog)
                {
                    name = document.GetAttribute("name");
                    if (!ValidDisplayName(name)) throw new InvalidDataException("Invalid community locale display name.");
                }
                document.ReadStartElement("localization");
                while (document.MoveToContent() == XmlNodeType.Element)
                {
                    string key = document.GetAttribute("id");
                    if (document.Name != "text" || document.AttributeCount != 1 || !UnifiedPreferences.ValidKey(key)
                        || result.ContainsKey(key) || result.Count >= 1536)
                        throw new InvalidDataException("Invalid or duplicate localization identifier.");
                    string value = document.ReadElementContentAsString();
                    if (value.Length == 0 || value.Length > 1200 || value.IndexOfAny(new[] { '<', '>' }) >= 0)
                        throw new InvalidDataException("Invalid localization text.");
                    result.Add(key, value);
                }
                document.ReadEndElement();
                if (document.MoveToContent() != XmlNodeType.None) throw new InvalidDataException("Unexpected XML content.");
            }
            return result;
        }

        private static bool ValidDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 48 || name != name.Trim()) return false;
            foreach (char value in name)
                if (char.IsControl(value) || value == '<' || value == '>' || value == '\u2028' || value == '\u2029') return false;
            return true;
        }

        internal static bool ValidFormat(string original, string translation)
        {
            string expected = FormatSignature(original);
            return expected != null && expected == FormatSignature(translation);
        }

        private static string FormatSignature(string value)
        {
            List<char> placeholders = new List<char>();
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '}') return null;
                if (value[i] != '{') continue;
                if (i + 2 >= value.Length || value[i + 1] < '0' || value[i + 1] > '9' || value[i + 2] != '}')
                    return null;
                placeholders.Add(value[i + 1]);
                i += 2;
            }
            placeholders.Sort();
            return new string(placeholders.ToArray());
        }
    }
}
