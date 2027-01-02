// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-003–013. Search explicitly, show consequences, require a separate confirmation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private NativeToolkit native;
        private NativeRow[] rows;
        private NativeRow target;
        private NativeReview review;
        private string search = "", input = "", message;
        private int section, offset;
        private const int PageSize = 8;
        private GameplayProfiles profiles;
        private string profileName = "Default";
        private string[] profileNames = new string[0];
        private Dictionary<string,string> editingProfile;
        private string editingName;
        private ReadingScale reading;
        private int readingSize, typeSize, shortcut;
        private bool contextHelp;
        private float resizeWidth, resizeHeight;
        private static readonly KeyCode[] Keys = {KeyCode.F10,KeyCode.F6,KeyCode.F7,KeyCode.F8,KeyCode.F9,KeyCode.F11,KeyCode.F12};

        private void InitializeExtensions()
        {
            native = new NativeToolkit(Text);
            options.AddRange(NativeToolkit.InventoryProfileOptions());
            ConfigureDesks();
            profiles = new GameplayProfiles(log.ConfigurationDirectory,options);
            reading = new ReadingScale(log);
            typeSize = (int)ReadFloat("ui.type",18,13,23);
            readingSize = (int)ReadFloat("ui.reading",100,100,135);
            if (!reading.Set(readingSize)) { readingSize = 100; notice = "ui.unavailable"; }
            frame.width = ReadFloat("ui.width",Mathf.Clamp(Screen.width*.76f,970,1350),680,1700);
            frame.height = ReadFloat("ui.height",Mathf.Clamp(Screen.height*.89f,650,885),490,1150);
            shortcut = (int)ReadFloat("ui.shortcut",0,0,Keys.Length-1);
            requireCheckpoint=preferences.Read("guard.manual","false")=="true";
            RefreshManagerKey();
            ReadBindings();
            AwardScaling.Start(log);
        }

        // UMM is optional. Read its additional configurable shortcut without linking
        // the standalone runtime to UMM or changing the manager's configuration.
        private KeyCode managerKey;
        private int managerMask;
        private object checkedControls;
        private void RefreshManagerKey()
        {
            if(log.LoaderName=="BepInEx")return;
            try
            {
                foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if(assembly.GetName().Name!="UnityModManager")continue;
                    var type=assembly.GetType("UnityModManagerNet.UnityModManager");
                    if(type==null)continue;
                    var settings=type.GetProperty("Params",System.Reflection.BindingFlags.Static |
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).GetValue(null,null);
                    if(settings==null)return;
                    var key=settings.GetType().GetField("Hotkey").GetValue(settings);
                    if(key==null){managerKey=KeyCode.None;return;}
                    int mask=(byte)key.GetType().GetField("modifiers").GetValue(key);
                    managerKey=(KeyCode)key.GetType().GetField("keyCode").GetValue(key);
                    // UMM uses Ctrl/Shift/Alt. Toolkit uses Ctrl/Alt/Shift.
                    managerMask=(mask&1)|((mask&2)<<1)|((mask&4)>>1);
                    return;
                }
            }
            catch(Exception) { log.Log("Wellspring","Warning","TSUNAMI_OPTIONAL_MANAGER_KEY_UNAVAILABLE"); }
        }
        private bool ManagerBinding(KeyCode k,int m) {return managerKey==k && managerMask==m;}
        internal string Chord(){ return hot[0]==KeyCode.None?"Ctrl+Shift+Home":chords[0]; }
        private void NextShortcut(int step) {
            MenuChoice(step==0?0:(shortcut+step+Keys.Length)%Keys.Length,step<0?-1:1,true);
        }

        private float ViewHeight() { return Mathf.Max(80,frame.height - (contextHelp?290:208) - (typeSize-14)*10); }

        private void ApplyType()
        {
            if (skin.label.fontSize == typeSize && wrap.fontSize == typeSize) return;
            skin.label.fontSize = skin.button.fontSize = skin.textField.fontSize = wrap.fontSize = typeSize;
            skin.textField.fixedHeight = 0;
            skin.button.padding.top = skin.button.padding.bottom = 5;
        }

        private void Dimensions(float width,float height)
        {
            resizeWidth = Mathf.Clamp(width,680,1700);
            resizeHeight = Mathf.Clamp(height,490,1150);
            frame.width = resizeWidth;
            frame.height = resizeHeight;
            layoutDirty = true;
            nextLayoutSave = DateTime.UtcNow.AddMilliseconds(400);
        }

        private void Sizing(int type, int read)
        {
            type = Math.Min(23,Math.Max(13,type));
            read = Math.Min(135,Math.Max(100,read));
            if (!reading.Set(read)) { notice = "ui.unavailable"; return; }
            if (!Save(new Dictionary<string,string> {{"ui.type",type.ToString(CultureInfo.InvariantCulture)},
                    {"ui.reading",read.ToString(CultureInfo.InvariantCulture)}}))
            { reading.Set(readingSize); return; }
            typeSize = type;
            readingSize = read;
            notice = null;
        }

        private void Preset(bool deck)
        {
            Sizing(18, deck ? 115 : 100);
            Dimensions(deck ? 920 : Mathf.Clamp(Screen.width*.76f,970,1350),deck ? 650 : Mathf.Clamp(Screen.height*.89f,650,885));
            SetZoom(1f - zoom);
            if (!deck) { SetOpacity(1); frame.x=Mathf.Max(5,(Screen.width-frame.width)/2);frame.y=Mathf.Max(5,(Screen.height-frame.height)/2); }
        }

        private void Adjust(string caption,string value,Action decrease,Action increase)
        {
            GUILayout.BeginHorizontal();
            Button("−",decrease);
            GUILayout.Label(Text(caption) + "   " + value,wrap,GUILayout.MinWidth(ContentWidth * .52f));
            Button("+",increase);
            GUILayout.EndHorizontal();
        }

        private void DrawAccessibility()
        {
            GUILayout.BeginHorizontal();
            Button(Text("ui.deck"),delegate { CaptureLayout17();Preset(true); });
            Button(Text("ui.reset"),delegate { CaptureLayout17();Preset(false); });
            GUILayout.EndHorizontal();
            Adjust("ui.width",frame.width.ToString("0"),delegate { CaptureLayout17();Dimensions(frame.width-50,frame.height); },delegate { CaptureLayout17();Dimensions(frame.width+50,frame.height); });
            Adjust("ui.height",frame.height.ToString("0"),delegate { CaptureLayout17();Dimensions(frame.width,frame.height-40); },delegate { CaptureLayout17();Dimensions(frame.width,frame.height+40); });
            Adjust("ui.type",typeSize.ToString(),delegate { CaptureLayout17();Sizing(typeSize-1,readingSize); },delegate { CaptureLayout17();Sizing(typeSize+1,readingSize); });
            Adjust("ui.reading",readingSize + "%",delegate { CaptureLayout17();Sizing(typeSize,readingSize-5); },delegate { CaptureLayout17();Sizing(typeSize,readingSize+5); });
            if(window17)return;
            Adjust("ui.shortcut",Chord(),delegate { NextShortcut(-1); },delegate { NextShortcut(1); });
            GUILayout.Label(Text("ui.recover"),wrap);
            Button(Text("desk.keys"),delegate {SetTab(8);});
        }

        private void ResetCursor()
        {
            actions.Clear();
            actionOffsets.Clear();
            selected = -1;
            scroll = Vector2.zero;
            useCursor = false;
        }

        private void DropRows()
        {
            ClearRoute17();
            tideIndex=-1;
            tideIndex = -1;
            native.Invalidate();
            target = null;
            rows = null;
            review = null;
            search = input = "";
            message = null;
            offset = 0;
        }

        private void Query()
        {
            target = null;
            review = null;
            message = null;
            offset = 0;
            native.account17=0;rows = native.Search(section,search);
            ResetCursor();
        }

        private void SelectSection(int step)
        {
            DropRows();
            int length = native.Sections.Length;
            section = (section + step + length) % length;railReveal=true;tideIndex=-1;search="";
            Query();
        }

        private void SelectRow(NativeRow row)
        {
            target = row;
            input = row.Value;
            message = null;
            ResetCursor();
        }

        private void StepInput(int delta)
        {
            int current;
            if (!int.TryParse(input,NumberStyles.None,CultureInfo.InvariantCulture,out current)) current=target.Current;
            input = Math.Max(target.Minimum,Math.Min((long)target.Maximum,(long)current+delta)).ToString(CultureInfo.InvariantCulture);
        }

        private void Prepare()
        {
            checkpointStamp="";
            review = native.Preview(target,input);
            if (review == null || !review.Valid)
            {
                message = review == null ? Text("native.cancelled") : review.Error;
                review = null;
            }
            else message = null;
            ResetCursor();
        }

        private void CommitReview()
        {
            if (!CheckpointValid()){ checkpointStamp="";message=Text("desk.unverified");return; }
            string items17Term=search;
            var result = native.Commit(review);
            native.Remember17(section,result,review);
            if (native.AdvancementRequested)
            {
                bool opened=false;
                try { opened=native.OpenAdvancement(Close); }
                catch (Exception) { opened=false; }
                if(!opened)
                {
                    DropRows();
                    notice="ui.unavailable";
                    ResetCursor();
                }
                return;
            }
            DropRows();
            if(section==5 || section==6 || section==16 || PartyPolicy17.RecipientPage(section))Query();
            if(Items17Policy.ItemPage(section)) { search=items17Term; Query(); }
            message = result;
            ResetCursor();
        }

        private void DrawToolkit()
        {
            Tools17();
            if (message != null) GUILayout.Label(message,wrap);
            if (review != null)
            {
                GUILayout.Label(review.Target,wrap);
                GUILayout.Label(Text("ui.current") + "   " + review.Current,wrap);
                Review17(review);
                if(section==0 && native.Cost17(review)!=null) GUILayout.Label(native.Cost17(review),wrap);
                foreach(string line in review.Effect.Split('\n'))GUILayout.Label(line,wrap);
                Items17Quantity();
                GUILayout.Label(review.Recovery,wrap);
                if(requireCheckpoint)CheckpointControls();
                Button(Text("ui.cancel"),delegate { native.Cancel(); review = null; ResetCursor(); });
                if(!requireCheckpoint || checkpointStamp.Length>0)Button(Text("ui.commit"),CommitReview);
                return;
            }
            if (target != null)
            {
                GUILayout.Label(target.Label,wrap);
                if (!string.IsNullOrEmpty(target.Detail)) GUILayout.Label(target.Detail,wrap);
                if (Choice17(target)==null && !string.IsNullOrEmpty(target.Hint)) GUILayout.Label(target.Hint,wrap);
                int percent;
                if(section==10 && target.Label==Text("native.xpPercent") && int.TryParse(input,out percent) && percent>=50 && percent<=300)
                    Award17(percent);
                if (Items17Policy.ItemPage(section)) Items17Links();
                if (target==null) return;
                if (target.CanEdit)
                {
                    if (!DrawChoice17() && target.Minimum != target.Maximum)
                    {
                        GUILayout.BeginHorizontal();
                        Button("−",delegate { StepInput(-target.Step); });
                        GUI.SetNextControlName("tsu.number");
                        input = GUILayout.TextField(input,10,GUILayout.Width(160));
                        Button("+",delegate { StepInput(target.Step); });
                        GUILayout.EndHorizontal();
                    }
                    Items17Quantity();
                    Button(Text("ui.review"),Prepare);
                }
                Button(Text("ui.back"),delegate { target = null; message = null; ResetCursor(); });
                return;
            }
            DrawParty17();
            WorldNavigation17();
            if (section == 5 && rows != null && DrawTidalInfluence()) return;
            Items17Toolbar();
            string[] sections = native.Sections;
            GUILayout.BeginHorizontal();
            Button("‹",delegate { SelectSection(-1); });
            GUILayout.Label((section+1) + " / " + sections.Length + "    " + RailLabel(section,sections),wrap,GUILayout.MinWidth(ContentWidth * .49f));
            Button("›",delegate { SelectSection(1); });
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("tsu.query");
            string next = GUILayout.TextField(search,80,GUILayout.MinWidth(ContentWidth*.35f));
            if (next != search)
            {
                search = next;
                native.Invalidate();
                rows = null;
                message = null;
                actions.Clear();
                actionOffsets.Clear();
            }
            Button(Text("ui.search"),Query);
            Button(Text("ui.clear"),delegate { search=""; Query(); });
            GUILayout.EndHorizontal();
            if (rows == null) { GUILayout.Label(Text("tip.toolkit"),wrap); return; }
            for (int i=offset;i<rows.Length && i<offset+PageSize;++i)
            {
                NativeRow row = rows[i];
                Button(row.Label + (row.CanEdit ? "   ›" : ""),delegate { SelectRow(row); });
                if (!string.IsNullOrEmpty(row.Detail)) GUILayout.Label(row.Detail,wrap);
            }
            if (rows.Length>PageSize)
            {
                GUILayout.BeginHorizontal();
                if (offset>0) Button("‹",delegate { offset-=PageSize; ResetCursor(); });
                GUILayout.Label((offset+1)+"–"+Math.Min(rows.Length,offset+PageSize)+" / "+rows.Length);
                if (offset+PageSize<rows.Length) Button("›",delegate { offset+=PageSize; ResetCursor(); });
                GUILayout.EndHorizontal();
            }
        }

        private void RefreshProfiles()
        {
            editingProfile = null;
            try { profileNames = profiles.List(); }
            catch (Exception) { profileNames = new string[0]; notice = "ui.profileError"; }
        }

        private void ExportProfile()
        {
            try
            {
                if (preferenceFaulted || pending.Count != 0) { notice = "ui.pending"; return; }
                profiles.Export(profileName,preferences);
                notice = "ui.exported";
                RefreshProfiles();
                ResetCursor();
            }
            catch (Exception) { notice = "ui.profileError"; }
        }

        private void ReviewProfile(string name)
        {
            try
            {
                if (preferenceFaulted || pending.Count != 0) { notice = "ui.pending"; return; }
                editingProfile = profiles.Import(name);
                editingName = name;
                notice = null;
                ResetCursor();
            }
            catch (Exception) { editingProfile = null; notice = "ui.profileError"; }
        }

        private void ApplyProfile()
        {
            try
            {
                var current = profiles.Import(editingName);
                foreach (var item in current)
                    if (editingProfile[item.Key] != item.Value) throw new InvalidDataException();
                if (!SupportsRoster(current)) {notice="desk.reduce";return;}
                if (pending.Count != 0)return;
                previousProfile17="Before-"+Guid.NewGuid().ToString("N").Substring(0,12);
                profiles.Export(previousProfile17,preferences);
                profiles.Import(previousProfile17);
                if(!Save(current))return;
                status17="Previous configuration saved as "+previousProfile17+". Restart to apply startup settings.";
                notice = "panel.saved";
                editingProfile = null;
                ConfigureDesks();
                ResetCursor();
            }
            catch (Exception) { editingProfile = null; notice = "ui.profileError"; }
        }

        private void DrawProfiles()
        {
            if (editingProfile != null)
            {
                GUILayout.Label(editingName,wrap);
                GUILayout.Label(Text("panel.restart"),wrap);
                GUILayout.Label(Text("panel.save-warning"),wrap);
                Button(Text("ui.cancel"),delegate { editingProfile=null; ResetCursor(); });
                int changes = 0;
                foreach (PanelSetting setting in options)
                {
                    if (setting.Protected) continue;
                    string current = setting.ReadSaved(preferences), next = editingProfile[setting.Key];
                    if (current == next) continue;
                    changes++;
                    GUILayout.Label(setting.Module+" · "+SettingLabel(setting) + "    " + ValueLabel(setting,current) + "  →  " + ValueLabel(setting,next),wrap);
                }
                if (changes>0) Button(Text("panel.save"),ApplyProfile);
                else GUILayout.Label(Text("ui.same"),wrap);
                return;
            }
            GUILayout.Label(Text("tip.profiles"),wrap);
            GUILayout.Label("Startup modules · party limit, companion repairs, coexistence and loot. Training and equipment are separate. Enter a new name to duplicate or rename.",wrap);
            if(previousProfile17!=null)Button("Review previous configuration",delegate{ReviewProfile(previousProfile17);});
            Button("Create first-playthrough preset under new name",SafeProfile17);
            GUI.SetNextControlName("tsu.profile");
            profileName = GUILayout.TextField(profileName,32);
            GUILayout.BeginHorizontal();
            Button(Text("ui.export"),ExportProfile);
            Button(Text("ui.refresh"),RefreshProfiles);
            GUILayout.EndHorizontal();
            foreach (string file in profileNames)
                {
                    string record=file;
                    Button(Text("ui.import") + "   " + record,delegate { ReviewProfile(record); });
                    Files17(record);
                }
        }
    }
}
