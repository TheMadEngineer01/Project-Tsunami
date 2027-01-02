// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.Text;
using System.Globalization;

namespace ProjectTsunami.Runtime
{
    internal static class CastoffText
    {
        // The wheel prefixes layout tokens, then a linked, colored string. Spoken
        // lines must come from this presentation, never from a quest or script API.
        internal static string Plain(string input)
        {
            if (String.IsNullOrEmpty(input) || input.Length > 16384) return "";
            var output = new StringBuilder();
            int i = 0;
            while (i < input.Length)
            {
                char ch = input[i];
                if (ch == '<' && i+1 < input.Length && (Char.IsLetter(input[i+1]) || input[i+1]=='/'))
                {
                    int end = input.IndexOf('>',i+1);
                    if (end < 0 || end - i > 512) return "";
                    i = end+1;
                    continue;
                }
                if (ch == '[' && (input.IndexOf("[padding=", i, StringComparison.Ordinal) == i ||
                                    input.IndexOf("[size=", i, StringComparison.Ordinal) == i))
                {
                    int end = input.IndexOf(']',i+1);
                    if (end < 0 || end - i > 64) return "";
                    i = end+1;
                    continue;
                }
                if (Char.IsControl(ch) || Char.IsWhiteSpace(ch))
                {
                    if (output.Length > 0 && output[output.Length-1]!=' ') output.Append(' ');
                }
                else output.Append(ch);
                ++i;
            }
            return output.ToString().Trim();
        }

        internal static string Speaker(ref string line)
        {
            int at = line.IndexOf(" - ", StringComparison.Ordinal);
            if (at <= 0 || at > 90) return "";
            string name = line.Substring(0,at);
            line = line.Substring(at+3).Trim();
            return name;
        }

        internal static string VoiceKey(string file, int node)
        {
            if (String.IsNullOrEmpty(file) || node < 0) return null;
            string name = System.IO.Path.GetFileNameWithoutExtension(file.Replace('\\','/'));
            return String.IsNullOrEmpty(name) ? null : "PLAY_"+name.ToUpper(CultureInfo.CurrentCulture)+"_"+
                node.ToString(CultureInfo.CurrentCulture);
        }
    }
}
