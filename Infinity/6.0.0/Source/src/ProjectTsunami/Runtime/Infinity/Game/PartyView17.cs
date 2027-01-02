// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using Game.Character;
using Game.Character.Advancement;
using InXile;
using InXile.Combat;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private readonly List<string> actors17=new List<string>(), names17=new List<string>();
        private readonly Dictionary<string,int> effort17=new Dictionary<string,int>();
        private string chosen17, previous17, owner17;
        private Guid priorSession17;
        private Turn activeTurn17;
        private static string original17;
        private bool backup17=true;

        internal string Recipient17
        {
            get { int i=actors17.IndexOf(chosen17); return i<0 ? "All party members" : names17[i]; }
        }

        internal void NextActor17()
        {
            int i=actors17.IndexOf(chosen17)+1;
            chosen17=i>=actors17.Count ? null : actors17[i];
        }
        internal void ShowOwner17(string owner) { chosen17=owner; }

        private IEnumerable<PC> Recipients17()
        {
            foreach (PC pc in Characters())
            {
                DescribeActor(pc);
                if (IsDirectory || chosen17==null || chosen17==rowOwner) yield return pc;
            }
            DescribeActor(null);
        }

        private string Record17(PC actor)
        {
            var record="Party · "+N(player.shins)+" shins";
            if (actor==null) return record;
            record+=" · "+Clean(actor.Name())+ActorTag(actor)+" · "+N(actor.UnspentXP)+" XP";
            foreach(Stat stat in Pools) {
                StatPool pool=actor.GetStat(stat);
                if (pool!=null) record+=" · "+PoolName(stat)+" "+N(pool.Current)+"/"+N(pool.Maximum);
            }
            return record;
        }

        internal void Remember17(int page,string result,NativeReview current)
        {
            if (!PartyPolicy17.RecipientPage(page) || page>=20 || current==null || current.Row==null ||
                result==null || !result.StartsWith(T("result"),StringComparison.Ordinal)) return;
            try {
                string key=current.Row.OwnerKey;
                PC found=null;
                foreach(PC actor in Characters()) {
                    DescribeActor(actor);
                    if(key==rowOwner) { found=actor; break; }
                }
                previous17=Record17(found);
                priorSession17=session;
                owner17=key;
            } catch(Exception) { previous17=null; }
            finally { DescribeActor(null); }
        }

        private void PartySearch17(int page)
        {
            if(IsDirectory) return;
            activeTurn17=null;
            effort17.Clear();
            if(!PartyPolicy17.RecipientPage(page)) return;
            actors17.Clear();
            names17.Clear();
            PC previousActor=null;
            foreach (PC actor in Characters()) {
                DescribeActor(actor);
                actors17.Add(rowOwner);
                names17.Add(Clean(actor.Name())+ActorTag(actor));
                if (owner17==rowOwner) previousActor=actor;
            }
            DescribeActor(null);
            if(!actors17.Contains(chosen17)) chosen17=null;
            if(page==0 && previous17!=null && (owner17==null || chosen17==null || owner17==chosen17)) {
                See("Last confirmed in this run"+(priorSession17==session?"":" · previous session"),previous17);
                See("Current reading",Record17(previousActor)+(owner17!=null && previousActor==null?" · previous recipient absent":""));
            }
        }

        internal string Cost17(NativeReview current)
        {
            int first;
            return effort17.TryGetValue(current.Row.OwnerKey+"|"+current.Row.Label,out first) ?
                PartyPolicy17.AfterSpend(current.Row.Current,current.Requested,first) : null;
        }

        private string Reason17(PC pc)
        {
            return PartyPolicy17.Blocked(writable && Eligible(pc),pc.AvailableFreeAdvancements().Count!=0,
                pc.MidTier+1>=CharacterExperience.StepsPerTier,pc.UnspentXP,pc.GetCostToAdvance());
        }

        internal bool InvalidTurn17(NativeRow row)
        {
            if(row==null || !row.CanEdit) return false;
            try { return activeTurn17==null || !activeTurn17.Unchanged() || !row.Consistent(); }
            catch(Exception) { return true; }
        }

        private static string Waiting17()
        {
            try {
                if(MonoBehaviourSingleton<CombatManager>.HasInstance()) {
                    var manager=MonoBehaviourSingleton<CombatManager>.GetInstance();
                    if(manager.CombatDirector!=null && manager.CombatDirector.IsPeacefulCrisis)
                        return "Peaceful Crisis. No combat action can be changed.";
                    if(!manager.IsCurrentlyPlayersTurn()) return "Wait for a party member’s turn.";
                    if(manager.CurrentCombatant!=null && manager.CurrentCombatant.IsDoingAction)
                        return "Wait for the current action or animation to finish.";
                }
            } catch(Exception) { }
            return "Refresh during an idle, living party member’s turn.";
        }

        private void Slots17(Dictionary<int,string> files)
        {
            if(IsDirectory || files.Count==0) return;
            bool backup=backup17;
            Edit("Back up deleted plans",backup?"Keep a separate .bak file":"No backup",backup?1:0,0,1,backup?0:1,
                "nView",delegate { return backup17==backup; },delegate(int value) {
                    backup17=value==1; return backup17?"Backups on":"Backups off";
                });
            foreach (var entry in files)
            {
                int slot=entry.Key;
                string snapshot=entry.Value;
                if (string.IsNullOrEmpty(snapshot)) { See("Plan "+slot,"Unreadable file. Preserved."); continue; }
                string title=Clean(PartyPolicy17.PlanName(snapshot,slot));
                string preview=Clean(snapshot.Trim().Replace("\r","").Replace("\n"," · "));
                See(title,preview);
                Edit("Delete "+title,(backup?"Move to a unique .bak file":"Permanent deletion without backup")+" · "+preview,
                    1,0,0,0,"nView",delegate { return backup==backup17 && ReadDraft(slot)==snapshot; },
                    delegate(int ignored) {
                        if(backup!=backup17 || ReadDraft(slot)!=snapshot) return null;
                        string path=DraftPath(slot);
                        if (backup) File.Move(path,ModuleConfiguration.OrdinaryPath(path+"."+Guid.NewGuid().ToString("N")+".bak"));
                        else File.Delete(path);
                        return !File.Exists(path) ? (backup?"Backed up":"Deleted") : null;
                    });
            }
        }
    }
}
