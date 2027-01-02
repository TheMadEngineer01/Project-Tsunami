// SPDX-License-Identifier: MPL-2.0
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private string[] Choice17(NativeRow row)
        {
            if (section==10 && row.Label==Text("native.checkDisplay")) return World17Policy.Display;
            if (section==23 && row.Label==Text("native.nSkillMode")) return World17Policy.Skill;
            return null;
        }
        private bool DrawChoice17()
        {
            var choices=Choice17(target);
            if (choices==null || target.Minimum!=0 || target.Maximum!=2) return false;
            for (int i=0;i<choices.Length;i++)
            {
                int value=i;
                Button((input==i.ToString()?"✓  ":"")+choices[i],delegate {input=value.ToString(CultureInfo.InvariantCulture);});
            }
            return true;
        }
        private void Review17(NativeReview proposal)
        {
            var choices=Choice17(proposal.Row);
            string replacement=choices!=null && proposal.Requested>=0 && proposal.Requested<choices.Length ?
                choices[proposal.Requested] : proposal.Proposed;
            GUILayout.Label(Text("ui.proposed")+"   "+replacement,wrap);
            if (section==5 && rows!=null)
            {
                var found=new NativeRow[5];
                for(int i=0;i<5;i++)
                {
                    foreach(var row in rows) if(row.Label==Text("native."+pigmentKey[i])) found[i]=row;
                    if(found[i]==null || !found[i].CanEdit) return;
                }
                TideSummary17(found,Array.IndexOf(found,proposal.Row),proposal.Requested);
            }
            if (section==8)
            {
                GUILayout.Label("Recheck once. Native scripts can advance objectives and trigger other events. Make a checkpoint first.",wrap);
                if (!requireCheckpoint) CheckpointControls();
            }
            if (section==7) GUILayout.Label("Current area · "+Area17()+". Discovery is permanent. Travel may trigger events.",wrap);
            if (section==10 && proposal.Row.Label==Text("native.xpPercent")) Award17(proposal.Requested);
        }
        private void Award17(int amount)
        {
            GUILayout.Label("Sample · +100 XP → +"+AwardScaling.Adjusted(100,amount)+" XP at "+amount+
                "%. Applies to future eligible awards until the Toolkit stops. Scripted shins and direct wallet edits are separate.",wrap);
        }
        private void TideSummary17(NativeRow[] tides,int changed,int proposed)
        {
            int[] values=new int[5];
            string[] labels=new string[5],names=new string[5];
            int reported=0;
            for (int i=0;i<5;i++)
            {
                var row=tides[i];
                names[i]=row.Label;
                values[i]=changed==i ? proposed : row.Current;
                labels[i]=names[i]+" "+row.Current+(changed==i?" → "+proposed:"");
                if (row.Detail.EndsWith(Text("native.dominant"),StringComparison.Ordinal)) reported|=1<<i;
            }
            GUILayout.Label(String.Join(" · ",labels),wrap);
            string reading="Dominant now · "+World17Policy.Dominant(reported,names);
            if (changed>=0) reading+="    Possible result · "+World17Policy.Dominant(World17Policy.Estimate(values),names)+
                ". Future dialogue depends on other story conditions.";
            GUILayout.Label(reading,wrap);
        }

        private static string Area17()
        {
            var scene=SceneManager.GetActiveScene();
            if (!scene.isLoaded) return "Unavailable";
            try
            {
                string name=GUIUtils.GetSceneDisplayName(scene.name);
                if (!String.IsNullOrEmpty(name)) return name;
            }
            catch (Exception) { }
            return scene.name;
        }
        private void Link17(string caption,int page) { Button(caption,delegate {OpenPage(page);}); }
        private void WorldNavigation17()
        {
            switch(section)
            {
                case 7:
                    GUILayout.Label(Area17()+" · Reveal records permanent discovery in your save. Use World tools for a temporary terrain overlay. Travel is limited to visited, accessible landmarks here. Arrival may trigger events.",wrap);
                    Link17("Temporary terrain · World tools",19);
                    break;
                case 8:
                    Button("Quest status · "+World17Policy.Quests[native.QuestFilter17],delegate {
                        native.QuestFilter17=(native.QuestFilter17+1)%World17Policy.Quests.Length; Query();
                    });
                    GUILayout.Label("Current journal objectives only. Rechecking runs game conditions once and may trigger events. Story controls dialogue spoilers.",wrap);
                    Link17("Wayward Son and Wayward Daughter · Story",23);
                    break;
                case 9:
                    GUILayout.Label("Read-only observations. Search by exact key or verified label. Progress quests through the journal or dialogue.",wrap);
                    Button(native.GlobalReveal17?"Hide spoilers and discard comparison":"Show spoiler keys and raw values",delegate {
                        native.GlobalReveal17=!native.GlobalReveal17;
                        if (!native.GlobalReveal17) {native.ClearComparison17();search="";}
                        Query();
                    });
                    if(native.GlobalReveal17)
                    {
                        GUILayout.Label("Snapshot stays in memory for this character. Refresh after a change to compare.",wrap);
                        Button(native.HasBaseline17?"Replace baseline":"Capture baseline",delegate {
                            bool ok=native.Capture17();Query();if(!ok)message="Cannot capture this campaign right now.";
                        });
                        if(native.HasBaseline17)
                        {
                            Button(native.ChangedOnly17?"Show all values":"Show changed values only",delegate {native.ChangedOnly17=!native.ChangedOnly17;Query();});
                            Button("Clear comparison",delegate {native.ClearComparison17();Query();});
                        }
                    }
                    GUILayout.BeginHorizontal(); Link17("Quests",8); Link17("Story and dialogue",23); GUILayout.EndHorizontal();
                    break;
                case 10:
                    GUILayout.Label("Simple, Percent and d20 change the display only. Story controls eligible dialogue checks.",wrap);
                    if(AwardScaling.Ready) Award17(AwardScaling.Scale);
                    GUILayout.BeginHorizontal();Link17("Story",23);Link17("Triggers and shins · World tools",19);
                    if(InfinityToolkit.CastoffAwards.VerifiedSteam) Link17("Steam achievements",17);
                    GUILayout.EndHorizontal();
                    break;
                case 15:
                    GUILayout.Label(NativeToolkit.Pace17(),wrap);
                    GUILayout.Label("Routes require visible, passable terrain and avoid detected traps and transitions. Conflicting bindings block movement shortcuts. A manual pan or zoom releases following.",wrap);
                    Link17("Camera and display",18);
                    ShowRoute17(false);
                    break;
                case 18:
                    GUILayout.Label("Pan and zoom smoothing share the Exploration values. Manual camera input releases follow.",wrap);
                    Link17("Movement and follow · Exploration",15);
                    break;
                case 19:
                    GUILayout.Label(Area17()+" · Temporary terrain does not record discovery. Visible trigger warnings cannot reveal or disarm hidden traps. Sleep advances time and can advance events.",wrap);
                    ShowRoute17(true);
                    GUILayout.Label(NativeToolkit.Economy17()+"\nRates reset on area change. Direct wallet edits bypass the gain multiplier.",wrap);
                    Link17("Scripted XP · World",10);
                    break;
                case 23:
                    GUILayout.Label("Hints show requirements. Spoilers also allow unavailable replies and known effects. Unknown outcomes stay unknown. Only eligible single dialogue checks can change. Mixed checks and Crisis retain their own rules. Loading a game resets the skill override.",wrap);
                    GUILayout.Label("Wayward applies across characters. Mother Temaz can offer either eligible quest first in stage two, for either gender. Disabling the switch leaves active quests in progress and restores ordinary offers.",wrap);
                    Link17("Current quest objectives",8);
                    break;
            }
        }
    }
}
