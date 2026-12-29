# SPDX-License-Identifier: MPL-2.0
# Copyright (c) 2026 The Mad Engineer

"""Read the shipped English catalog and check or regenerate the CLR2 fallback."""

import argparse
import json
from pathlib import Path
from xml.etree import ElementTree as ET


ROOT = Path(__file__).resolve().parents[1] / "src" / "ProjectTsunami"
CATALOG = ROOT / "Localization" / "en.xml"
FALLBACK = ROOT / "Runtime" / "Interface" / "EnglishPanelText.cs"
HEADER = """// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

// Generated from Localization/en.xml. Keep the built-in fallback synchronized with the catalog.
using System;
using System.Collections.Generic;

namespace ProjectTsunami.Runtime
{
    internal static class EnglishPanelText
    {
        private static readonly Dictionary<string, string> Values =
            new Dictionary<string, string>(StringComparer.Ordinal)
        {
"""
FOOTER = """
        };

        internal static IEnumerable<string> Keys { get { return Values.Keys; } }

        internal static string Get(string key)
        {
            string value;
            return Values.TryGetValue(key, out value) ? value : key;
        }
    }
}
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Regenerate the checked-in C# fallback.")
    options = parser.parse_args()
    source = ET.parse(CATALOG).getroot()
    if source.tag != "localization" or source.attrib != {"locale": "en"}:
        raise SystemExit("The source must be the English localization catalog.")
    keys = set()
    entries = []
    for item in source:
        key = item.get("id")
        if item.tag != "text" or len(item) or item.text is None or not key or key in keys:
            raise SystemExit(f"Invalid localization entry {key!r}.")
        keys.add(key)
        key_literal = json.dumps(key, ensure_ascii=False)
        text_literal = json.dumps(item.text, ensure_ascii=False)
        entries.append(f"            {{ {key_literal}, {text_literal} }},")
    result = (HEADER + "\n".join(entries) + FOOTER).encode("utf-8")
    if options.write:
        FALLBACK.write_bytes(result)
    elif FALLBACK.read_bytes() != result:
        raise SystemExit("The C# English fallback differs from its source catalog.")
    print(f"{len(entries)} English entries match the generated CLR2 fallback.")


if __name__ == "__main__":
    main()
