// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;
using InXile.Input;
using inXile.UI;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private void Links17(params int[] pages)
        {
            string[] labels=native.Sections;
            GUILayout.BeginHorizontal();
            foreach(int page in pages) {
                int go=page;
                Button(RailLabel(go,labels),delegate { OpenPage(go); });
            }
            GUILayout.EndHorizontal();
        }

        private void DrawParty17()
        {
            if(PartyPolicy17.RecipientPage(section) && rows!=null)
                Button("Recipient · "+native.Recipient17+"   ›",delegate { native.NextActor17(); Query(); });
            switch(section) {
                case 0:
                    GUILayout.Label("Change current points here. Raw Edge is the base value. Effective Edge includes modifiers, which can expire.",wrap);
                    Links17(1,20); break;
                case 1:
                    GUILayout.Label("Training buys permanent growth. Use The Last Castoff for spendable points.",wrap);
                    Links17(0,22); break;
                case 2:
                    GUILayout.Label("Train a known ability here. Learn in Ability rules, clear one timer in Crisis or compare a saved plan.",wrap);
                    Links17(22,6,21); break;
                case 6:
                    GUILayout.Label("Keep a separate save before a Crisis. Refresh on an idle party turn. Clearing a timer restores neither uses nor points.",wrap);
                    Links17(16);
                    Button("Game options · hostile turn pacing",OpenPace17); break;
                case 16:
                    GUILayout.Label("Only eligible hostile exchanges change. Uses, points, self damage and scripted outcomes follow game rules.",wrap);
                    Links17(6);
                    Button("Game options · hostile turn pacing",OpenPace17); break;
                case 20:
                    GUILayout.Label("Temporary bonuses may change effective Edge. Unknown amounts have no verified source.",wrap);
                    Links17(0); break;
                case 21:
                    GUILayout.Label("Each purchase costs XP separately. The game handles tier changes and free choices.",wrap);
                    Links17(1,22); break;
                case 22:
                    GUILayout.Label("Learn new abilities here. Train a known one in Abilities. Free and tier choices open the game sheet. Crisis timers do not change ranks.",wrap);
                    Links17(2,21,6); break;
            }
        }

        private void Companions17()
        {
            int proposed=4,count=0,highest=-1;
            bool enabled=false, loaded=false;
            var roster=new List<string>();
            foreach(var opt in options) {
                if(opt.Module!="org.jecs.tidesmod.expandedparty")continue;
                string value;
                if(!pending.TryGetValue(opt.Key,out value))value=opt.ReadSaved(preferences);
                if(opt.Key.EndsWith(".Party.MaximumActivePartySize",StringComparison.Ordinal))int.TryParse(value,out proposed);
                if(opt.Key.EndsWith(".General.Enabled",StringComparison.Ordinal))enabled=value=="true";
            }
            if(!enabled)proposed=4;
            try {
                if(GameState.s_playerCharacter!=null && !GameState.IsLoading) {
                    var p=Party.GetInstance();
                    if(p!=null && p.PartyMembers!=null) {
                        for(int i=0;i<p.PartyMembers.Length;i++) {
                            var member=p.PartyMembers[i];
                            if(member==null || member.Secondary)continue;
                            highest=i; count++;
                            roster.Add((i+1)+" "+(member.Mob==null?"?":member.Mob.Name()));
                        }
                        loaded=true;
                    }
                }
            } catch(Exception) { loaded=false; }
            int running=TidesMod.ExpandedParty.Plugin.EffectiveCapacity;
            GUILayout.Label("Active "+(loaded?count.ToString():"unknown")+" · running limit "+running+" · after restart "+proposed,wrap);
            if(loaded)GUILayout.Label(string.Join(" · ",roster.ToArray()),wrap);
            if(loaded && !PartyPolicy17.CapFits(count,highest,proposed))
                GUILayout.Label("Dismiss excess companions and close any gaps in the roster before saving these settings.",wrap);
            if(!enabled || proposed<running)GUILayout.Label("Keep a separate manual save before lowering the limit or disabling expansion.",wrap);
            GUILayout.Label("Roster size changes capacity only. Story requirements and allowing both companions are separate. Performance shows observed reserve XP and party events.",wrap);
            Links17(0,24);
            Button("Companion content",delegate { SetTab(4); });
        }

        private int previousPad17,routeFace17=-1,routeIndex17;
        private string reset17;

        private int Bound17(int face)
        {
            string stored=preferences.Read("party.pad."+face,"-");
            for(int i=0;i<chords.Length-1;i++) if(NativeToolkit.PageId(i)==stored)return i+1;
            return 0;
        }

        private bool Route17(int slot)
        {
            if(slot<=0 || !visible || !NativeToolkit.HasGameFocus() || lastFeature!=null || !CanLeaveTools() ||
                textFocused || NativeTyping() || listening>=0 || review!=null || target!=null || GameState.IsLoading) {
                previousPad17=15; return false;
            }
            int mask=0;
            for(int i=0;i<4;i++) if(Input.GetKey(ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button0+i,slot)))mask|=1<<i;
            bool modifier=Input.GetKey(ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button9,slot));
            int face=PartyPolicy17.Press(mask,previousPad17,modifier);
            previousPad17=mask;
            if(!modifier || mask==0) return false;
            if(face>=0) {
                int i=Bound17(face);
                if(i==0)return false;
                OpenPage(i-1);
            }
            return true;
        }

        private string Default17()
        {
            for(int i=0;i<Keys.Length;i++) {
                bool manager=managerHost && i==0;
                KeyCode key=manager?KeyCode.F9:Keys[i];
                int mask=manager?3:1;
                if(Available(key,mask,0))return NameKey(key,mask);
            }
            return null;
        }

        private void Bindings17()
        {
            string[] pages=native.Sections;
            GUILayout.Label(log.LoaderName+" · "+Chord()+" · Ctrl+F7 or both bumpers opens Infinity · Ctrl+Shift+Home recovers it",wrap);
            if(managerHost)GUILayout.Label("UMM reserves Ctrl+F10 and "+(managerKey==KeyCode.None?"its manager shortcut":NameKey(managerKey,managerMask)),wrap);
            GUILayout.Label("Select a keyboard binding and press its replacement. Cancel with Escape or controller Back. In the open Toolkit hold R3 and tap one assigned face button.",wrap);
            if(reset17==null) {
                Button(Text("desk.resetKey"),delegate { reset17=Default17(); if(reset17==null)notice="ui.conflict"; });
            } else {
                GUILayout.Label("Menu only · "+Chord()+" → "+reset17+" · individual page bindings stay unchanged",wrap);
                Button("Apply reset",delegate {
                    if(reset17==Default17()) SetBinding(0,reset17);
                    else notice="ui.conflict";
                    reset17=null;
                });
                Button(Text("ui.cancel"),delegate { reset17=null; });
            }
            string[] faces={"A / Square","B / Cross","X / Circle","Y / Triangle"};
            for(int f=0;f<4;f++) {
                int face=f;
                int existing=Bound17(face);
                Button("R3 + "+faces[face]+" · "+(existing==0?"—":RailLabel(existing-1,pages)),delegate {
                    routeFace17=face; routeIndex17=Bound17(face);
                });
                if(routeFace17!=face)continue;
                GUILayout.BeginHorizontal();
                Button("‹",delegate {routeIndex17=(routeIndex17+pages.Length)%(pages.Length+1);});
                GUILayout.Label(routeIndex17==0?Text("ui.clear"):RailLabel(routeIndex17-1,pages),wrap);
                Button("›",delegate {routeIndex17=(routeIndex17+1)%(pages.Length+1);});
                GUILayout.EndHorizontal();
                Button("Assign controller shortcut",delegate {
                    string id=routeIndex17==0?"-":NativeToolkit.PageId(routeIndex17-1);
                    if(Save(new Dictionary<string,string>{{"party.pad."+face,id}})) {
                        routeFace17=-1; notice="panel.saved";
                    }
                });
                Button(Text("ui.cancel"),delegate {routeFace17=-1;});
            }
        }

        private bool Capture17(int slot)
        {
            if(tab!=8 || !visible) { routeFace17=-1; reset17=null; }
            if(listening>=0 || routeFace17>=0 || reset17!=null) {
                var module=UIManager.StandaloneInput;
                bool ps=module!=null && module.submitButton!=null && module.submitButton.EndsWith(" PS4 Controller",StringComparison.Ordinal);
                if(Input.GetKeyDown(KeyCode.Escape) || slot>0 && Input.GetKeyDown(ControllerButton(slot,ps,true))) {
                    listening=-1; routeFace17=-1; reset17=null; return true;
                }
            }
            return CaptureKey() || Route17(slot);
        }
    }
}
