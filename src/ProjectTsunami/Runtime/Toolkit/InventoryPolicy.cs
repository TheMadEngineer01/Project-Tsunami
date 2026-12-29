// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;

namespace ProjectTsunami.Runtime
{
    // Pure admission and accounting rules shared by runtime and isolated regression tests.
    internal static class InventoryPolicy
    {
        internal const int MaxUnits = 99;
        internal const int MaxLines = 512;

        internal static int Available(int count, int cap, bool slot, bool single, int wanted)
        {
            if (wanted <= 0 || count < 0 || cap < 1 || count > cap) return 0;
            if (single) return count == 0 && slot ? 1 : 0;
            return count == 0 && !slot ? 0 : Math.Min(wanted, cap - count);
        }

        internal static bool Balanced(int from, int to, int afterFrom, int afterTo, int amount)
        {
            return amount > 0 && from >= amount && to >= 0 && afterFrom == from - amount
                && (long)afterTo == (long)to + amount;
        }

        internal static bool SafeSale(bool completed, int initialCount, int requested, int priorStock,
            int newStock, bool wholeIdentity, int merchant, int party, int afterMerchant, int afterParty, int price)
        {
            return completed && requested > 0 && requested <= initialCount && priorStock >= 0
                && (long)newStock == (long)priorStock + requested && (requested < initialCount || wholeIdentity)
                && Balanced(merchant, party, afterMerchant, afterParty, price);
        }

        internal static bool Cleanup(bool enabled, bool keepSpecial, bool knownRegular, bool knownSpecial)
        {
            return enabled && knownRegular!=knownSpecial && (knownRegular || !keepSpecial);
        }

        // Confirmation is sticky for the life of a claim. Changing a preference never gives consent.
        internal static bool Authorized(bool captured, bool now, bool explicitApproval)
        {
            return explicitApproval || (!captured && !now);
        }

        internal static bool LootCategory(bool currency,bool gear,bool cypher,bool moneyEnabled,bool gearEnabled,
            bool cypherEnabled,bool suppliesEnabled,int price,int minimum,int rank,int minimumRank)
        {
            if (price<0 || minimum<0 || minimumRank<0 || rank<0 || rank>10) return false;
            if (currency) return moneyEnabled && !gear && !cypher && price>0;
            if (price<minimum || rank<minimumRank || (gear && cypher)) return false;
            return gear ? gearEnabled : cypher ? cypherEnabled : suppliesEnabled;
        }

        internal static bool InRange(float distance, int radius)
        {
            return radius>=0 && distance>=0 && !float.IsInfinity(distance) && (radius==0 || distance<=radius);
        }

        internal static int Scope(int target, int partySize, int serial)
        {
            if (partySize < 1 || serial < 0 || target < 0 || target > partySize + 1) return -1;
            return target == partySize ? serial % partySize
                : target == partySize + 1 ? serial < partySize ? serial : -1 : target;
        }

        internal static int Execute<T>(IList<T> changes, Func<T,bool> coherent, Func<T,bool> apply)
        {
            if (changes == null || changes.Count == 0 || changes.Count > MaxLines) return 0;
            int done = 0;
            foreach (T change in changes)
            {
                if (!coherent(change) || !apply(change)) break;
                done++;
            }
            return done;
        }

        internal static string Key(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 180 || value != value.Trim()) return null;
            foreach (char c in value) if (char.IsControl(c) || c == '|' || c == '<' || c == '>') return null;
            return value;
        }
    }
}
