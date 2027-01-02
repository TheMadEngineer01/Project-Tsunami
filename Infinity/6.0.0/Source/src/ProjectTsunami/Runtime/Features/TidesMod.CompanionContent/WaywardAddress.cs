// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using ProjectTsunami.Runtime;

namespace TidesMod.CompanionContent
{
    // Only for player-facing lines already identified by the Wayward hook.
    // Work on the resolved display string. Never write back to the language table.
    internal static class WaywardAddress
    {
        internal static string Correct(string text, bool female)
        {
            if (string.IsNullOrEmpty(text) || StringTableManager.CurrentLanguage == null) return text;
            string language = StringTableManager.CurrentLanguage.Name;
            switch (LanguageCatalog.GameLocale(language))
            {
                case "en":
                    if (!string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(language, "english", StringComparison.OrdinalIgnoreCase)) return text;
                    if (female)
                        return Address(Address(Address(text, "my lad", "girl"), "lad", "girl"), "boy", "girl");
                    return Address(Address(text, "girl", "lad"), "lass", "lad");
                case "fr":
                    if (female)
                        return Address(Address(Address(text, "mon garçon", "ma fille"), "ma garçon", "ma fille"), "gamin", "gamine");
                    return Address(Address(text, "ma fille", "mon garçon"), "gamine", "gamin");
                case "de":
                    if (female) return Address(Address(text, "mein Junge", "Mädchen"), "Junge", "Mädchen");
                    return Address(Address(text, "Mädchen", "Junge"), "meine Gute", "Junge");
                case "es-ES":
                    return female ? Address(text, "muchacho", "muchacha")
                        : Address(Address(text, "muchacha", "muchacho"), "asesina", "asesino");
                case "pl":
                    if (female) return Address(Address(text, "mój chłopcze", "dziewczyno"), "chłopcze", "dziewczyno");
                    return Address(Address(text, "dziewczyno", "chłopcze"), "panienko", "chłopcze");
                case "ru":
                    return female ? Address(Address(text, "парнишка", "девчушка"), "мальчишка", "девчушка")
                        : Address(text, "девчушка", "парнишка");
                default: return text;
            }
        }

        private static string Address(string text, string from, string to)
        {
            string marker = ", " + from;
            int start = 0, at;
            while ((at = text.IndexOf(marker, start, StringComparison.Ordinal)) >= 0)
            {
                int end = at + marker.Length;
                start = end;
                if (end >= text.Length) break;
                // Some translations close the quote first, or use a spaced dialogue dash.
                if (".,!?\"”".IndexOf(text[end]) < 0
                    && !(end + 1 < text.Length && char.IsWhiteSpace(text[end]) && "—!?".IndexOf(text[end + 1]) >= 0))
                    continue;
                text = text.Substring(0, at + 2) + to + text.Substring(end);
                start = at + 2 + to.Length;
            }
            return text;
        }
    }
}
