// SPDX-License-Identifier: MPL-2.0
using System;
using System.Globalization;
using System.Collections.Generic;

namespace ProjectTsunami.Runtime
{
    // A stale or partially collected drop may fire the same callback again.
    // Remember object identity only for this area. Never retain a game object.
    internal sealed class Items17Seen
    {
        private readonly List<WeakReference> records=new List<WeakReference>();
        internal bool First(object row)
        {
            if (row==null) return false;
            for (int i=records.Count-1;i>=0;i--)
            {
                object old=records[i].Target;
                if (old==null) records.RemoveAt(i);
                else if (ReferenceEquals(old,row)) return false;
            }
            records.Add(new WeakReference(row));
            return true;
        }
        internal void Clear() { records.Clear(); }
    }

    internal static class Items17Policy
    {
        internal static bool ItemPage(int page)
        {
            return page==3 || page==4 || page==25 || page==26 || page>=11 && page<=14;
        }

        internal static bool Disclose(bool hidden, bool named, bool quest, bool seen)
        {
            return !hidden && named && (!quest || seen);
        }

        internal static string CountChange(int original, int final)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Quantity {0} → {1} ({2:+0;-0;0}) · Bag stacks {3} → {4}{5}",
                original,final,final-original,(original==0?0:1),(final==0?0:1),final==0?" · Remove this stack":"");
        }

        internal static string Slot(bool same, bool protectedSlot, int candidates)
        {
            return same ? "unchanged" : protectedSlot ? "protected" :
                candidates>1 ? "duplicated" : candidates==0 ? "missing" : "available";
        }

        internal static string Rank(int selection)
        {
            return selection==0?"All":(selection-1).ToString(CultureInfo.InvariantCulture);
        }

        internal static string Distribution(int mode)
        {
            return mode==1?"One set shared across recipients":mode==2?"One set per eligible member":"One recipient";
        }

        internal static string Capacity(int held, int limit)
        {
            return held+" held · "+Math.Max(0,limit-held)+" free of "+limit+
                (held>limit?" · Over capacity":held==limit?" · At capacity":"");
        }

        internal static string Loot(int count,int moved)
        {
            if (moved<0 || moved>count) return "Transfer uncertain. Inspect the bag and source before continuing.";
            return moved+" moved · "+(count-moved)+" left at source";
        }

        internal static string Filters(int range, int delay, int min, int rank)
        {
            return (range==0?"Unlimited radius":"Radius "+range)+" · "+
                (delay==0?"Timer off. Event triggers may still run.":"Timer "+delay+" s")+
                " · Minimum value "+min+" · Minimum rank "+rank;
        }

        internal static bool CustomShop(string term)
        {
            string q=(term??"").TrimStart();
            return q.StartsWith("#",StringComparison.Ordinal) || q.StartsWith("@",StringComparison.Ordinal)
                || q.StartsWith("stock:",StringComparison.OrdinalIgnoreCase)
                || q.StartsWith("sold:",StringComparison.OrdinalIgnoreCase);
        }
    }
}
