// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private readonly List<int> pins = new List<int>();
        private readonly string[] chords = new string[28];
        private readonly KeyCode[] hot = new KeyCode[28];
        private readonly int[] modifiers = new int[28];
        private int listening=-1;
        private bool textFocused;
        private static readonly KeyCode[] Candidates = CandidateKeys();
        private static KeyCode[] CandidateKeys()
        {
            var result=new List<KeyCode>();
            for(int i=0;i<12;i++)result.Add(KeyCode.F1+i);
            for(int i=0;i<26;i++)result.Add(KeyCode.A+i);
            for(int i=0;i<10;i++)result.Add(KeyCode.Alpha0+i);
            return result.ToArray();
        }
        private static bool SystemChord()
        {
            return Input.GetKey(KeyCode.RightAlt)||Input.GetKey(KeyCode.LeftWindows)||Input.GetKey(KeyCode.RightWindows);
        }
        private static int Modifiers()
        {
            return (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)?1:0)
                |(Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)?2:0)
                |(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?4:0);
        }
        private static string NameKey(KeyCode key,int mod)
        {
            return (mod%2==1?"Ctrl+":"")+((mod&2)!=0?"Alt+":"")+((mod&4)!=0?"Shift+":"")+key;
        }
        private static bool Decode(string raw,out KeyCode key,out int mask)
        {
            key=KeyCode.None;mask=0;
            if(raw=="-")return true;
            foreach(KeyCode k in Candidates) for(int m=0;m<8;m++)
                if(string.Equals(raw,NameKey(k,m),StringComparison.OrdinalIgnoreCase)){
                    if(m==0 && k<KeyCode.F1 || k==KeyCode.F10 && m==5 || k==KeyCode.F4 && (m&2)!=0)return false;
                    if(m==3 && "WASDIJKLGM".IndexOf(k.ToString(),StringComparison.Ordinal)>=0)return false;
                    key=k;mask=m;return true;
                }
            return false;
        }
        private static bool NativeBinding(KeyCode k,int m)
        {
            if (k==KeyCode.None)return false;
            if(GameState.Controls==null||GameState.Controls.Controls==null)return false;
            foreach(var group in GameState.Controls.Controls)if(group!=null)foreach(var b in group)
                if(b.KeyCode==k && b.CtrlKey==((m&1)!=0) && b.AltKey==((m&2)!=0) && b.ShiftKey==((m&4)!=0))return true;
            return false;
        }
        private bool managerHost, bindingMoved;
        private bool Reserved(KeyCode k,int m)
        {
            // UMM checks its built-in Ctrl+F10 on release even after a user rebinds its menu.
            return (m==5 && (k==KeyCode.R || k==KeyCode.L || k==KeyCode.P)) || (k==KeyCode.W && m==1) || (k==KeyCode.F7 && m==1) || (managerHost && (k==KeyCode.F10 && m==1 || ManagerBinding(k,m)));
        }
        private bool Available(KeyCode k,int m,int index)
        {
            if(k==KeyCode.None)return index!=0;
            if(index!=0 && k==KeyCode.F10 && m==1 || Reserved(k,m) || NativeBinding(k,m))return false;
            for(int i=0;i<hot.Length;i++)
                if(i!=index && k==hot[i] && m==modifiers[i])return false;
            return true;
        }
        private void AssignKey(int i,KeyCode k,int m)
        {
            hot[i]=k;modifiers[i]=m;
            chords[i]=k==KeyCode.None?"-":NameKey(k,m);
            if(i==0)shortcut=m==1?Math.Max(0,Array.IndexOf(Keys,k)):0;
        }
        // Preserve the legacy ui.shortcut indices. Slot zero follows the active host.
        private bool MenuChoice(int start,int step,bool persist)
        {
            for(int i=0;i<Keys.Length;i++)
            {
                int slot=(start+i*step+Keys.Length)%Keys.Length;
                bool managerDefault=managerHost && slot==0;
                KeyCode k=managerDefault?KeyCode.F9:Keys[slot];
                int m=managerDefault?3:1;
                if(!Available(k,m,0))continue;
                if(persist)return SetBinding(0,NameKey(k,m));
                AssignKey(0,k,m);
                return true;
            }
            notice="ui.conflict";
            return false;
        }
        private void EnsureMenuBinding()
        {
            if(Available(hot[0],modifiers[0],0))return;
            bindingMoved=true;
            if(!MenuChoice(0,1,false))AssignKey(0,KeyCode.None,0);
        }
        private void ReadBindings()
        {
            managerHost=log.LoaderName=="UnityModManager" || log.LoaderName=="Coexistence";
            // Respect existing page assignments before choosing an implicit menu default.
            string menu=preferences.Read("keys.0",shortcut==0?null:"Ctrl+"+Keys[shortcut]);
            KeyCode k;int m;
            bindingMoved=false;
            Array.Clear(hot,0,hot.Length);
            if(menu!=null && Decode(menu,out k,out m) && Available(k,m,0))AssignKey(0,k,m);
            else AssignKey(0,KeyCode.None,0);
            for(int i=1;i<chords.Length;i++)
            {
                if(!Decode(preferences.Read("keys."+i,"-"),out k,out m) || !Available(k,m,i))
                {
                    k=KeyCode.None;m=0;
                    notice="ui.conflict";
                }
                AssignKey(i,k,m);
            }
            if(hot[0]==KeyCode.None)
            {
                bool found=MenuChoice(0,1,false);
                bindingMoved=menu!=null || !found || shortcut!=0;
            }
            foreach(string value in preferences.Read("desk.pins","-").Split(',')){
                int i;
                if(int.TryParse(value,out i)&&i>=0&&i<chords.Length-1&&!pins.Contains(i)) pins.Add(i);
            }
            contextHelp=preferences.Read("desk.help","true")=="true";
        }
        private bool SetBinding(int index,string raw)
        {
            if(managerHost)RefreshManagerKey();
            KeyCode k;int m;
            if(!Decode(raw,out k,out m) || !Available(k,m,index)){
                notice="ui.conflict";return false;
            }
            string value=k==KeyCode.None?"-":NameKey(k,m);
            var changes=new Dictionary<string,string>{{"keys."+index,value}};
            int old=Array.IndexOf(Keys,k);
            if(index==0)changes.Add("ui.shortcut",(old>=0&&m==1?old:0).ToString());
            if(!Save(changes))return false;
            AssignKey(index,k,m);
            if(index==0)bindingMoved=false;
            notice="panel.saved";return true;
        }
        private bool CaptureKey()
        {
            if(listening<0)return false;
            if(!visible||Input.GetKeyDown(KeyCode.Escape)){listening=-1;return true;}
            if(!Input.anyKeyDown||SystemChord())return true;
            foreach(var key in Candidates)if(Input.GetKeyDown(key)){
                int i=listening;listening=-1;
                SetBinding(i,NameKey(key,Modifiers()));break;
            }
            return true;
        }
        private static bool NativeTyping()
        {
            var e=EventSystem.current;
            if(e==null||e.currentSelectedGameObject==null)return false;
            var f=e.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>();
            return f!=null&&f.isFocused;
        }
        private static bool ExactKey(int expected,int observed,bool pressed,bool system,bool typing)
        {
            return pressed && !system && !typing && expected==observed;
        }
        private bool ShortcutPressed()
        {
            if(!Input.anyKeyDown)return false;
            int m=Modifiers();
            bool reserved=SystemChord(), typing=NativeTyping();
            // Ctrl+Shift+Home recovers the shared menu. Leave F10 release to UMM.
            typing|=textFocused&&visible;
            for(int i=0;i<hot.Length;i++)
            {
                if(hot[i]==KeyCode.None||!ExactKey(modifiers[i],m,Input.GetKeyDown(hot[i]),reserved,typing))continue;
                // A player may have reassigned the manager while this scene stayed open.
                if(managerHost && i>0)RefreshManagerKey();
                if(Reserved(hot[i],m)||NativeBinding(hot[i],m)){notice="ui.conflict";return false;}
                if(i==0)return true;
                if(GameState.s_playerCharacter==null||GameState.IsLoading||Cutscene.CutsceneActive||
                    Conditionals.IsInConversation()||InXile.Combat.CombatState.IsInCombatIncludingStartupAndShutdown()||
                    inXile.UI.TTON.Windows.IsAnyWindowOpen()||review!=null||target!=null)return false;
                if(!visible) Open();
                if(visible)OpenPage(i-1);
                return false;
            }
            return false;
        }
        private void DrawBindings()
        {
            if(managerHost && Time.frameCount%120==0 && Event.current.type==EventType.Layout)RefreshManagerKey();
            if(bindingMoved)GUILayout.Label(language.Format("desk.keyMoved",Chord()),wrap);
            GUILayout.Label(Text("desk.bindHelp"),wrap);
            Bindings17();
            string[] pages=native.Sections;
            for(int i=0;i<chords.Length;i++)
            {
                int index=i;
                GUILayout.BeginHorizontal();
                GUILayout.Label(i==0?Text("ui.shortcut"):RailLabel(i-1,pages)+" · "+NativeToolkit.PageId(i-1),wrap,GUILayout.Width(ContentWidth*.40f));
                Button(listening==i?Text("desk.waitKey"):chords[i],delegate {listening=index;notice=null;});
                if(i>0)Button(Text("ui.clear"),delegate {SetBinding(index,"-");});
                GUILayout.EndHorizontal();
            }
        }
        private void ConfigureDesks()
        {
            NativeToolkit.InventoryConfigure(preferences);
            NativeToolkit.ExplorationConfigure(preferences);
            NativeToolkit.NarrativeConfigure(preferences, !preferenceFaulted);
        }
        private int failed;
        private void Fault(int mask,Exception e)
        {
            failed |= mask;
            log.Log("Wellspring","Warning","TSUNAMI_OPTION_SUSPENDED group="+mask+" kind="+e.GetType().Name);
        }
        private void TickDesks()
        {
            if((failed&1)==0)try{NativeToolkit.InventoryTick(true);}catch(Exception e){Fault(1,e);}
            if((failed&2)==0)try{NativeToolkit.ExplorationTick(visible);}catch(Exception e){Fault(2,e);}
            if((failed&4)==0)try{NativeToolkit.NarrativeTick(visible);}catch(Exception e){Fault(4,e);}
        }
        private void StopDesks()
        {
            try{NativeToolkit.InventoryShutdown();}catch(Exception e){Fault(1,e);}
            try{NativeToolkit.ExplorationShutdown();}catch(Exception e){Fault(2,e);}
            try{NativeToolkit.NarrativeShutdown();}catch(Exception e){Fault(4,e);}
            foreach(Texture2D t in art)if(t!=null)UnityEngine.Object.Destroy(t);
            if(book!=null)UnityEngine.Object.Destroy(book);
        }
        private void TogglePin()
        {
            var copy=new List<int>(pins);
            if(!copy.Remove(section))copy.Add(section);
            string v=copy.Count==0?"-":string.Join(",",copy.ConvertAll(delegate(int n){return n.ToString();}).ToArray());
            if(Save(new Dictionary<string,string>{{"desk.pins",v}})){pins.Clear();pins.AddRange(copy);}
        }
    }
}
