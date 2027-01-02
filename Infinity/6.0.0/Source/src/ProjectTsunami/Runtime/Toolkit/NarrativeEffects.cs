// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Game.Character;
using Game.Character.Advancement;
using InXile;
using InXile.Combat;
using UnityEngine;
using Role = CompanionNames.Companions;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // Track one exact temporary copy. Native expiry, scene changes and reloads revoke this handle.
        // No removal by name or by template. No refresh on a non-stacking effect already present.
        private static Fettle storyCopy;
        private static PC storyOwner;
        private static int storyFavoritesOnly;

        private static void ForgetStoryCopy() { storyCopy = null; storyOwner = null; original17=null; }

        private static bool HasEffect(PC owner, Fettle exact)
        {
            if (owner == null || exact == null) return false;
            int count = 0;
            foreach (Fettle entry in owner.GetFettles()) if (ReferenceEquals(entry,exact)) count++;
            return count == 1;
        }

        private void EffectOptions()
        {
            int before = storyFavoritesOnly;
            Edit(T("nFavorites"),T("session"),before,0,1,1-before,"nView",delegate {
                return before == storyFavoritesOnly;
            },delegate(int target) { storyFavoritesOnly = target; return N(target); });
            if (storyCopy != null && (storyOwner==null || !party.IsInParty(storyOwner) || !HasEffect(storyOwner,storyCopy) || storyCopy.HasExpired_Duration())) ForgetStoryCopy();
            if (storyCopy == null) return;
            PC pc = storyOwner;
            Fettle effect = storyCopy;
            string name = Clean(effect.DisplayName);
            Edit(Clean(pc.Name()) + " · " + T("nRemove") + " · " + name,"Original · "+original17+" · Tracked copy · "+name+" → "+Clean(pc.Name())+" · "+T("nCopyHint"),1,0,0,0,"nRemove",delegate {
                return ReferenceEquals(effect,storyCopy) && ReferenceEquals(pc,storyOwner)
                    && Eligible(pc) && HasEffect(pc,effect) && !effect.HasExpired_Duration();
            }, delegate(int ignored) {
                pc.RemoveFettle(effect);
                ForgetStoryCopy();
                return !HasEffect(pc,effect) ? name : null;
            });
        }

        private void StatReport(PC pc)
        {
            string who = Clean(pc.Name()) + " · ";
            // Active effects come first so a full party cannot hide all effects behind the 64-row cap.
            foreach (Fettle effect in pc.GetFettles())
            {
                if (effect == null || effect.Template == null || effect.hidden) continue;
                try { EffectRows(pc,who,effect); }
                catch (Exception) { incomplete = true; }
            }
            if (storyFavoritesOnly != 0) return;
            var initial = pc.pcStats.InitialValues as PCStatsInitialValues;
            foreach (Stat stat in Pools)
            {
                StatPool pool = pc.GetStat(stat);
                if (pool == null) continue;
                int? start = initial == null ? (int?)null : stat == Stat.Might ? initial.mightStatPool :
                    stat == Stat.Speed ? initial.speedStatPool : initial.intellectStatPool;
                int armor = stat == Stat.Might ? pc.MightArmorCostTotal : stat == Stat.Speed ? pc.SpeedArmorCostTotal : 0;
                Breakdown(pc,who + PoolName(stat),pool,start,StatType.StatPool,stat,armor,
                    T("pool") + " " + N(pool.Current) + "/" + N(pool.Maximum));
                CharacterStat edge = stat == Stat.Might ? pc.pcStats.mightEdge :
                    stat == Stat.Speed ? pc.pcStats.speedEdge : pc.pcStats.intellectEdge;
                int? raw = initial == null ? (int?)null : stat == Stat.Might ? initial.mightEdge :
                    stat == Stat.Speed ? initial.speedEdge : initial.intellectEdge;
                Breakdown(pc,who + PoolName(stat) + " · " + T("edge"),edge,raw,StatType.Edge,stat,0,
                    "Raw Edge "+N(pc.GetRawEdge(stat))+" · Effective Edge "+N(pc.CalculateEdge(stat)) + " · " + T("effort") + " "
                        + N(pc.GetAllowableEffortLevel(stat)) + "/" + N(pc.GetMaximumEffortLevel(stat)));
            }
            Breakdown(pc,who + T("effort"),pc.pcStats.maxEffort,initial == null ? (int?)null : initial.maxEffort,
                StatType.Effort,Stat.Might,0,Stats(pc));
        }

        private static int Contributions(List<StatModifier> set, StatType kind, Stat stat)
        {
            int sum = 0;
            if (set != null) foreach (StatModifier row in set)
                if (row != null && row.StatType == kind && (kind == StatType.Effort || row.StatWhich == stat))
                    sum = checked(sum + row.TotalModifierAmount);
            return sum;
        }

        private void Breakdown(PC pc, string label, CharacterStat current, int? initial,
            StatType kind, Stat stat, int armor, string display)
        {
            // Keep the live sheet authoritative. Modifier records are attribution candidates, not
            // proof that a conditional source is currently applied. Reconcile any unexplained amount.
            int progression = 0, gear = 0, effects = 0;
            foreach (Ability a in pc.CharacterAbilities)
            {
                if (!(a is PassiveAbility) || a.Source == null) continue;
                if (a.IsGrantedByItem) gear = checked(gear + Contributions(a.StatModifiers,kind,stat));
                else if (a.Source.SourceType == InXile.Abilities.AbilitySources.AbilitySourceType.Progression)
                    progression = checked(progression + Contributions(a.StatModifiers,kind,stat));
            }
            foreach (Fettle item in pc.GetFettles())
                if (item != null && !item.hidden)
                    effects = checked(effects + Contributions(item.StatModifiers,kind,stat));
            string total = T("nBase") + " " + N(current.Base) + " · " + T("nBonus") + " " + N(current.Bonus)
                + " = " + N(current.Total) + " · " + display;
            string details = T("nObserved") + " · " + T("nStart") + " " + (initial.HasValue ? N(initial.Value) : "?")
                + " · " + T("training") + " " + N(progression) + " · " + T("gear") + " " + N(gear)
                + " · " + T("nEffects") + " " + N(effects) + " · " + T("nArmorCost") + " " + N(armor);
            long delta = current.Total - ((long)initial.GetValueOrDefault() + progression + gear + effects - armor);
            if (!initial.HasValue || delta != 0)
                details += " · " + T("unknown") + " " + (initial.HasValue ? delta.ToString(CultureInfo.InvariantCulture) : "?");
            See(label,total + " · " + details);
        }

        private static bool ShortBuff(PC pc, Fettle effect)
        {
            return effect != null && effect.GetType() == typeof(Fettle) && effect.Template != null
                && effect.Template.GetType() == typeof(Fettle_Template) && !effect.hidden && !effect.Template.hidden
                && !effect.AddedByGameRules() && !effect.Stacking && effect.allowedUses == -1 && effect.Template.allowedUses == -1
                && effect.category == Fettle.Category.Buff && effect.Template.category == Fettle.Category.Buff
                && effect.StatModifiers != null && effect.StatModifiers.Count > 0
                && ReferenceEquals(effect.Creator,pc) && !effect.HasExpired_Duration()
                && effect.duration == effect.Template.duration &&
                    (effect.duration == GameUtilities.DurationTimeframes.CRISIS || effect.duration == GameUtilities.DurationTimeframes.SLEEP)
                && effect.CurrentDurationTime >= 1 && effect.CurrentDurationTime <= 20
                && effect.CurrentDurationTime == Math.Floor(effect.CurrentDurationTime);
        }

        private static string FavoriteId(Fettle_Template template)
        {
            // The key stores one native template name, never an object path or localization string.
            string name = template.name;
            if (storySettings == null || !NarrativePolicy.Token(name) || name.Length > 76) return null;
            return name;
        }

        private static int FavoriteSlot(string id, out int open)
        {
            open = 0;
            if (id == null || storySettings == null) return 0;
            for (int i = 1; i <= 16; i++)
            {
                string value = storySettings.Read("story.fav." + N(i),"*");
                if (value == id) return i;
                if (value == "*" && open == 0) open = i;
            }
            return 0;
        }

        private void EffectRows(PC pc, string who, Fettle effect)
        {
            Fettle_Template template = effect.Template;
            string id = FavoriteId(template);
            int open, favorite = FavoriteSlot(id,out open);
            if (storyFavoritesOnly != 0 && favorite == 0) return;
            string title = who + (favorite > 0 ? "★ " : "") + Clean(effect.DisplayName);
            string origin = effect.Creator == null ? T("unknown") : Clean(effect.Creator.GetType().Name);
            if (effect.Creator is PC && (PC)effect.Creator != null) origin += " · " + Clean(((PC)effect.Creator).Name());
            string detail = effect.category + " · " + origin + " · " + effect.duration
                + (effect.duration == GameUtilities.DurationTimeframes.NONE ? "" :
                    " × " + effect.CurrentDurationTime.ToString("0.##",CultureInfo.InvariantCulture))
                + " · " + T("stack") + " " + T(effect.Stacking ? "enabled":"disabled");
            if (effect.AddedByGameRules()) detail += " · " + T("readOnly");
            detail+=effect.HasExpired_Duration()?" · expired":" · active";
            if(!ShortBuff(pc,effect) || ReferenceEquals(effect,storyCopy)) detail+=" · protected duration";
            See(title,detail,id);
            if (!writable || !Eligible(pc)) return;
            int slot = favorite == 0 ? open : favorite;
            if (slot != 0 && id != null)
            {
                string key = "story.fav." + N(slot);
                string expected = favorite == 0 ? "*" : id;
                Edit(title + " · ★",T("nFavorites"),favorite > 0 ? 1 : 0,0,1,favorite > 0 ? 0 : 1,"nView",
                    delegate { return storySettings != null && HasEffect(pc,effect) && template == effect.Template &&
                        id == FavoriteId(template) && storySettings.Read(key,"*") == expected; },
                    delegate(int value) {
                        string saved = value == 0 ? "*" : id;
                        storySettings.Save(new Dictionary<string,string> { {key,saved} });
                        return storySettings.Read(key,null) == saved ? N(value) : null;
                    });
            }
            if (!ShortBuff(pc,effect) || ReferenceEquals(effect,storyCopy)) return;
            int remaining = (int)effect.CurrentDurationTime;
            int upper = Math.Min(20,remaining+1), lower = Math.Max(1,remaining-1);
            Edit(title + " · " + T("nDuration"),detail,remaining,lower,upper,
                remaining < upper ? upper : lower,"nDurationHint",
                delegate { return Eligible(pc) && HasEffect(pc,effect) && ShortBuff(pc,effect)
                    && template == effect.Template && effect.CurrentDurationTime == remaining; },
                delegate(int value) {
                    effect.SetDuration(value);
                    return HasEffect(pc,effect) && effect.CurrentDurationTime == value ? N(value) : null;
                });
            if (storyCopy != null) return;
            foreach (PC recipient in Characters())
            {
                if (recipient == pc || !Eligible(recipient) || recipient.HasFettleOfTemplate(template)) continue;
                Edit(title + " → " + Clean(recipient.Name()),detail,0,1,1,1,"nCopyHint",
                    delegate {
                        return storyCopy == null && template != null && template == effect.Template && HasEffect(pc,effect)
                            && NarrativePolicy.CanCopy(ShortBuff(pc,effect),Eligible(pc) && Eligible(recipient),
                                effect.CurrentDurationTime == remaining,effect.Stacking,
                                recipient.HasFettleOfTemplate(template),template.CanApply(recipient));
                    }, delegate(int ignored) {
                        var timing = effect.duration == GameUtilities.DurationTimeframes.SLEEP
                            ? GameUtilities.DurationTimeframesOverride.SLEEP : GameUtilities.DurationTimeframesOverride.CRISIS;
                        Fettle copy = recipient.AddFettle(template,pc,timing,remaining);
                        if (copy == null) return T("noChange");
                        if (!HasEffect(recipient,copy) || copy.Template != template) return null;
                        storyOwner = recipient;
                        original17=title;
                        storyCopy = copy;
                        return HasEffect(pc,effect) && copy.CurrentDurationTime == remaining ? Clean(copy.DisplayName) : null;
                    });
            }
        }
    }
}
