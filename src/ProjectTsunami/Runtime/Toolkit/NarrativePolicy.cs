// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// Pure policies shared by the in-game panel and the offline verification suite.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ProjectTsunami.Runtime
{
    internal sealed class NarrativeSeries
    {
        private readonly double[] values = new double[256];
        private int position;
        internal int Count { get; private set; }
        internal void Add(double milliseconds)
        {
            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds < 0) return;
            values[position++] = milliseconds;
            if (position == values.Length) position = 0;
            if (Count < values.Length) Count++;
        }

        internal void Reset() { position = Count = 0; }
        internal string Summary()
        {
            if (Count == 0) return "—";
            double[] sorted = new double[Count];
            Array.Copy(values, sorted, Count);
            Array.Sort(sorted);
            double median = (sorted[(Count - 1) / 2] + sorted[Count / 2]) / 2.0;
            int stalls = 0;
            foreach (double sample in sorted) if (sample >= 100) stalls++;
            return string.Format(CultureInfo.InvariantCulture, "n={0} · p50 {1:0.0} · p95 {2:0.0} · max {3:0.0} ms · ≥100 ms × {4}",
                Count, median, sorted[(95 * Count + 99) / 100 - 1], sorted[Count - 1], stalls);
        }
    }

    internal static class NarrativePolicy
    {
        internal const string Header = "Tsunami.training.1";
        internal static bool Relax(int mode, int value, int needed, bool exactlyOnePositiveDirectSkill,
            bool contextValid, bool scripted, bool inCrisis)
        {
            if (!contextValid || scripted || !exactlyOnePositiveDirectSkill || inCrisis
                || value < 0 || value >= needed || needed > 3) return false;
            return mode == 2 || (mode == 1 && needed - value == 1);
        }

        internal static bool CanCopy(bool ordinary, bool activeCreator, bool validTime, bool stack,
            bool targetAlreadyHasEffect, bool immunityCheck)
        {
            return ordinary && activeCreator && validTime && !stack && !targetAlreadyHasEffect && immunityCheck;
        }

        internal static bool CanBuy(int xp, int cost, int tier, int step, bool eligible, bool pendingTier, int cap, int steps)
        {
            return eligible && !pendingTier && cost > 0 && xp >= cost && tier > 0 && tier <= cap
                && step >= 0 && step < steps - 1;
        }

        // Each legal row describes a choice, never a target rank to assign. Stat deltas are bounded
        // independently here. At commit the native advancement supplies the actual point budget.
        internal static bool Token(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 180) return false;
            foreach (char c in text)
                if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9'
                    || c == '_' || c == '-' || c == '.')) return false;
            return true;
        }

        internal static bool ValidStep(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length > 200) return false;
            string[] fields = line.Split(':');
            if (fields.Length < 2 || (fields[0] != "Class" && fields[0] != "Descriptor" && fields[0] != "Focus")) return false;
            if (fields.Length == 2) return fields[1] == "armor" || fields[1] == "effort";
            if (fields[1] == "edge") return fields.Length == 3 &&
                (fields[2] == "Might" || fields[2] == "Speed" || fields[2] == "Intellect");
            if (fields[1] == "skill" || fields[1] == "learn" || fields[1] == "train")
                return fields.Length == 3 && Token(fields[2]);
            if (fields[1] != "pool" || fields.Length != 5) return false;
            int total = 0;
            for (int i = 2; i < 5; i++)
            {
                if (fields[i].Length != 1 || fields[i][0] < '0' || fields[i][0] > '8') return false;
                total += fields[i][0] - '0';
            }
            return total >= 1 && total <= 8;
        }

        internal static List<string> Remaining(string data, string identity, List<string> existing, int max,
            Predicate<string> supported)
        {
            if (string.IsNullOrEmpty(data) || data.Length > 8192 || max < 1 || max > 64 || existing.Count > max)
                return null;
            var result = new List<string>();
            var learns = new HashSet<string>(StringComparer.Ordinal);
            var counts = new Dictionary<string,int>(StringComparer.Ordinal);
            using (StringReader reader = new StringReader(data))
            {
                if (reader.ReadLine() != Header || reader.ReadLine() != identity) return null;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (result.Count >= max || !ValidStep(line) || !supported(line)) return null;
                    string[] tokens = line.Split(':');
                    if (tokens[1] == "learn" && !learns.Add(tokens[2])) return null;
                    if (tokens[1] == "skill" || tokens[1] == "train")
                    {
                        string key = tokens[1] + ":" + tokens[2];
                        int n;
                        counts.TryGetValue(key, out n);
                        if (n >= 3) return null;
                        counts[key] = n+1;
                    }
                    result.Add(line);
                }
            }
            if (result.Count == 0) return null;
            foreach (string prior in existing) if (!result.Remove(prior)) return null;
            return result;
        }
    }
}
