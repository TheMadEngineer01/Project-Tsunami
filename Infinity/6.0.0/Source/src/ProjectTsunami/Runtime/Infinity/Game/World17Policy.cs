// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProjectTsunami.Runtime
{
    internal static class World17Policy
    {
        internal static readonly string[] Display = {"Simple", "Percent", "d20"};
        internal static readonly string[] Skill = {"Normal", "Lower by one rank", "Pass eligible checks"};
        internal static readonly string[] Quests = {"All", "Active", "Completed", "Failed"};

        // Mirror HighTideCalculator's two strict comparisons. The actual result
        // comes from IsDominantTide after the native operation.
        internal static int Estimate(int[] v)
        {
            if (v == null || v.Length != 5 || Array.Exists(v, x => x < 0)) return -1;
            int[] order = {0,1,2,3,4};
            Array.Sort(order, (i,j) => v[j].CompareTo(v[i]));
            if ((float)v[order[0]] > v[order[1]] / .8f) return 1 << order[0];
            if ((float)v[order[1]] > v[order[2]] / .95f) return (1 << order[0]) | (1 << order[1]);
            return 0;
        }
        internal static string Dominant(int mask, string[] names)
        {
            if (mask < 0) return "unknown";
            var labels = new List<string>();
            for (int i = 0; i < 5; i++) if ((mask & (1 << i)) != 0) labels.Add(names[i]);
            return labels.Count == 0 ? "none" : String.Join(" + ",labels.ToArray());
        }

        // Literal key spelling verified against the two Wayward eligibility paths.
        internal static string Meaning(string key)
        {
            switch (key)
            {
                case "G_CurrentStage": return "Campaign stage";
                case "Quest_WaywardDaughter_MotherTemazDied": return "Wayward Daughter · Mother Temaz death flag";
                case "Quest_WaywardSon_Resolved": return "Wayward Son · resolution";
                case "Quest_WaywardSon_State": return "Wayward Son · quest state";
                case "Quest_WaywardDaughter_Resolved": return "Wayward Daughter · resolution";
                case "Quest_WaywardDaughter_State": return "Wayward Daughter · quest state";
                default: return "";
            }
        }
        internal static string Compare(string key, Dictionary<string,int> baseline, Dictionary<string,int> current, bool changedOnly)
        {
            int old = 0, now;
            bool had = baseline != null && baseline.TryGetValue(key,out old);
            bool has = current.TryGetValue(key,out now);
            if (changedOnly && (baseline == null || (had == has && (!had || old == now)))) return null;
            string previous = had ? old.ToString(CultureInfo.InvariantCulture) : "absent";
            return (baseline == null ? "" : previous + " → ") + (has ? now.ToString(CultureInfo.InvariantCulture) : "absent");
        }
        internal static bool IncludeQuest(int filter, bool active, bool done, bool failed)
        {
            return filter == 0 || filter == (failed ? 3 : done ? 2 : active ? 1 : -1);
        }
        internal static bool FilterRepair(string key,int region,int actor,int status,bool enabled,bool pending)
        {
            // Tag only named locations and companions. No claims about unlisted
            // witnesses, current recruitment or availability in a particular save.
            int place=key=="Comments" || key=="LensesOomWitness" ? 1 :
                key=="LazaretDoorComments" ? 2 : key=="KholnVillageDialogue" ? 3 :
                key=="BloomPatrolComments" ? 4 : key=="CatenaOomReaction" ? 5 : 6;
            int speaker=key=="OomFirstIntroductions" || key=="LensesOomWitness" || key=="CatenaOomReaction" ? 1 :
                key=="MatkinaIntroduction" || key=="KholnVillageDialogue" ? 2 :
                key=="AligernCallistegeFollowups" ? 3 : key=="ErritisStageTwoComments" ? 5 : 6;
            return (region==0 || region==place) && (actor==0 || actor==speaker || actor==4 && speaker==3)
                && (status==0 || status==1 && enabled || status==2 && !enabled || status==3 && pending);
        }
        internal static bool FreshRoute(int age, string preview, string now, bool sameParty, bool unchanged, bool clear)
        {
            return age >= 0 && age < 30 && !String.IsNullOrEmpty(preview) &&
                String.Equals(preview, now, StringComparison.Ordinal) && sameParty && unchanged && clear;
        }
    }
}
