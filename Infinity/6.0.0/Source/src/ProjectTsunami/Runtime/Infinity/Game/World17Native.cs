// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal int QuestFilter17;
        internal bool GlobalReveal17, ChangedOnly17;
        private Dictionary<string,int> baseline17;
        private Player snapshotOwner17;
        private Guid snapshotCampaign17;
        private int viewOwner17;
        private Guid viewCampaign17;
        internal bool HasBaseline17 { get { return baseline17 != null; } }

        private static int[] Values17(TidalStats tides, out int dominant)
        {
            var v = new int[5];
            var current = tides.CurrentTideValues;
            dominant = 0;
            for (int i=0; i<5; i++)
            {
                var tide = (TidalStats.TideType)i;
                if (!current.TryGetValue(tide,out v[i]) || v[i]<0) return null;
                if (tides.IsDominantTide(tide)) dominant |= 1 << i;
            }
            return v;
        }
        private string TideReceipt17(TidalStats tides)
        {
            int dominant;
            int[] v = Values17(tides,out dominant);
            if (v==null) return null;
            var names = new string[5];
            var readings = new string[5];
            for (int i=0; i<5; i++)
            {
                names[i] = T(((TidalStats.TideType)i).ToString().ToLowerInvariant());
                readings[i] = names[i]+" "+N(v[i]);
            }
            return String.Join(" · ",readings)+"\n"+T("dominant")+" · "+World17Policy.Dominant(dominant,names)
                + (World17Policy.Estimate(v)==dominant ? "" : " (game result differs from estimate)");
        }

        private string QuestSummary17(Quest quest)
        {
            string summary = QuestStatus(quest);
            if (!quest.IsActive() || quest.IsComplete() || quest.IsQuestFailed() || quest.ActiveStates == null) return summary;
            var objectives = new List<string>();
            // Only nodes in the current journal. Do not follow links to future outcomes.
            foreach (int id in quest.ActiveStates)
            {
                try
                {
                    var node = quest.GetNode(id,false) as OEIFormats.FlowCharts.Quests.ObjectiveNode;
                    if (node==null) continue;
                    string title = Clean(quest.GetObjectiveTitle(node));
                    if (title.Length != 0) objectives.Add(title);
                }
                catch (Exception) { incomplete = true; }
            }
            if (objectives.Count > 0) summary += " · " + String.Join(" / ",objectives.ToArray());
            return summary;
        }

        internal void ClearComparison17()
        {
            baseline17 = null;
            snapshotOwner17 = null;
            snapshotCampaign17 = Guid.Empty;
            ChangedOnly17 = false;
        }
        private void CheckCampaign17()
        {
            if(session==Guid.Empty || session!=viewCampaign17 || viewOwner17!=player.GetInstanceID())
            {
                GlobalReveal17=false;
                viewOwner17=player.GetInstanceID();
                viewCampaign17=session;
            }
            if (baseline17 != null && (session == Guid.Empty || snapshotCampaign17 != session || !ReferenceEquals(snapshotOwner17,player)))
                ClearComparison17();
        }
        private static Dictionary<string,int> ReadGlobals17(GlobalVariables globals)
        {
            var values = new Dictionary<string,int>(StringComparer.Ordinal);
            var keys = globals.GetVariableNames();
            if (keys == null) return null;
            foreach (string key in keys)
                if (key != null && key.Trim().Length != 0 && globals.IsValid(key)) values[key]=globals.GetVariable(key);
            return values;
        }
        internal bool Capture17()
        {
            try
            {
                if (!GlobalReveal17 || !Ready() || player==null || player.SessionID==Guid.Empty
                    || player.SessionID!=session || !ReferenceEquals(player,GameState.s_playerCharacter)) return false;
                var current = ReadGlobals17(GlobalVariables.Instance);
                if (current == null) return false;
                snapshotOwner17=player;
                snapshotCampaign17=session;
                baseline17=current;
                ChangedOnly17=false;
                return true;
            }
            catch (Exception) { return false; }
        }
        private void Globals17()
        {
            if (!GlobalReveal17)
            {
                See("Story variables","Names and raw values are hidden. Use the spoiler control to inspect them.");
                return;
            }
            var current = ReadGlobals17(GlobalVariables.Instance);
            if (current==null) { incomplete=true; return; }
            var keys = new List<string>(current.Keys);
            if (baseline17!=null)
                foreach (string name in baseline17.Keys)
                    if (!current.ContainsKey(name)) keys.Add(name);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            bool match=false;
            foreach (var key in keys)
            {
                string meaning=World17Policy.Meaning(key);
                bool exact=key.Equals(query,StringComparison.OrdinalIgnoreCase);
                if (!exact && !Match(key,meaning)) continue;
                match=true;
                string summary=World17Policy.Compare(key,baseline17,current,ChangedOnly17);
                if (summary==null) continue;
                string title=meaning=="" ? Clean(key) : meaning+" · "+Clean(key);
                Add(new NativeRow(title, summary+" · "+T("globalGuard")),exact,key);
            }
            if (!match && query.Length>0) Add(new NativeRow("No matching key", "Absent · no value recorded"),false);
        }
    }
}
