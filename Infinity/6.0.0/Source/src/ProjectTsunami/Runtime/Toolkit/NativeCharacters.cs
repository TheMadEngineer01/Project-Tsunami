// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-005, TSU-006.01..04, TSU-007.01..02
using System;
using System.Collections.Generic;
using Game.Character;
using Game.Character.Advancement;
using InXile;
using InXile.Inventory;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly Stat[] Pools = { Stat.Might, Stat.Speed, Stat.Intellect };

        private string PoolName(Stat stat)
        {
            return T(stat == Stat.Might ? "might" : stat == Stat.Speed ? "speed" : "intellect");
        }

        private string ActorTag(PC pc)
        {
            if(pc==hero)return " · PC";
            var id=pc.GetComponent<CompanionInstanceID>();
            return id==null || id.Guid==Guid.Empty?"":" · "+id.Companion+" #"+id.Guid.ToString("N").Substring(0,8);
        }
        private string Stats(PC pc)
        {
            return T("tier") + " " + N(pc.Tier) + " · " + T("step") + " " + N(pc.MidTier)
                + " · " + T("xp") + " " + N(pc.UnspentXP) + ActorTag(pc);
        }

        internal static bool DirectWalletChange;
        private void Character()
        {
            PartyInventory shared = PartyInventory.GetInstance();
            if (shared != null && shared.Money != null)
            {
                CurrencyOwner money = shared.Money;
                int old = money.Amount;
                // Bound each change separately from the native non-negative Int32 balance.
                int upper = (int)Math.Min(int.MaxValue, (long)old + 100000);
                int lower = Math.Max(old - 100000, 0);
                if (old >= 0 && old == player.shins)
                    Edit("Party wallet · "+T("shins"), "Shared by all party members", old, lower, upper, old == upper ? old - 1 : old + 1,
                        "moneyEffect", delegate {
                            return shared == PartyInventory.GetInstance() && ReferenceEquals(shared.Money, money)
                                && money.Amount == old && player.shins == old;
                        }, delegate(int requested) {
                            if(DirectWalletChange)return null;
                            DirectWalletChange=true;
                            try
                            {
                                if (requested > old) Scripts.GivePlayerMoney(requested - old);
                                else Scripts.RemovePlayerMoney(old - requested);
                            }
                            finally { DirectWalletChange=false; }
                            return shared == PartyInventory.GetInstance() && ReferenceEquals(shared.Money, money)
                                && money.Amount == requested ? Readback(player.shins, requested) : null;
                        });
            }
            foreach (PC pc in Recipients17())
            {
                DescribeActor(pc);
                try { CharacterRows(pc); }
                catch (Exception) { incomplete = true; }
            }
        }

        private void CharacterRows(PC pc)
        {
            string who = Clean(pc.Name()) + " · ";
            int xp = pc.UnspentXP, tier = pc.Tier, step = pc.MidTier, cost = pc.GetCostToAdvance();
            See(who+"Spendable points",Stats(pc));
            string advancement = T("tier") + " " + N(tier) + " · " + T("step") + " " + N(step)
                + " · " + T("cost") + " " + N(cost) + ActorTag(pc);
            if (Eligible(pc) && xp >= 0 && xp < cost && cost == CharacterExperience.XpPerAdvance
                && tier > 0 && tier <= CharacterExperience.MaxTier && step >= 0 && step < CharacterExperience.StepsPerTier
                && pc.AvailableFreeAdvancements().Count == 0 && !pc.CanAdvance())
                Edit(who + T("xp"), advancement, xp, xp + 1, cost, cost, "xpEffect", delegate {
                    return Eligible(pc) && pc.Tier == tier && pc.MidTier == step && pc.UnspentXP == xp
                        && pc.GetCostToAdvance() == cost && pc.AvailableFreeAdvancements().Count == 0 && !pc.CanAdvance();
                }, delegate(int target) {
                    pc.AddXP(target - xp);
                    return pc.Tier == tier && pc.MidTier == step ? Readback(pc.UnspentXP, target) : null;
                });
            else See(who + T("xp"), N(xp) + "  " + advancement);

            foreach (Stat stat in Pools)
            {
                StatPool pool = pc.GetStat(stat);
                if (pool == null) continue;
                int current = pool.Current, max = pool.Maximum, edge = pc.CalculateEdge(stat);
                int effort = pc.GetMaximumEffortLevel(stat), allowed = pc.GetAllowableEffortLevel(stat);
                string label = who + PoolName(stat) + " · " + T("pool");
                string info = "/ " + N(max) + " · " + T("edge") + " " + N(edge)
                    + " · " + T("effort") + " " + N(allowed) + "/" + N(effort) + " · Raw → effective Edge "+N(pc.GetRawEdge(stat))+" → "+N(edge)+ActorTag(pc);
                int first=effort>0 ? pc.CalculateEffortCostByLevel(stat,1) : -1;
                if (first>=0) info += " · " + T("effortCost") + " " + N(first);
                if (!IsDirectory) effort17[rowOwner+"|"+label]=first;
                // Do not spend a pool's final point, force injury states or resurrect.
                if (Eligible(pc) && current >= 0 && current <= max && max > 0)
                    Edit(label, info, current, 1, max, current == max ? current - 1 : max,
                        "poolEffect", delegate {
                            return Eligible(pc) && ReferenceEquals(pc.GetStat(stat), pool)
                                && pool.Current == current && pool.Maximum == max
                                && pc.CalculateEdge(stat) == edge && pc.GetMaximumEffortLevel(stat) == effort
                                && pc.GetAllowableEffortLevel(stat) == allowed && (effort<=0 || first==pc.CalculateEffortCostByLevel(stat,1));
                        }, delegate(int target) {
                            if (target > current) pc.HealStat(stat, target - current, pc, false, false);
                            else pc.SpendStat(stat, current - target);
                            return pc.IsDead() || pc.GetStat(stat).Maximum != max ? null : Readback(pc.GetStat(stat).Current, target);
                        });
                else See(label, N(current) + " " + info);
            }
        }

        private static bool CanTrain(PC pc)
        {
            // The native tier-up window has its own multi-step choice and free
            // advancement sequence. Never enter that sequence from a shortcut.
            return pc.CanAdvance() && pc.GetCostToAdvance() == CharacterExperience.XpPerAdvance
                && pc.UnspentXP >= pc.GetCostToAdvance() && pc.AvailableFreeAdvancements().Count == 0
                && pc.Tier > 0 && pc.Tier <= CharacterExperience.MaxTier && pc.MidTier >= 0
                && pc.MidTier + 1 < CharacterExperience.StepsPerTier;
        }

        private bool Train(PC pc, BaseAdvancement option, string label, string description,
            Func<int> read, int gain, Func<bool> eligible, Action select, string id = null)
        {
            int cost = pc.GetCostToAdvance(), tier = pc.Tier, step = pc.MidTier, xp = pc.UnspentXP;
            int before = read();
            if (gain <= 0 || before < 0 || before > int.MaxValue - gain || !eligible()) return false;
            string detail = description + " · " + T("cost") + " " + N(cost) + " · " + T("xp") + " "
                + N(xp) + " → " + N(xp - cost);
            Edit(label, detail, before, before + gain, before + gain, before + gain, "trainEffect",
                delegate {
                    return Eligible(pc) && pc.UnspentXP == xp && pc.Tier == tier && pc.MidTier == step
                        && pc.GetCostToAdvance() == cost && CanTrain(pc)
                        && pc.AvailableAdvancementOptions().Contains(option) && eligible() && read() == before;
                }, delegate(int requested) {
                    select();
                    pc.ApplyAdvancementOption(option);
                    int after = read();
                    return pc.UnspentXP == xp - cost && pc.Tier == tier && pc.MidTier == step + 1
                        && after == requested ? N(after) + " · " + Stats(pc) : null;
                },id);
            return true;
        }

        private void Training()
        {
            foreach (PC pc in Recipients17())
            {
                DescribeActor(pc);
                try
                {
                    string who = Clean(pc.Name()) + " · ";
                    List<BaseAdvancement> options = writable && Eligible(pc) && CanTrain(pc)
                        ? pc.AvailableAdvancementOptions() : null;
                    if (options == null) { See(who + Stats(pc), Reason17(pc)); OfferAdvancement(pc); }
                    else
                    {
                        EdgeAdvancement edge = pc.GetAdvancement<EdgeAdvancement>();
                        if (edge != null && options.Contains(edge))
                        {
                            foreach (Stat stat in Pools)
                                Train(pc, edge, who + PoolName(stat) + " · " + T("edge"), Stats(pc),
                                    delegate { return pc.GetRawEdge(stat); }, 1,
                                    delegate {
                                        return ReferenceEquals(edge, pc.GetAdvancement<EdgeAdvancement>())
                                            && (stat == Stat.Might ? edge.MightEnabled
                                                : stat == Stat.Speed ? edge.SpeedEnabled : edge.IntellectEnabled);
                                    }, delegate { edge.ChosenStat = stat; });
                        }
                        EffortAdvancement effort = pc.GetAdvancement<EffortAdvancement>();
                        if (effort != null && options.Contains(effort))
                            Train(pc, effort, who + T("effort"), Stats(pc),
                                delegate { return pc.pcStats.maxEffort.Base; }, 1,
                                delegate { return ReferenceEquals(effort, pc.GetAdvancement<EffortAdvancement>()); },
                                delegate { });
                        StatPoolAdvancement growth = pc.GetAdvancement<StatPoolAdvancement>();
                        if (growth != null && options.Contains(growth)) PoolTraining(pc, who, growth);
                    }
                    SkillTrainingAdvancement skills = options == null ? null : pc.GetAdvancement<SkillTrainingAdvancement>();
                    foreach (SkillEntry entry in pc.pcStats.skills.GetCopyAsSkillEntryList())
                    {
                        CharacterStats.SkillType type = entry.Type;
                        if (!Skill.IsSkillTypeValid(type)) continue;
                        string label = who + T("skill") + " · " + Clean(GUIUtils.GetSkillTypeString(type));
                        string detail = Clean(GUIUtils.GetSkillValueString(entry.Value)) + " · " + type + ActorTag(pc);
                        if (skills != null && options.Contains(skills) && skills.AvailableSkills.Contains(type)
                            && entry.Value < CharacterStats.SkillValue.Specialized)
                            Train(pc, skills, label, detail, delegate { return (int)pc.GetSkillValue(type); }, 1,
                                delegate { return ReferenceEquals(skills, pc.GetAdvancement<SkillTrainingAdvancement>())
                                    && skills.AvailableSkills.Contains(type); }, delegate { skills.ChosenSkill = type; },type.ToString());
                        else See(label, detail, type.ToString());
                    }
                }
                catch (Exception) { incomplete = true; }
            }
        }

        private void PoolTraining(PC pc, string who, StatPoolAdvancement growth)
        {
            int count = growth.NumPointsToIncrease;
            if (count < 1 || count > 8) return;
            // Pick one complete legal allocation, never spend XP on a partial split.
            for (int m = 0; m <= Math.Min(count, growth.MaxMightIncrease); m++)
            for (int s = 0; s <= Math.Min(count - m, growth.MaxSpeedIncrease); s++)
            {
                int might = m, speed = s, intellect = count - m - s;
                if (intellect > growth.MaxIntellectIncrease) continue;
                int m0 = pc.MightStatPool.Maximum, s0 = pc.SpeedStatPool.Maximum, i0 = pc.IntellectStatPool.Maximum;
                string split = T("might") + " +" + N(might) + " · " + T("speed") + " +" + N(speed)
                    + " · " + T("intellect") + " +" + N(intellect);
                Train(pc, growth, who + T("pool") + " · " + split, Stats(pc)+" · "+PartyPolicy17.Growth(m0,s0,i0,might,speed,intellect), delegate {
                        return checked(pc.MightStatPool.Maximum + pc.SpeedStatPool.Maximum + pc.IntellectStatPool.Maximum);
                    }, count, delegate {
                        return ReferenceEquals(growth, pc.GetAdvancement<StatPoolAdvancement>())
                            && growth.NumPointsToIncrease == count && growth.MaxMightIncrease >= might
                            && growth.MaxSpeedIncrease >= speed && growth.MaxIntellectIncrease >= intellect
                            && m0 == pc.MightStatPool.Maximum && s0 == pc.SpeedStatPool.Maximum && i0 == pc.IntellectStatPool.Maximum;
                    }, delegate { growth.SelectIncreases(might, speed, intellect); });
            }
        }

        private void Abilities()
        {
            foreach (PC pc in Recipients17())
            {
                DescribeActor(pc);
                AbilityTrainingAdvancement training = writable && Eligible(pc) && CanTrain(pc)
                    ? pc.GetAdvancement<AbilityTrainingAdvancement>() : null;
                foreach (Ability ability in pc.CharacterAbilities)
                {
                    try
                    {
                        if (!PlayerAbility(ability)) continue;
                        string id = ability.Template.name, label = Clean(pc.Name()) + " · " + Clean(ability.DisplayName);
                        IVsDefenseTrainable skill = ability as IVsDefenseTrainable;
                        string detail = id + ActorTag(pc) + (skill == null ? "" : " · " + Clean(GUIUtils.GetSkillValueString(skill.TrainingLevel)));
                        if (training != null && skill != null && LearnedInstance(pc,ability) && training.AvailableAbilities.Contains(skill)
                            && pc.IsAbilityKnownAndTrainable(ability.Template) && !skill.IsAtMaxTrainingLevel())
                            Train(pc, training, label, detail+" · Learned · trainable → "+Clean(GUIUtils.GetSkillValueString(
                                (CharacterStats.SkillValue)((int)skill.TrainingLevel+1))), delegate { return (int)skill.TrainingLevel; }, 1, delegate {
                                return ReferenceEquals(training, pc.GetAdvancement<AbilityTrainingAdvancement>())
                                    && LearnedInstance(pc,ability) && ability.Template.name == id && !skill.IsAtMaxTrainingLevel()
                                    && pc.IsAbilityKnownAndTrainable(ability.Template) && training.AvailableAbilities.Contains(skill);
                            }, delegate { training.ChosenAbility = skill; },id);
                        else See(label, detail+" · "+(!LearnedInstance(pc,ability) ? "Inspection only" :
                            skill!=null && skill.IsAtMaxTrainingLevel() ? "Learned · maximum training" : "Learned · inspection only"), id);
                    }
                    catch (Exception) { incomplete = true; }
                }
            }
        }

        private static bool PlayerAbility(Ability ability)
        {
            return ability != null && !ability.HideFromPlayer && ability.Template != null
                && ability.Template.displayName != null && ability.HasValidDisplayName();
        }

        private void Tides()
        {
            TidalStats tides = player.GetComponent<TidalStats>();
            if (tides == null) { incomplete = true; return; }
            var before = new Dictionary<TidalStats.TideType,int>(tides.CurrentTideValues);
            string witness17 = TideReceipt17(tides);
            if(witness17==null) { incomplete=true; return; }
            foreach (TidalStats.TideType tide in Enum.GetValues(typeof(TidalStats.TideType)))
            {
                int old;
                if ((int)tide>=5 || !before.TryGetValue(tide, out old) || old < 0) continue;
                string label = T(tide.ToString().ToLowerInvariant());
                bool dominant = tides.IsDominantTide(tide);
                int lower = Math.Max(0, old - 3), upper = (int)Math.Min(int.MaxValue,(long)old + 3);
                Edit(label, dominant ? T("dominant") : string.Empty, old, lower, upper, old == int.MaxValue ? old-1 : old+1,
                    "tideEffect", delegate {
                        return tides != null && player.GetComponent<TidalStats>() == tides
                            && TideReceipt17(tides)==witness17 && SameTides(before, tides.CurrentTideValues, tide, old);
                    }, delegate(int target) {
                        int distance = Math.Abs(target-old);
                        if(distance<1||distance>3)return null;
                        var amount=distance==3?TidalStats.ChangeValue.Huge:distance==2?TidalStats.ChangeValue.Moderate:TidalStats.ChangeValue.Tiny;
                        if(target>old) Scripts.RaisePlayerTide(tide,amount);
                        else Scripts.LowerPlayerTide(tide,amount);
                        return SameTides(before, tides.CurrentTideValues, tide, target)
                            ? TideReceipt17(tides) : null;
                    }, tide.ToString());
            }
        }

        private static bool SameTides(Dictionary<TidalStats.TideType, int> before,
            Dictionary<TidalStats.TideType, int> after, TidalStats.TideType edited, int target)
        {
            if (after.Count != before.Count) return false;
            foreach (KeyValuePair<TidalStats.TideType, int> pair in before)
            {
                int value;
                if (!after.TryGetValue(pair.Key, out value) || value != (pair.Key == edited ? target : pair.Value)) return false;
            }
            return true;
        }
    }
}
