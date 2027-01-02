// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// COM-007..009, TSU-003..010. Reviews are single-use and scoped to one search.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProjectTsunami.Runtime
{
    internal sealed class NativeRow
    {
        internal readonly string Label, Detail, Value, Hint;
        // Per-view metadata only. Never serialize it or retain a native action in Search all.
        internal string SearchId { get; set; }
        internal string Route { get; set; }
        internal string OwnerKey { get; set; }
        internal bool Listed { get; set; }
        internal readonly bool CanEdit;
        internal readonly int Step;
        internal readonly int Current, Minimum, Maximum;
        internal readonly string Effect, Recovery;
        internal readonly Func<bool> Consistent;
        internal readonly Func<int, string> Apply;

        internal NativeRow(string label, string detail)
        {
            Label = label;
            Detail = detail;
            Value = Hint = Effect = Recovery = string.Empty;
        }

        internal NativeRow(string label, string detail, int current, int minimum, int maximum,
            int suggestion, string hint, string effect, string recovery, Func<bool> consistent,
            Func<int, string> apply) : this(label, detail)
        {
            if (minimum > maximum || suggestion == current || suggestion < minimum || suggestion > maximum
                || consistent == null || apply == null)
                throw new ArgumentException();
            Current = current;
            Minimum = minimum;
            Maximum = maximum;
            Value = suggestion.ToString(CultureInfo.InvariantCulture);
            Hint = hint;
            Step = 1;
            Effect = effect;
            Recovery = recovery;
            Consistent = consistent;
            Apply = apply;
            CanEdit = true;
        }
    }

    internal sealed class NativeReview
    {
        internal readonly string Target, Current, Proposed, Effect, Recovery, Error;
        internal readonly bool Valid;
        internal readonly NativeRow Row;
        internal readonly int Requested;

        internal NativeReview(string error)
        {
            Error = error;
            Target = Current = Proposed = Effect = Recovery = string.Empty;
        }

        internal NativeReview(NativeRow row, int requested)
        {
            Row = row;
            Target = row.Label;
            Current = row.Detail;
            Proposed = requested.ToString(CultureInfo.InvariantCulture);
            Requested = requested;
            Effect = row.Effect;
            Recovery = row.Recovery;
            Error = string.Empty;
            Valid = true;
        }
    }

    // Kept independent of Unity so stale, exception, cancellation and reentry paths
    // can be tested using synthetic state without loading a save or a game binary.
    internal sealed partial class NativeToolkit
    {
        private readonly Func<string, string> translate;
        private readonly List<NativeRow> results = new List<NativeRow>();
        private NativeReview pending;
        private bool busy;

        internal NativeToolkit(Func<string, string> translate)
        {
            if (translate == null) throw new ArgumentNullException("translate");
            this.translate = translate;
        }

        private string T(string key) { return translate("native." + key); }
        private static string N(int value) { return value.ToString(CultureInfo.InvariantCulture); }

        internal void Cancel() { pending = null; }

        internal NativeReview Preview(NativeRow row, string value)
        {
            Cancel();
            if (busy || row == null || !row.CanEdit || !results.Contains(row))
                return new NativeReview(T("cancelled"));
            int proposed;
            if (string.IsNullOrEmpty(value) || value.Length > 10
                || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out proposed)
                || proposed < row.Minimum || proposed > row.Maximum || proposed == row.Current)
                return new NativeReview(T("invalid"));
            for (int i = 0; i < value.Length; ++i)
                if (value[i] < '0' || value[i] > '9') return new NativeReview(T("invalid"));
            try
            {
                if (row.Consistent()) return pending = new NativeReview(row, proposed);
            }
            catch (Exception) { /* No game content in diagnostics. */ }
            return new NativeReview(T("cancelled"));
        }

        internal string Commit(NativeReview review)
        {
            bool valid = !busy && review != null && review.Valid && ReferenceEquals(review, pending)
                && results.Contains(review.Row);
            Cancel();
            if (!valid) return T("cancelled");
            busy = true;
            results.Clear();
            try
            {
                NativeRow row = review.Row;
                if (!row.Consistent()) return T("cancelled");
                string actual = row.Apply(review.Requested);
                if (actual == null) return T("fault");
                if (actual == T("noChange")) return actual;
                return T("result") + " · " + row.Label + " · " + actual;
            }
            catch (Exception) { return T("fault"); }
            finally { busy = false; }
        }

        private static string Readback(int actual, int expected)
        {
            return actual == expected ? N(actual) : null;
        }
    }
}
