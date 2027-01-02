// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Character;
using InXile;
using inXile.UI;
using inXile.UI.TTON;
using InfinityToolkit;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private string status17="", confirm17, previousProfile17;
        private int back17=-1, previousOffset17;
        private Vector2 previousScroll17;
        private bool diag17, window17, mini17;
        private int savedRow17, savedRail17;
        private Vector2 savedScroll17;
        private bool savedCursor17;
        private float priorOpacity17,priorZoom17;
        private Rect priorSize17;
        private int priorType17,priorRead17;
        private bool preview17;
        private const string privacy17="Unity crash reporting";

        void CaptureLayout17()
        {
            if(preview17)return;
            priorOpacity17=opacity;priorZoom17=zoom;priorSize17=frame;priorType17=typeSize;priorRead17=readingSize;
            preview17=true;
        }
        void Revert17()
        {
            if(!preview17)return;
            preview17=false;
            Sizing(priorType17,priorRead17);
            Dimensions(priorSize17.width,priorSize17.height);
            frame.x=priorSize17.x;frame.y=priorSize17.y;SetZoom(priorZoom17-zoom);SetOpacity(priorOpacity17);
            maximized=false;SaveLayout();
        }
        void Window17()
        {
            if(!window17)
            {
                savedCursor17=useCursor;savedScroll17=scroll;savedRow17=selected;savedRail17=listRow;
                window17=true;mini17=false;ResetCursor();listRow=-1;selected=0;useCursor=true;
            }
            else
            {
                mini17=false;window17=false;actions.Clear();actionOffsets.Clear();
                useCursor=savedCursor17;scroll=savedScroll17;selected=savedRow17;listRow=savedRail17;
            }
            heldDirection=-1;railReveal=true;
        }
        void Size17()
        {
            if(!maximized){priorFrame=frame;Dimensions(Screen.width-18,Screen.height-18);frame.x=frame.y=5;}
            else {Dimensions(priorFrame.width,priorFrame.height);frame.x=priorFrame.x;frame.y=priorFrame.y;}
            maximized=!maximized;
        }
        void WindowControls17()
        {
            Button("Return to "+CurrentTitle()+" · L3",Window17);
            Button(maximized?"Restore prior size":"Maximize",Size17);
            Button("Minimize · L3 to restore",delegate {mini17=true;});
            Button("Reset size and text",delegate {CaptureLayout17();Preset(false);});
            DrawAccessibility();
            if(preview17)
            {
                Button("Keep size and text",delegate {preview17=false;});
                Button("Undo size and text changes",Revert17);
            }
        }
        void OpenPace17()
        {
            if(CanLeaveTools() && !Editing){ResetCursor();Hub.ShowFeature("Game options");}
        }
        bool OpenReward17(string audit)
        {
            if(!visible || Hub.Visible || Hub.FeatureActive || review!=null || editingProfile!=null || listening>=0 || BlockedByGame())return false;
            if(!Hub.OutfitCard17(audit))return false;
            ResetCursor();
            return true;
        }
        void EnterHit17()
        {
            back17=selected<0?0:selected;
            previousOffset17=directoryOffset;
            previousScroll17=scroll;
        }
        bool GoBack17()
        {
            if(back17<0 || editingProfile!=null || review!=null || listening>=0)return false;
            int pos=back17;back17=-1;
            SetTab(9);scroll=previousScroll17;selected=pos;directoryOffset=previousOffset17;useCursor=true;
            if(directoryStamp!=null && directoryStamp!=NativeToolkit.DirectoryStamp())
            {ClearDirectory();status17="Party, save or area changed. Refresh this search.";ResetCursor();}
            return true;
        }
        void DeskLinks17()
        {
            string needle=term.Trim();
            bool empty=needle.Length==0;
            if(!empty && needle.Length<2){GUILayout.Label("Enter at least two characters.",wrap);return;}
            var seen=new HashSet<int>();
            foreach(int page in CastoffRailLayout.Pages)
            {
                int dest=page;
                string label=page==-1?"Castoff overview":RailLabel(page,native.Sections);
                bool pinned=page>=0 && pins.Contains(page);
                string name=(pinned?"★ Pinned · ":"Page · ")+label;
                if(page==17 && CastoffAwards.VerifiedSteam) name+=" · "+privacy17;
                if(page==-2) name+=" · Settings";
                if(!empty && name.IndexOf(needle,StringComparison.OrdinalIgnoreCase)<0 &&
                    (page<0 || (native.Sections[page].IndexOf(needle,StringComparison.OrdinalIgnoreCase)<0 && (page==17 || !string.Equals(NativeToolkit.PageId(page),needle,StringComparison.OrdinalIgnoreCase)))))continue;
                if(seen.Add(page))Button(name,delegate {EnterHit17();MoveTo(dest);});
            }
            foreach(string title in Hub.FeaturePages())
            {
                string dest=title;
                string name="Infinity · "+title;
                if(empty || name.IndexOf(needle,StringComparison.OrdinalIgnoreCase)>=0)
                    Button(name,delegate {if(CanLeaveTools()){EnterHit17();Hub.ShowFeature(dest);}});
            }
            if(!empty)GUILayout.Label(directoryStamp==null?"Page links only. Run Search in a loaded area for game records.":
                "Record matches use a snapshot. Limited results need a more specific search. No account requests or inventory actions.",wrap);
        }

        void Overview17()
        {
            int count=0;
            try
            {
                var party=Party.GetInstance();
                if(party!=null && party.PartyMembers!=null)
                    foreach(var member in party.PartyMembers)if(member!=null && !member.Secondary)count++;
            }catch(Exception){count=0;}
            GUILayout.Label(SceneManager.GetActiveScene().name+" · "+(count==0?"No active party":count+" active")+
                (NativeToolkit.CanReview17()?" · Ready for per-edit checks":" · Reviewed edits unavailable"),wrap);
            if(notice=="desk.unverified" || requireCheckpoint && checkpointStamp.Length==0)
                Button("Save Management · check manual slot",delegate {SetTab(1);});
            if(notice=="ui.profileError" || editingProfile!=null)Button("Review profile",delegate { SetTab(7); });
            if(pending.Count>0 || notice=="panel.saved") Button("Pending settings and restart guidance",delegate {SetTab(1);});
            for(int j=1;j<pins.Count;j++)
            {
                int k=j;
                Button("Move up · "+RailLabel(pins[j],native.Sections),delegate{
                    var ordered=new List<int>(pins);ordered[k-1]=pins[k];ordered[k]=pins[k-1];
                    string values=String.Join(",",ordered.ConvertAll(delegate(int i){return i.ToString(CultureInfo.InvariantCulture);}).ToArray());
                    if(Save(new Dictionary<string,string>{{"desk.pins",values}})){pins.Clear();pins.AddRange(ordered);ResetCursor();}
                });
            }
        }

        void Preferences17()
        {
            GUILayout.Label("Window controls · click the left stick (L3) or press Ctrl + W. Restore with the same control.",wrap);
            Button("Window size, minimize and restore",Window17);
            GUILayout.Label("Desk zoom "+Math.Round(zoom*100)+"% · panel text "+typeSize+" · reading "+readingSize+
                "% · "+NativeToolkit.Scales17(),wrap);
            Button("Camera and display · game HUD",delegate {OpenPage(18);});
            GUILayout.Label("Save Management · Enter a manual .ttn slot from this area without its extension. The header and file check cannot certify a full reload. Check the campaign in Load Game. Outfit checkpoints are separate.",wrap);
            CheckpointControls();
            GUILayout.Label("Language · "+language.Locale+" · "+Text("ui.search")+
                (language.UsesFallback?" · English fallback":"")+" · Infinity pages and new explanations use English.",wrap);
            if(preview17)
            {
                Button("Keep current layout",delegate {preview17=false;});
                Button("Revert layout changes",Revert17);
            }
        }
        void Diagnose17()
        {
            GUILayout.Label("Torment "+Hub.Version+" · "+Hub.Store+" · "+log.LoaderName+
                " · "+(log.LoaderName=="Coexistence"?"Unity Mod Manager gameplay host · BepInEx bridge":managerHost?"Unity Mod Manager gameplay host":"BepInEx gameplay host"),wrap);
            GUILayout.Label("Core, expanded party, coexistence and companion modules initialized. Individual switches can be off. A startup failure before the desk opens is recorded in the loader log.",wrap);
            GUILayout.Label("Inventory "+((failed&1)==0?"available":"suspended")+" · exploration "+((failed&2)==0?"available":"suspended")+
                " · story "+((failed&4)==0?"available":"suspended"),wrap);
            GUILayout.Label("Desk · "+(preferenceFaulted?"preferences unavailable":"preferences readable")+
                " · manual slot "+(checkpointStamp.Length==0?"unverified":"checked")+" · speech "+Hub.SpeechState17,wrap);
            Button("Performance · dialogue timing and party history",delegate {OpenPage(24);});
            Button(privacy17,delegate {OpenPage(17);});
            GUILayout.Label("The on-screen log is local. Clearing it keeps loader logs, files and saves. No screenshots are taken by this report.",wrap);
            Button(diag17?"Confirm copy of status only":"Prepare a redacted report",delegate {
                if(diag17) GUIUtility.systemCopyBuffer="Project Infinity 6.0 · Torment · "+Hub.Store+
                    " · "+log.LoaderName+" · locale "+language.Locale+" · settings error "+preferenceFaulted+
                    " · suspended module mask "+failed+" · event count "+log.Snapshot().Length;
                diag17=!diag17;
            });
            if(diag17)
            {
                GUILayout.Label("Includes game, store, loader, locale, settings state, suspended modules and event count. Omits names, paths, event text, speech and save data.",wrap);
                Button("Cancel copy",delegate {diag17=false;});
            }
        }

        void Tools17()
        {
            if(section==17 && native.account17!=0 && !CastoffAwards.Matches17(native.account17))
            {Query();status17="Steam account changed. Recheck current results.";return;}
            if(review!=null || target!=null)return;
            if(section==17)
            {
                GUILayout.Label(NativeToolkit.Privacy17(),wrap);
                if(CastoffAwards.VerifiedSteam)Button("Steam · Infinity achievements",delegate {if(CanLeaveTools())Hub.ShowFeature("Achievements");});
            }
            if(section==18)
            {
                GUILayout.Label(NativeToolkit.Scales17()+" · Desk zoom "+Math.Round(zoom*100)+"% · type "+typeSize+" · reading "+readingSize+"%",wrap);
                Button("Settings · reading and desk",delegate {SetTab(1);});
                Button("Movement and camera smoothing",delegate {OpenPage(15);});
                Button("Preview HUD +5% for 10 seconds",delegate { NativeToolkit.TryZoom17(); });
                Button("Revert HUD preview now",NativeToolkit.EndZoom17);
            }
            if(section==24)
            {
                Button("Dialogue timing · starting a measurement clears samples",delegate {NativeToolkit.history17=false;Query();});
                Button("Party history · deaths, reserves and failed quests",delegate {NativeToolkit.history17=true;Query();});
            }
        }
    }

    internal sealed partial class UnifiedPanel
    {
        private void ManageProfile17(string name,string op)
        {
            if(preferenceFaulted || pending.Count>0){notice="ui.pending";return;}
            try
            {
                if(op=="Remove" && confirm17!=name)
                {confirm17=name;status17="Confirm removal to archive "+name+". Its active settings stay unchanged.";return;}
                string moved=profiles.Manage17(name,profileName,op);
                status17=op=="Remove"?"Archived as "+moved:"Saved "+moved;
                confirm17=null;
                RefreshProfiles();ResetCursor();
            }
            catch(Exception){confirm17=null;notice="ui.profileError";}
        }
        private void Files17(string file)
        {
            GUILayout.BeginHorizontal();
            Button("Duplicate",delegate { ManageProfile17(file,"Duplicate"); });
            Button("Rename",delegate { ManageProfile17(file,"Rename"); });
            Button(confirm17==file?"Confirm removal":"Remove…",delegate { ManageProfile17(file,"Remove"); });
            GUILayout.EndHorizontal();
            if(confirm17==file)Button("Keep profile",delegate {confirm17=null;status17="";});
        }
        private void SafeProfile17()
        {
            if(preferenceFaulted || pending.Count>0){notice="ui.pending";return;}
            try { profiles.First17(profileName,preferences);RefreshProfiles();status17="Preset created. Import to review."; }
            catch(Exception){notice="ui.profileError";}
        }
        private void WindowInput17(float dpadY,bool confirm,bool cancel)
        {
            if(cancel || Input.GetKeyDown(KeyCode.Escape)){Window17();return;}
            if(mini17){if(confirm || Input.GetKeyDown(KeyCode.Return))Window17();return;}
            int key=Direction(dpadY>.5f?1:dpadY<-.5f?2:Hub.CastoffFallback(padSlot),Time.realtimeSinceStartup);
            if(key==8192){Window17();return;}confirm|=key==4096;
            NavigateActions(key==1 || Input.GetKeyDown(KeyCode.UpArrow),key==2 || Input.GetKeyDown(KeyCode.DownArrow),
                confirm || Input.GetKeyDown(KeyCode.Return));
        }
    }
    internal sealed partial class GameplayProfiles
    {
        internal string Manage17(string name,string next,string op)
        {
            Import(name);
            string path=FileFor(name);
            if(op=="Remove")
            {
                string bin=ModuleConfiguration.OrdinaryPath(Path.Combine(directory,"Removed"));
                Directory.CreateDirectory(bin);
                var leaf=name+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+Extension;
                File.Move(path,ModuleConfiguration.OrdinaryPath(Path.Combine(bin,leaf)));
                return "Removed/"+leaf;
            }
            string dest=FileFor(next);
            if(File.Exists(dest))throw new IOException();
            if(op=="Rename")File.Move(path,dest);
            else if(op=="Duplicate")File.Copy(path,dest,false);
            else throw new InvalidDataException();
            return next;
        }
        internal void First17(string name,UnifiedPreferences prefs){ Write17(name,prefs,true); }
        internal void Write17(string name,UnifiedPreferences prefs,bool first)
        {
            WriteSnapshot17(name,prefs,first);
        }
    }
    internal sealed partial class NativeToolkit
    {
        internal ulong account17;
        internal static bool CanReview17()
        {
            try
            {
                return ExClear() && !exPlayer.Attacking && !exPlayer.Casting && DirectoryStamp()!=null;
            }
            catch(Exception){return false;}
        }
        internal static bool history17;
        private static float meterSeconds17,meterStart17, zoomUntil17;
        private static Expedition previewOwner17;
        private static int width17,height17;
        private static string zoomStatus17="";
        internal static string Scales17()
        {
            return "HUD "+(ex.Ui==0?"auto":ex.Ui+"%")+" · effective "+exLiveScale+"%"+
                (exLostScale?" · another canvas owner":zoomStatus17);
        }
        internal static void TryZoom17()
        {
            if(!ExStandard() || exLostScale || !UIManager.CreatedInstance || !ExScalable(UIManager.Instance.CanvasScaler) ||
                !ExCompatibleScale(UIManager.Instance.CanvasScaler))
            {zoomStatus17=" · preview unavailable on this canvas";return;}
            exLiveBase17=exLiveScale;previewOwner17=ex;width17=Screen.width;height17=Screen.height;
            zoomUntil17=Time.realtimeSinceStartup+10f;
            zoomStatus17=" · temporary HUD preview";
            ExCanvasUpdate();
        }
        internal static void EndZoom17()
        {
            if(previewOwner17==null)return;
            previewOwner17=null;zoomStatus17="";
            ExCanvasUpdate();
        }
        internal static int PreviewScale17()
        {
            if(previewOwner17==null)return ex.Ui;
            if(!object.ReferenceEquals(previewOwner17,ex) || exLostScale || Time.realtimeSinceStartup>=zoomUntil17 ||
                Screen.width!=width17 || Screen.height!=height17 || !HasGameFocus() || GameState.IsLoading)
            { previewOwner17=null;zoomStatus17="";return ex.Ui; }
            return Math.Min(115,Math.Max(85,exLiveBase17+5));
        }
        private static int exLiveBase17;
        internal static string Privacy17()
        {
            int state=ExCrashActive();
            string active=state<0?"unsupported version":state==0?"reporter absent or inactive":
                exCrashOptOut==0?"blocking off":exPrivacyMissing || !exHooks.ContainsKey("crashlog")?"filter unavailable":"verified filter attached";
            return "Unity crash reporting · requested "+(exCrashOptOut==0?"allow":"block")+" · "+active+
                ". Covers only Unity exception submission through this component.";
        }
    }
}
