// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Globalization;
using TidesMod.CompanionContent;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private const string Echo17="org.jecs.tidesmod.companioncontent", Pair17="org.jecs.tidesmod.coexistence";
        private static readonly string[] regions17={"All","Lenses","Lazaret","Kholn Village","Bloom","Catena","Other or shared"};
        private static readonly string[] actors17={"All","Oom","Matkina","Aligern","Callistege","Erritis","Other or shared"};
        private static readonly string[] enabled17={"All","Enabled now","Disabled now","Pending changes"};
        private bool revealPair17,revealEcho17;
        private int region17,actor17,enabledFilter17;

        private string Label17(PanelSetting setting)
        {
            if (setting.Module==Pair17 && !revealPair17) return "Keep both companions at the early choice";
            if (setting.Module==Echo17 && !revealEcho17 && setting.Section!="Banter")
            {
                int number=0;
                foreach (PanelSetting other in options)
                {
                    if (other.Module!=Echo17 || other.Section=="Banter") continue;
                    number++;
                    if (other.Key==setting.Key) return "Companion repair "+number.ToString("00",CultureInfo.InvariantCulture);
                }
                return "Companion repair";
            }
            return null;
        }
        private string Pending17(PanelSetting setting)
        {
            string pendingValue;
            return pending.TryGetValue(setting.Key,out pendingValue) ? pendingValue : setting.ReadSaved(preferences);
        }
        private void CompareSetting17(PanelSetting setting)
        {
            string saved=setting.ReadSaved(preferences);
            string selected=Pending17(setting);
            GUILayout.Label("Active · "+ValueLabel(setting,setting.Current)+"    Saved · "+ValueLabel(setting,saved)+
                "    Pending · "+(selected==saved?"—":ValueLabel(setting,selected)),wrap);
            DrawSetting(setting);
        }
        private void PairPage17()
        {
            GUILayout.Label("Changes one automatic farewell in an early conversation. Party capacity and mod loaders are separate. No recruitment, resurrection or past decisions are rewritten.",wrap);
            GUILayout.Label(TidesMod.Coexistence.Plugin.Witnessed17() ?
                "The choice has already been observed during this play session." :
                "Choice status unknown. This affects eligible future conversations only.",wrap);
            Button(revealPair17?"Hide names and story details":"Reveal names and story details",delegate {revealPair17=!revealPair17;});
            if(revealPair17)
                GUILayout.Label("Aligern and Callistege can stay together when the original conversation would remove just one. Dismissing both, later dismissal and a full roster still use game rules. An unrecognized conversation stays unchanged.",wrap);
            GUILayout.Label(Text("panel.restart"),wrap);
            foreach (var setting in options) if(setting.Module==Pair17) CompareSetting17(setting);
        }
        private string Group17(string[] names,int value,string label)
        {
            if(value==0 || value==names.Length-1 || revealEcho17) return names[value];
            return label+" "+value;
        }
        private void EchoPage17()
        {
            GUILayout.Label("Repairs only run when the game supplies eligible dialogue and witnesses. A repeat visit or absent companion may have nothing new to say.",wrap);
            Button(revealEcho17?"Hide names and locations":"Reveal companion names and locations",delegate {revealEcho17=!revealEcho17;});
            GUILayout.BeginHorizontal();
            Button("Region · "+Group17(regions17,region17,"Area"),delegate {region17=(region17+1)%regions17.Length;});
            Button("Companion · "+Group17(actors17,actor17,"Speaker"),delegate {actor17=(actor17+1)%actors17.Length;});
            Button(enabled17[enabledFilter17],delegate {enabledFilter17=(enabledFilter17+1)%enabled17.Length;});
            GUILayout.EndHorizontal();
            int total=0,pendingCount=0;
            PanelSetting random=null,idle=null,timing=null;
            var visible=new List<PanelSetting>();
            foreach (var setting in options)
            {
                if (setting.Module!=Echo17) continue;
                bool pendingValue=pending.ContainsKey(setting.Key);
                if (pendingValue) pendingCount++;
                if(setting.Section=="Banter")
                {
                    if (setting.Name=="Enabled") timing=setting;
                    else if (setting.Name=="RandomIntervalMultiplier") random=setting;
                    else if (setting.Name=="IdleThresholdMultiplier") idle=setting;
                    continue;
                }
                total++;
                if (World17Policy.FilterRepair(setting.Section,region17,actor17,enabledFilter17,
                    setting.Current=="true",pendingValue)) visible.Add(setting);
            }
            GUILayout.Label(visible.Count+" of "+total+" repairs shown · "+pendingCount+" pending changes across Echoes. "+
                "Save preferences and restart to apply them. Other or shared includes repairs with no named area or speaker.",wrap);
            if (region17!=0 || actor17!=0 || enabledFilter17!=0)
                Button("Clear filters",delegate {region17=actor17=enabledFilter17=0;});
            if (timing!=null && random!=null && idle!=null)
            {
                float interval=float.Parse(Pending17(random),CultureInfo.InvariantCulture);
                float threshold=float.Parse(Pending17(idle),CultureInfo.InvariantCulture);
                var example=BanterPolicy.Plan(new BanterSettings(600,900,300,1,2,60),interval,threshold);
                GUILayout.Label("Banter · sample if enabled. Time between random opportunities 600–900 s → "+
                    example.RandomMin.ToString("0")+"–"+example.RandomMax.ToString("0")+" s. Idle wait before eligibility 300 s → "+
                    example.Idle.ToString("0")+" s. Native spacing still applies.",wrap);
                CompareSetting17(timing);
                CompareSetting17(random);
                Button("Reset random interval · 0.75",delegate { SetPending(random,"0.75"); });
                CompareSetting17(idle);
                Button("Reset idle delay · 1.0",delegate { SetPending(idle,"1"); });
            }
            foreach(var setting in visible) CompareSetting17(setting);
        }
    }
}
