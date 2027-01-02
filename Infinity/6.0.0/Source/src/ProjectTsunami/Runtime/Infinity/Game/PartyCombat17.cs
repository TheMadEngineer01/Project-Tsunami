// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly List<WeakReference> dismissed17=new List<WeakReference>();
        private static string recovered17;

        private static bool Dismissed17(object tracker)
        {
            for(int i=dismissed17.Count-1;i>=0;i--) {
                object current=dismissed17[i].Target;
                if(current==null) dismissed17.RemoveAt(i);
                else if(ReferenceEquals(current,tracker))return true;
            }
            return false;
        }

        private static string Modifiers17()
        {
            int incoming=ExplorationPolicy.AttackScale(-1,ex.Guard,ex.Incoming,ex.Outgoing);
            return "Party roll "+PartyPolicy17.Signed(ex.HitParty)+" · critical "+PartyPolicy17.Signed(ex.CritParty)+
                " · enemy roll "+PartyPolicy17.Signed(ex.HitHostile)+" · critical "+PartyPolicy17.Signed(ex.CritHostile)+
                " · incoming "+incoming+"%"+(ex.Guard!=0?" (guard overrides "+ex.Incoming+"%)":"")+
                " · outgoing "+ex.Outgoing+"% · hostile targeting "+(ex.Untargetable!=0?"blocked":"normal")+
                " · new cooldowns "+(ex.Timers!=0?"cleared":"normal")+" · future party summon duration "+ex.Summons+
                "% · return lost HP "+ex.Healing+"% · pools "+ex.Recover+"%";
        }

        private static void Recover17(RecoverySnapshot data,SavedPool entry,Recovery17 report,bool apply)
        {
            if (!ExMember(entry.actor) || entry.actor.GetStat(entry.stat)!=entry.pool ||
                entry.pool.Maximum!=entry.maximum) { report.Skipped++; return; }
            bool health=entry.stat==Stat.Health;
            int factor=health ? Math.Min(data.hp,ex.Healing) : Math.Min(data.resources,ex.Recover);
            int before=entry.pool.Current;
            int projected=report.Preview(health,entry.value,before,entry.maximum,factor);
            if (apply && projected>0) {
                entry.actor.HealStat(entry.stat,projected,entry.actor,false,false);
                if(entry.actor.GetStat(entry.stat)!=entry.pool) report.Skipped++;
                else report.Observe(health,entry.pool.Current-before);
            }
        }

        private void Report17()
        {
            See("Active combat rules",Modifiers17());
            if(exRecovery!=null) {
                var report=new Recovery17();
                foreach(SavedPool entry in exRecovery.entries) Recover17(exRecovery,entry,report,false);
                See("Losses so far · return once after combat",report.Summary(false));
            }
            else if(recovered17!=null) See("Last Crisis",recovered17);
            else See("Recovery","Enabled before combat only. Peaceful, interrupted and reloaded encounters do not restore points.");
        }
    }
}
