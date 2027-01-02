// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Reflection;
using Combat;
using Game.Character;
using InXile;
using InXile.Combat;
using SDK.Toolbox.Tasks;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static bool ExFight()
        {
            if (!ExClear() || !MonoBehaviourSingleton<CombatManager>.HasInstance()) return false;
            CombatManager manager = MonoBehaviourSingleton<CombatManager>.GetInstance();
            return manager != null && manager.IsInCombatExcludingStartupAndShutdown
                && manager.CombatDirector != null && !manager.CombatDirector.IsPeacefulCrisis;
        }

        private static bool ExMember(PC actor)
        {
            Party roster = Party.GetInstance();
            return actor != null && !actor.IsReflection && !actor.IsDead() && roster != null && roster.IsInParty(actor);
        }

        private static bool ExParticipant(Mob actor)
        {
            return actor != null && actor.Combatant != null && actor.Combatant.ActiveInCombat && !actor.Combatant.IsDead
                && actor.Combatant.Mob == actor && actor.faction != null && !actor.IsDead();
        }

        // Positive for party attacks, negative for incoming hostility, zero otherwise.
        private static int ExPair(Mob actor, Mob target)
        {
            if (!ExParticipant(actor) || !ExParticipant(target) || actor == target || !ExFight()) return 0;
            bool outgoing = ExMember(actor as PC) && target is NPC;
            bool incoming = ExMember(target as PC) && actor is NPC;
            if (!outgoing && !incoming) return 0;
            Mob hostile = outgoing ? target : actor;
            if (hostile.Combatant.IsPlayerControlled() || hostile.GetComponent<CompanionInstanceID>() != null) return 0;
            if (!actor.faction.IsHostile(target.faction) || !target.faction.IsHostile(actor.faction)) return 0;
            return outgoing ? 1 : -1;
        }

        private static bool ExDamageHook()
        {
            return ExHook("damage",typeof(Mob),"DoTakeDamage","ExDamage",null);
        }

        private static void ExDamage(Mob __instance, ref int __1, IAbilityUser __2, bool __4)
        {
            // Native scripted KillCharacter requests silent damage. Self damage and
            // expenditure of a pool are not incoming attacks.
            if (!__4 || __1 <= 0 || ex.Guard == 0 && ex.Incoming == 100 && ex.Outgoing == 100) return;
            try
            {
                int pair = ExPair(__2 as Mob,__instance);
                if (pair == 0) return;
                int factor = ExplorationPolicy.AttackScale(pair,ex.Guard,ex.Incoming,ex.Outgoing);
                __1 = ExplorationPolicy.Scale(__1,factor,int.MaxValue,true);
            }
            catch { ex.Guard = 0; ex.Incoming = ex.Outgoing = 100; exErrors++; }
        }

        private static void ExCooldown(ActiveAbility __instance)
        {
            if (ex.Timers == 0) return;
            try
            {
                PC actor = __instance.Owner as PC;
                if (ExFight() && ExParticipant(actor) && LiveTimerAbility(actor,__instance) && __instance.IsInCooldownRecovery())
                    __instance.ForceCooldownComplete();
            }
            catch { ex.Timers = 0; exErrors++; }
        }

        private static void ExEnemy(CombatantFilter_Faction.TargetType __0, Faction __1, Faction __2, ref bool __result)
        {
            if (ex.Untargetable == 0 || !__result || __0 != CombatantFilter_Faction.TargetType.ENEMY || __1 == null || __2 == null) return;
            try { if (ExPair(__1.GetComponent<Mob>(),__2.GetComponent<Mob>()) < 0) __result = false; }
            catch { ex.Untargetable = 0; exErrors++; }
        }

        private static void ExHittable(CombatantFilter_CanHit __instance, GameObject ___attacker)
        {
            if (ex.Untargetable == 0 || ___attacker == null) return;
            try
            {
                NPC actor = ___attacker.GetComponent<NPC>();
                if (actor == null || __instance.untargetableExclusion != CombatantFilter_CanHit.UntargetableExclusion.EXCLUDE) return;
                AITargetingInfoList targets = __instance.scoredCombatantList.Value;
                if (targets == null) return;
                for (int i=targets.Count-1; i>=0; --i)
                {
                    Combatant candidate = targets[i].clickTargets[0].GetCombatant();
                    if (candidate != null && ExPair(actor,candidate.Mob) < 0) targets.RemoveAt(i);
                }
            }
            catch { ex.Untargetable = 0; exErrors++; }
        }

        private static bool ExTargetHooks()
        {
            return ExHook("enemy",typeof(CombatantFilter_Faction),"IsMatchingFaction",null,"ExEnemy")
                && ExHook("candidate",typeof(CombatantFilter_CanHit),"DoFilterLogic",null,"ExHittable");
        }

        private static bool ExRollHook()
        {
            return ExHook("roll",typeof(AbilityDifficultTask),"Create",null,"ExRoll",
                typeof(IAbilityUser),typeof(UsableAbility),typeof(ClickTargetInfo),typeof(int),typeof(int),typeof(bool));
        }

        private static void ExRoll(AbilityDifficultTask __result)
        {
            if (ex.HitParty == 0 && ex.HitHostile == 0 && ex.CritParty == 0 && ex.CritHostile == 0) return;
            try
            {
                if (__result == null || !(__result.ability is UsableAbilitySingleTargetVsDefense)) return;
                int pair = ExPair(__result.user as Mob,__result.target.GetComponent<Mob>());
                if (pair == 0) return;
                int hit = pair > 0 ? ex.HitParty : ex.HitHostile;
                int crit = pair > 0 ? ex.CritParty : ex.CritHostile;
                if (hit != 0 || crit != 0)
                    __result.userModifiers.Add(new TaskModifier { bonus=hit, critRangeBonus=crit, description="Project Tsunami" });
            }
            catch { ex.HitParty = ex.HitHostile = ex.CritParty = ex.CritHostile = 0; exErrors++; }
        }

        private static void ExSummon(Fettle_TrackSummon __instance, GameObject __0, GameObject ___summonedMob)
        {
            if (ex.Summons == 100 || __0 == null || ___summonedMob != null) return;
            try
            {
                PC owner = __instance.Creator as PC;
                if (!ExFight() || !ExMember(owner) || !ExParticipant(owner)
                    || __instance.duration != GameUtilities.DurationTimeframes.ROUND
                    || __instance.CurrentDurationTime != __instance.durationTime || __instance.durationTime < 1
                    || __instance.durationTime > 100 || __instance.durationTime != (int)__instance.durationTime) return;
                __instance.SetDuration(ExplorationPolicy.Scale((int)__instance.durationTime,ex.Summons,200,false));
            }
            catch { ex.Summons = 100; exErrors++; }
        }

        private static readonly FieldInfo exSummonedActor = typeof(Fettle_TrackSummon).GetField("summonedMob",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly FieldInfo exObjectives = typeof(DefaultCombatDirector).GetField("crisisObjectives",BindingFlags.Instance|BindingFlags.NonPublic);

        private static bool ExEncounter(CombatManager manager)
        {
            if (!ExFight() || manager == null || manager != MonoBehaviourSingleton<CombatManager>.GetInstance()
                || manager.CombatDirector.GetType() != typeof(DefaultCombatDirector) || exSummonedActor == null
                || exObjectives == null || exObjectives.FieldType != typeof(string)) return false;
            DefaultCombatDirector director = (DefaultCombatDirector)manager.CombatDirector;
            return !director.useRespawnOverrides && !director.useEndConversation && director.endConversation == null
                && string.IsNullOrEmpty((string)exObjectives.GetValue(director));
        }

        private static bool ExTemporary(NPC host, NPC target, PC actor, Fettle_TrackSummon tracker)
        {
            if (host == null || target == null || host == target || tracker == null || exSummonedActor == null
                || !ReferenceEquals(tracker.Creator,host) || tracker.duration != GameUtilities.DurationTimeframes.ROUND
                || tracker.CurrentDurationTime <= 0 || exSummonedActor.GetValue(tracker) as GameObject != target.gameObject
                || ExPair(actor,host) != 1 || ExPair(actor,target) != 1 || !host.faction.IsFriendly(target.faction)) return false;
            InstanceID id = target.GetComponent<InstanceID>();
            if (id != null && id.Guid != Guid.Empty || target.GetComponent<GlobalInstanceID>() != null
                || target.GetComponent<SpecialCharacterInstanceID>() != null || target.GetComponent<NPCDialogue>() != null
                || target.GetComponent<NPCDialogueCrisis>() != null || target.GetComponent<ScriptEvent>() != null) return false;
            foreach (Fettle f in host.GetFettles()) if (ReferenceEquals(f,tracker)) return true;
            return false;
        }

        private void ExHostiles()
        {
            if (!inBattle || !ExFight()) return;
            CombatManager manager = MonoBehaviourSingleton<CombatManager>.GetInstance();
            PC actor = manager.CurrentCombatant == null ? null : manager.CurrentCombatant.Mob as PC;
            if (!manager.IsCurrentlyPlayersTurn() || !ExMember(actor) || !ExEncounter(manager))
            {
                See(T("exDismiss"),T("exProtected"));
                return;
            }
            Turn turn = new Turn(manager);
            if (!turn.Unchanged()) return;
            int eligible = 0;
            foreach (Combatant source in manager.LivingCombatants)
            {
                NPC host = source.Mob as NPC;
                if (host == null || ExPair(actor,host) != 1) continue;
                foreach (Fettle f in host.GetFettles())
                {
                    Fettle_TrackSummon tracker = f as Fettle_TrackSummon;
                    if (tracker == null) continue;
                    GameObject entity = exSummonedActor.GetValue(tracker) as GameObject;
                    NPC target = entity != null ? entity.GetComponent<NPC>() : null;
                    if (!ExTemporary(host,target,actor,tracker)) continue;
                    ++eligible;
                    int hp = target.GetHealth();
                    string identity17=Clean(target.Name())+" #"+N(target.GetInstanceID());
                    if(Dismissed17(tracker)) { See(identity17,"Waiting for native summon removal."); continue; }
                    Func<bool> valid = delegate {
                        return !Dismissed17(tracker) && turn.Unchanged() && ExEncounter(manager) && ExTemporary(host,target,actor,tracker) && target.GetHealth() == hp;
                    };
                    Edit(T("exDismiss")+" · "+identity17,"Existing hostile summon · "+Clean(host.Name())+" · "+T("health")+" "+N(hp),
                        1,0,0,0,"exDismissEffect",valid,delegate(int ignored) {
                            if (!valid()) return null;
                            dismissed17.Add(new WeakReference(tracker));
                            host.RemoveFettle(tracker);
                            foreach (Fettle check in host.GetFettles()) if (ReferenceEquals(check,tracker)) return "Native removal pending";
                            return "0";
                        });
                }
            }
            if (eligible == 0) See(T("exDismiss"),T("exProtected"));
        }

        private sealed class RecoverySnapshot
        {
            internal CombatDirector director;
            internal float deadline;
            internal int hp, resources;
            internal readonly List<SavedPool> entries = new List<SavedPool>();
        }
        private sealed class SavedPool
        {
            internal PC actor;
            internal Stat stat;
            internal StatPool pool;
            internal int value, maximum;
        }
        private static RecoverySnapshot exRecovery;
        private static int exSettled;
        private static readonly Stat[] exPools = { Stat.Health,Stat.Might,Stat.Speed,Stat.Intellect };

        private static void ExCrisisStart(EventInfo_CrisisStarted info)
        {
            recovered17=null; dismissed17.Clear();
            exRecovery = null;
            if (ex.Healing == 0 && ex.Recover == 0) return;
            try
            {
                if (!ExStandard() || !MonoBehaviourSingleton<CombatManager>.HasInstance()) return;
                CombatManager manager = MonoBehaviourSingleton<CombatManager>.GetInstance();
                if (!manager.IsInCombatIncludingStartupExcludingShutdown || manager.CombatDirector == null || manager.CombatDirector.IsPeacefulCrisis) return;
                RecoverySnapshot entry = new RecoverySnapshot { director=manager.CombatDirector, hp=ex.Healing, resources=ex.Recover };
                foreach (Combatant c in manager.LivingCombatants)
                {
                    PC actor = c.Mob as PC;
                    if (!ExMember(actor)) continue;
                    foreach (Stat stat in exPools)
                    {
                        StatPool pool = actor.GetStat(stat);
                        if (pool != null && pool.Current > 0 && pool.Current <= pool.Maximum)
                            entry.entries.Add(new SavedPool { actor=actor, stat=stat, pool=pool, value=pool.Current, maximum=pool.Maximum });
                    }
                }
                exRecovery = entry;
            }
            catch { exRecovery = null; exErrors++; }
        }

        private static void ExCrisisEnd(EventInfo_CrisisEnded info)
        {
            if (exRecovery == null || exRecovery.deadline != 0) return;
            try
            {
                if (!ExStandard() || info.Director == null || exRecovery.director != info.Director || info.Director.IsPeacefulCrisis)
                    exRecovery = null;
                else exRecovery.deadline = Time.realtimeSinceStartup + 30;
            }
            catch { exRecovery = null; exErrors++; }
        }

        private static void ExSettle()
        {
            RecoverySnapshot data = exRecovery;
            if (data.deadline == 0) return;
            if (Time.realtimeSinceStartup > data.deadline || !ExStandard()) { exRecovery = null; return; }
            if (CombatInProgress() || !ExClear()) return;
            exRecovery = null;
            var report17=new Recovery17();
            foreach (SavedPool entry in data.entries) Recover17(data,entry,report17,true);
            recovered17=report17.Summary(true);
            ++exSettled;
        }

        private static bool ExTimerHook()
        {
            return ExHook("cooldown",typeof(ActiveAbility),"TriggerCooldown",null,"ExCooldown");
        }

        private static bool ExSummonHook()
        {
            return exSummonedActor != null && ExHook("summon",typeof(Fettle_TrackSummon),"SetSummon","ExSummon",null);
        }

        private static void ExResetCombat()
        {
            ex.Guard = ex.Timers = ex.Untargetable = ex.Healing = ex.Recover = 0;
            ex.Incoming = ex.Outgoing = ex.Summons = 100;
            ex.HitParty = ex.HitHostile = ex.CritParty = ex.CritHostile = 0;
            exRecovery = null;
        }

        private void ExCrisisMenu()
        {
            Report17();
            ExToggle("Guard",delegate {return ex.Guard;},delegate(int n){ex.Guard=n;},ExDamageHook,null);
            ExToggle("Timers",delegate {return ex.Timers;},delegate(int n){ex.Timers=n;},ExTimerHook,null);
            ExToggle("Target",delegate {return ex.Untargetable;},delegate(int n){ex.Untargetable=n;},ExTargetHooks,null);
            ExPercent("Incoming",delegate {return ex.Incoming;},delegate(int n){ex.Incoming=n;},25,300,ExDamageHook);
            ExPercent("Outgoing",delegate {return ex.Outgoing;},delegate(int n){ex.Outgoing=n;},25,300,ExDamageHook);
            ExPercent("Summons",delegate {return ex.Summons;},delegate(int n){ex.Summons=n;},50,200,ExSummonHook);
            ExSetting("HitParty",delegate {return ex.HitParty+5;},delegate(int n){ex.HitParty=n-5;},0,10,ex.HitParty==0 ? 6 : 5,T("exAttack"),null,ExRollHook);
            ExSetting("HitHostile",delegate {return ex.HitHostile+5;},delegate(int n){ex.HitHostile=n-5;},0,10,ex.HitHostile==0 ? 4 : 5,T("exAttack"),null,ExRollHook);
            ExSetting("CritParty",delegate {return ex.CritParty+3;},delegate(int n){ex.CritParty=n-3;},0,6,ex.CritParty==0 ? 4 : 3,T("exCritical"),null,ExRollHook);
            ExSetting("CritHostile",delegate {return ex.CritHostile+3;},delegate(int n){ex.CritHostile=n-3;},0,6,ex.CritHostile==0 ? 2 : 3,T("exCritical"),null,ExRollHook);
            if (exSubscribed)
            {
                ExSetting("Heal",delegate {return ex.Healing;},delegate(int n){ex.Healing=n;},0,100,100,T("exReturn"),null,null);
                ExSetting("Recover",delegate {return ex.Recover;},delegate(int n){ex.Recover=n;},0,100,50,T("exReturn"),null,null);
            }
            if (ex.Guard + ex.Timers + ex.Untargetable + ex.Healing + ex.Recover > 0 || ex.Incoming != 100 || ex.Outgoing != 100
                || ex.Summons != 100 || ex.HitParty != 0 || ex.HitHostile != 0 || ex.CritParty != 0 || ex.CritHostile != 0)
                {
                string snapshot=Modifiers17();
                Edit(T("exReset"),"Restore defaults and discard pending recovery. Prior outcomes stay unchanged. "+snapshot,
                    1,0,0,0,"exSession",delegate {return ExStandard() && Modifiers17()==snapshot;},delegate(int ignored) { ExResetCombat(); return "0"; });
            }
            ExHostiles();
        }
    }
}
