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
using inXile.UI.TTON;
using Role = CompanionNames.Companions;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // No serialized game object, companion GUID, dialogue key, flag, currency or equipment in a build.
        // Exact local role and progression identity are required even when two names are identical.
        private static UnifiedPreferences storySettings;
        private static readonly FieldInfo storyAdvancement = typeof(PC).GetField("characterAdvancement", BindingFlags.Instance | BindingFlags.NonPublic);
        private const int DraftSlots = 8;

        internal static void NarrativeConfigure(UnifiedPreferences preferences, bool canSave)
        {
            storySettings = preferences;
            waywardWritable = canSave;
        }

        // A Toolkit preference shared across saves. The campaign owns all quest progress.
        private const string WaywardKey = "story.wayward";
        private static bool waywardWritable;
        internal static bool AllowBothWayward
        {
            get { return storySettings != null && storySettings.Read(WaywardKey, "false") == "true"; }
        }

        internal static bool SetAllowBothWayward(bool enabled)
        {
            if (!waywardWritable || storySettings == null || GameState.ApplicationQuitting || GameState.IsLoading
                || GameState.s_playerCharacter == null || Cutscene.CutsceneActive || Conditionals.IsInConversation()
                || CombatState.IsInCombatIncludingStartupAndShutdown() || Windows.IsAnyWindowOpen()
                || !InXile.SaveLoad.SaveLoadManager.CanSave()) return false;
            try
            {
                storySettings.Save(new Dictionary<string,string> { { WaywardKey, enabled ? "true" : "false" } });
                return AllowBothWayward == enabled;
            }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void WaywardOption()
        {
            if (!waywardWritable || storySettings == null)
            {
                See(T("nWayward"), translate("panel.preferences-error"), WaywardKey);
                return;
            }
            bool before = AllowBothWayward;
            Edit(T("nWayward"), T(before ? "enabled" : "disabled") + " · " + T("nWaywardHint"),
                before ? 1 : 0, 0, 1, before ? 0 : 1, "nWaywardEffect",
                delegate { return waywardWritable && storySettings != null && AllowBothWayward == before; },
                delegate(int value) { return SetAllowBothWayward(value == 1) ? N(value) : null; }, WaywardKey);
        }

        private void NarrativeDesk(int page)
        {
            if (page == 3) { DialogueInspector(); WaywardOption(); return; }
            if (page == 4) { StoryDiagnostics(); return; }
            if (page == 0) EffectOptions();
            if (page == 1) See(T("nBuild"), T("nDraftHelp"));
            if (page == 2)
            {
                See(T("nLearn"), T("nLearnHelp"));
                // Keep every actor's native entry ahead of the potentially long ability lists.
                foreach (PC pc in Recipients17())
                {
                    try { OfferAdvancement(pc); }
                    catch (Exception) { incomplete = true; }
                }
            }
            Dictionary<int,string> files = page == 1 ? ReadDrafts() : null;
            if(page==1) Slots17(files);
            foreach (PC pc in Recipients17())
            {
                DescribeActor(pc);
                try
                {
                    if (pc == null || pc.IsReflection) continue;
                    if (page == 0) StatReport(pc);
                    else if (page == 1) TrainingDrafts(pc, files);
                    else if (page == 2) TrainingDesk(pc);
                }
                catch (Exception) { incomplete = true; }
            }
        }

        private string ActorRole(PC pc)
        {
            if (pc == hero && player != null && player.PC == pc) return "Hero";
            CompanionInstanceID id = pc.GetComponent<CompanionInstanceID>();
            if (id == null || id.Companion == Role.Invalid || id.Guid == Guid.Empty || pc.IsReflection) return null;
            int count = 0;
            foreach (PC candidate in Characters())
            {
                if (candidate == null) continue;
                CompanionInstanceID other = candidate.GetComponent<CompanionInstanceID>();
                if (other != null && (other.Companion == id.Companion || other.Guid == id.Guid)) count++;
            }
            return count == 1 ? id.Companion.ToString() : null;
        }

        private string Identity(PC pc)
        {
            string kind = ActorRole(pc);
            return kind == null ? null : kind + ":" + pc.pcClass + ":" + pc.pcDescriptor + ":" + pc.pcFocus;
        }

        private static string TrainingToken(BaseAdvancement step)
        {
            string category = step.SourceProgressionType + ":";
            if (step is EffortAdvancement) return category + "effort";
            if (step is ArmorCostReductionAdvancement) return category + "armor";
            var edge = step as EdgeAdvancement;
            if (edge != null) return category + "edge:" + edge.ChosenStat;
            var skill = step as SkillTrainingAdvancement;
            if (skill != null) return category + "skill:" + skill.ChosenSkill;
            var growth = step as StatPoolAdvancement;
            if (growth != null) return category + "pool:" + N(growth.ChosenMightIncrease) + ":" +
                N(growth.ChosenSpeedIncrease) + ":" + N(growth.ChosenIntellectIncrease);
            var learned = step as NewAbilityAdvancement;
            if (learned != null && learned.ChosenAbility != null) return category + "learn:" + learned.ChosenAbility.name;
            var training = step as AbilityTrainingAdvancement;
            var ability = training == null ? null : training.ChosenAbility as Ability;
            if (ability != null && ability.Template != null) return category + "train:" + ability.Template.name;
            return null;
        }

        private static List<string> Purchased(PC pc)
        {
            var advancement = storyAdvancement == null ? null : storyAdvancement.GetValue(pc) as CharacterAdvancement;
            if (advancement == null) return null;
            var steps = new List<string>();
            foreach (Progression track in advancement.GetAllProgressions())
            {
                if (track == null || !ReferenceEquals(track.Owner, pc)) return null;
                foreach (BaseAdvancement item in track.AppliedAdvancements)
                {
                    if (item == null) return null;
                    if (item.advancementCategory == AdvancementCategory.Free) continue;
                    string token = TrainingToken(item);
                    if (token == null) continue; // Exclude automatic grants, free choices and story rewards.
                    if (!NarrativePolicy.ValidStep(token)) return null;
                    steps.Add(token);
                }
            }
            return steps;
        }

        private static bool KnownStep(PC pc, string token)
        {
            string[] parts = token.Split(':');
            if (parts[1] == "skill")
            {
                CharacterStats.SkillType skill;
                return StoryEnum(parts[2], out skill) && Skill.IsSkillTypeValid(skill);
            }
            if (parts[1] != "learn" && parts[1] != "train") return true;
            Ability_Template exact = null;
            foreach (AbilityAdvancementInfo choice in pc.GetAbilityAdvancementInfo())
            {
                if (choice.ability == null || choice.ability.name != parts[2]) continue;
                if (choice.ability.hideFromPlayer || (exact != null && exact != choice.ability)) return false;
                if (parts[1] == "learn" && (choice.sourceProgressionType.ToString() != parts[0] ||
                    choice.attainmentType != AbilityAdvancementInfo.AttainmentType.Choosable)) return false;
                exact = choice.ability;
            }
            return exact != null;
        }

        private static string DraftPath(int slot)
        {
            if (slot < 1 || slot > DraftSlots || storySettings == null) throw new InvalidDataException();
            return ModuleConfiguration.OrdinaryPath(Path.Combine(Path.Combine(storySettings.RootDirectory,
                "Training"), "Plan-" + N(slot) + ".training"));
        }

        private static string ReadDraft(int slot)
        {
            using (FileStream file = UnifiedPreferences.OpenOrdinary(DraftPath(slot)))
                return file == null ? null : UnifiedPreferences.ReadUtf8(file, 8192);
        }

        private Dictionary<int,string> ReadDrafts()
        {
            var drafts = new Dictionary<int,string>();
            if (storySettings == null) return drafts;
            for (int i = 1; i <= DraftSlots; i++)
            {
                string text;
                try { text = ReadDraft(i); }
                catch (Exception) { incomplete = true; text = string.Empty; }
                if (text != null) drafts.Add(i, text);
            }
            return drafts;
        }

        private static bool WriteDraft(int slot, string text)
        {
            string path = DraftPath(slot);
            Directory.CreateDirectory(ModuleConfiguration.OrdinaryPath(Path.GetDirectoryName(path)));
            string temp = ModuleConfiguration.OrdinaryPath(path + "." + Guid.NewGuid().ToString("N") + ".tmp");
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    byte[] data = new System.Text.UTF8Encoding(false,true).GetBytes(text);
                    if (data.Length > 8192) throw new InvalidDataException();
                    stream.Write(data,0,data.Length);
                }
                File.Move(temp,DraftPath(slot));
                created = false;
                return ReadDraft(slot) == text;
            }
            finally { if (created && File.Exists(temp)) File.Delete(temp); }
        }

        private void TrainingDrafts(PC pc, Dictionary<int,string> files)
        {
            string who = Clean(pc.Name()) + " · ";
            string identity = Identity(pc);
            See(who + T("nIdentity"), (identity ?? T("unknown")) + " · " + pc.Gender + " · " + Stats(pc));
            if (identity == null || storySettings == null) return;
            CompanionPortraits portraits = CompanionPortraits.Instance;
            if (portraits != null)
            {
                Sprite portrait = pc == hero ? portraits.GetPlayerLargePortrait(pc.Gender)
                    : portraits.GetCompanionLargePortrait(pc.GetComponent<CompanionInstanceID>().Companion);
                if (portrait != null) See(who + T("nPortrait"), Clean(portrait.name) + " · " + T("readOnly"));
            }
            List<string> prior = Purchased(pc);
            if (prior == null) { See(who + T("nBuild"), T("nReject")); return; }
            int capacity = CharacterExperience.MaxTier * CharacterExperience.StepsPerTier;
            string current = NarrativePolicy.Header + "\n" + identity + "\n" + string.Join("\n",prior.ToArray()) + "\n";
            int first = 1;
            while (files.ContainsKey(first)) first++;
            if (prior.Count > 0 && first <= DraftSlots && NarrativePolicy.Remaining(current, identity, prior, capacity,
                delegate(string token) { return KnownStep(pc,token); }) != null)
            {
                Edit(who + T("nExport"), N(prior.Count) + " · Training/Plan-#.training", 0, 1, DraftSlots, first,
                    "nSavePlan", delegate {
                        var refreshed = Purchased(pc);
                        return Eligible(pc) && identity == Identity(pc) && refreshed != null &&
                            string.Join("\n",refreshed.ToArray()) == string.Join("\n",prior.ToArray());
                    }, delegate(int slot) {
                        if (File.Exists(DraftPath(slot))) return T("noChange");
                        return WriteDraft(slot,current) ? "Plan-" + N(slot) + ".training" : null;
                    });
            }
            foreach (KeyValuePair<int,string> item in files)
            {
                int slot = item.Key;
                string snapshot = item.Value;
                string plan = who + T("nBuild") + " " + N(slot);
                var pendingSteps = NarrativePolicy.Remaining(snapshot, identity, prior, capacity,
                    delegate(string line) { return KnownStep(pc,line); });
                if (pendingSteps == null) { See(plan,Clean(PartyPolicy17.PlanMismatch(snapshot,identity))); continue; }
                See(plan+" · completed "+prior.Count+"/"+(prior.Count+pendingSteps.Count),Clean(identity+" · "+string.Join(" · ",prior.ToArray())));
                if (pendingSteps.Count == 0) { See(plan,T("nMatched")); continue; }
                int cost17=pc.GetCostToAdvance();
                int known17=Math.Min(pendingSteps.Count,Math.Max(0,CharacterExperience.StepsPerTier-1-pc.MidTier));
                See(plan+" · remaining "+pendingSteps.Count, Clean(string.Join(" · ",pendingSteps.ToArray()))+
                    (known17>0 && cost17==CharacterExperience.XpPerAdvance ? " · "+cost17+" XP each · "+(known17*cost17)+" XP for "+known17+" possible paid steps before tier choice" : " · Native choice or variable cost"));
                if (!writable || !Eligible(pc) || !CanTrain(pc)) { See(plan,Reason17(pc)); continue; }
                var unique = new HashSet<string>(StringComparer.Ordinal);
                bool next=true;
                foreach (string step in pendingSteps)
                {
                    if(!unique.Add(step))continue;
                    var local = step;
                    Func<bool> sourceCurrent = delegate {
                        if (identity != Identity(pc) || ReadDraft(slot) != snapshot) return false;
                        var applied = Purchased(pc);
                        if (applied == null) return false;
                        var outstanding = NarrativePolicy.Remaining(snapshot, identity, applied, capacity,
                            delegate(string line) { return KnownStep(pc,line); });
                        return outstanding != null && outstanding.Contains(local);
                    };
                    if (OfferPaidStep(pc,local,plan + (next?" · Next compatible · ":" · "),sourceCurrent)) next=false;
                    else See(plan + " · " + local,"Unavailable for this progression, tier or rank.");
                }
            }
        }

        // Resolve live ownership on each event, including the first use after a grant or load.
        private static bool LearnedInstance(PC actor, Ability ability)
        {
            if (actor == null || !PlayerAbility(ability) || !ReferenceEquals(ability.Owner,actor)
                || ability.IsGrantedByItem || !actor.HasAbility(ability)) return false;
            foreach (Ability current in actor.CharacterAbilities)
                if (ReferenceEquals(current,ability)) return true;
            return false;
        }

        private static bool LiveTimerAbility(PC actor, ActiveAbility ability)
        {
            if (!ExMember(actor) || !LearnedInstance(actor,ability) || ability.AtMaxUsage()) return false;
            GameUtilities.DurationTimeframes period = ability.CooldownLength;
            return period == GameUtilities.DurationTimeframes.ROUND || period == GameUtilities.DurationTimeframes.CRISIS;
        }

        private string TimerLabel(PC actor, Ability_Template template)
        {
            foreach (Ability ability in actor.CharacterAbilities)
            {
                var active = ability as ActiveAbility;
                if (active != null && active.Template == template && LiveTimerAbility(actor,active))
                    return " · " + T("exTimers") + " · " + T(ex.Timers == 1 ? "enabled" : "disabled");
            }
            return string.Empty;
        }

        // A one-shot invitation to the stock sheet, never an instruction to spend or grant.
        // Tier changes, automatic grants and dependent picks belong to the native window.
        private PC advancementActor;
        private Func<bool> advancementCurrent;
        internal bool AdvancementRequested { get { return advancementCurrent != null; } }
        private void CancelAdvancement()
        {
            advancementActor = null;
            advancementCurrent = null;
        }

        private static int AdvancementRoute(PC actor)
        {
            if (actor == null || actor.IsDead() || actor.IsReflection || actor.Tier < 1 ||
                actor.Tier > CharacterExperience.MaxTier || actor.MidTier < 0 ||
                actor.MidTier >= CharacterExperience.StepsPerTier || !actor.CanAdvance()) return 0;
            // Stock 4/4 legacy upgrades can request a manual tier increase. Those remain in the game.
            List<BaseAdvancement> pendingFree = actor.AvailableFreeAdvancements();
            if (pendingFree == null) return 0;
            if (pendingFree.Count > 0)
            {
                // The game can auto-accept tiers with no player choices. Open only for an actual choice.
                foreach (var item in pendingFree)
                {
                    var grant = item as NewFreeAbilityAdvancement;
                    if (grant == null || grant.SourceProgression == null || !ReferenceEquals(grant.SourceProgression.Owner,actor)
                        || grant.advancementCategory != AdvancementCategory.Free || grant.AvailableAbilities() == null) continue;
                    foreach (var option in grant.AvailableAbilities())
                        if (option != null && !option.hideFromPlayer && option.HasValidDisplayName() &&
                            !actor.HasLearnedAbility(option)) return 2;
                }
                return 0;
            }
            if (actor.GetCostToAdvance() != CharacterExperience.XpPerAdvance || actor.UnspentXP < actor.GetCostToAdvance())
                return 0;
            return actor.AvailableAdvancementOptions().Count == 0 ? 0 : 1;
        }

        private void OfferAdvancement(PC actor)
        {
            if (!writable || inBattle || !Eligible(actor)) return;
            int route = AdvancementRoute(actor);
            string identity = Identity(actor);
            if (route == 0 || identity == null) return;
            int tier = actor.Tier, step = actor.MidTier, xp = actor.UnspentXP;
            var original = GameState.s_playerCharacter;
            Guid originalSession = original.SessionID;
            var originalParty = Party.GetInstance();
            var member = actor.GetComponent<PartyMemberAI>();
            var actorId = member == null ? Guid.Empty : MemberId(member);
            if (member == null || !ReferenceEquals(member.Mob,actor)) return;
            Func<bool> current = delegate {
                return ReferenceEquals(original,GameState.s_playerCharacter) && original != null &&
                    originalSession == original.SessionID && ReferenceEquals(originalParty,Party.GetInstance()) &&
                    originalParty != null && actor != null && originalParty.IsInParty(actor) &&
                    member != null && ReferenceEquals(member.Mob,actor) && actorId == MemberId(member) &&
                    actor.Tier == tier && actor.MidTier == step && actor.UnspentXP == xp &&
                    AdvancementRoute(actor) == route;
            };
            Edit(Clean(actor.Name()) + " · " + T("nAdvance"), Stats(actor) + " · " + T(route == 2 ? "nFree" : "nPaid")+
                (route==2?" · 0 XP":" · "+N(actor.GetCostToAdvance())+" XP")+
                " · Toolkit closes for the game’s choices. Reopen after selecting or cancelling to refresh this actor.",
                0,1,1,1,"nAdvanceHelp", delegate {
                    return !AdvancementRequested && Eligible(actor) && Identity(actor) == identity && current();
                }, delegate(int requested) {
                    if (requested != 1 || AdvancementRequested || !current()) return null;
                    DescribeActor(actor); chosen17=rowOwner;
                    advancementActor = actor;
                    advancementCurrent = current;
                    return T("nAdvance");
                });
        }

        internal bool OpenAdvancement(Action release)
        {
            PC actor = advancementActor;
            Func<bool> current = advancementCurrent;
            CancelAdvancement();
            if (release == null || current == null || inBattle || !MayEdit() || !Eligible(actor) || !current()) return false;
            // Closing the Toolkit clears its own roster snapshot. Never consult that snapshot afterwards.
            release();
            if (!Ready() || !current() || GameState.Mode == null || GameState.Mode.TrialOfIron ||
                GameState.Instance.TrialOfIron || Windows.IsAnyWindowOpen() || CombatState.IsInCombatIncludingStartupAndShutdown()
                || Conditionals.IsInConversation() || Cutscene.CutsceneActive || !actor.gameObject.activeInHierarchy) return false;
            var sheet = Windows.ShowWindow<CharacterInfoWindow>();
            if (sheet == null) return false;
            sheet.Initialize(actor);
            if (!current() || !sheet.IsTopMenu()) return false;
            sheet.OnAdvanceButtonClicked();
            return true;
        }

        private void TrainingDesk(PC pc)
        {
            string who = Clean(pc.Name()) + " · ";
            string identity = Identity(pc);
            bool can = identity != null && writable && Eligible(pc) && CanTrain(pc);
            Func<bool> unchanged = delegate { return identity == Identity(pc); };
            See(who + Stats(pc), can ? T("nLearn")+" · "+N(pc.GetCostToAdvance())+" XP" : Reason17(pc));
            if (can)
            {
                foreach (BaseAdvancement step in pc.AvailableAdvancementOptions())
                {
                    if (step == null || step.advancementCategory == AdvancementCategory.Free) continue;
                    string prefix = step.SourceProgressionType + ":";
                    if (step is ArmorCostReductionAdvancement)
                        OfferPaidStep(pc,prefix + "armor",who,unchanged);
                    var buy = step as NewAbilityAdvancement;
                    if (buy == null || buy.AvailableAbilities() == null) continue;
                    foreach (Ability_Template template in buy.AvailableAbilities())
                        if (template != null && !template.hideFromPlayer && !pc.HasLearnedAbility(template))
                            OfferPaidStep(pc,prefix + "learn:" + template.name,who,unchanged);
                }
            }
            foreach (AbilityAdvancementInfo info in pc.GetAbilityAdvancementInfo())
            {
                if (info.ability == null || info.ability.hideFromPlayer || !info.ability.HasValidDisplayName()) continue;
                string detail = info.sourceProgressionType + " · " + T("tier") + " " + N(info.tier) + " · "
                    + info.attainmentType + " · " + (pc.HasLearnedAbility(info.ability)
                        ? T("nLearned") + TimerLabel(pc,info.ability) : T("readOnly"));
                See(who + Clean(info.ability.DisplayName), detail + " · " + Clean(info.ability.name), info.ability.name);
            }
        }

        private bool OfferPaidStep(PC pc, string token, string caption, Func<bool> current)
        {
            if (!NarrativePolicy.ValidStep(token) || !KnownStep(pc,token)) return false;
            string[] parts = token.Split(':');
            BaseAdvancement selected = null;
            foreach (BaseAdvancement choice in pc.AvailableAdvancementOptions())
            {
                if (choice == null || choice.advancementCategory == AdvancementCategory.Free ||
                    choice.SourceProgressionType.ToString() != parts[0]) continue;
                if ((choice is EffortAdvancement && parts[1] == "effort") || (choice is EdgeAdvancement && parts[1] == "edge")
                    || (choice is ArmorCostReductionAdvancement && parts[1] == "armor")
                    || (choice is StatPoolAdvancement && parts[1] == "pool") || (choice is SkillTrainingAdvancement && parts[1] == "skill")
                    || (choice is AbilityTrainingAdvancement && parts[1] == "train") || (choice is NewAbilityAdvancement && parts[1] == "learn"))
                {
                    if (selected != null) return false;
                    selected = choice;
                }
            }
            if (selected == null || selected.SourceProgression == null || !ReferenceEquals(selected.SourceProgression.Owner,pc)) return false;
            int tier = pc.Tier;
            Func<bool> guard = delegate {
                return current() && selected.SourceProgression != null && ReferenceEquals(selected.SourceProgression.Owner,pc)
                    && selected.SourceProgression.Tier == tier && NarrativePolicy.CanBuy(pc.UnspentXP,pc.GetCostToAdvance(),
                    pc.Tier,pc.MidTier,Eligible(pc),pc.AvailableFreeAdvancements().Count != 0,
                    CharacterExperience.MaxTier,CharacterExperience.StepsPerTier);
            };
            if (!guard()) return false;
            if (selected is EffortAdvancement)
                return Train(pc,selected,caption + T("effort"),Stats(pc),delegate { return pc.pcStats.maxEffort.Base; },1,guard,delegate {});
            else if (selected is ArmorCostReductionAdvancement)
            {
                int speed = pc.pcStats.speedArmorCostReduction.Base;
                int might = pc.pcStats.mightArmorCostReduction.Base;
                return Train(pc,selected,caption + T("nArmor"),Stats(pc),delegate {
                    int now = pc.pcStats.mightArmorCostReduction.Base;
                    return now - might == pc.pcStats.speedArmorCostReduction.Base - speed ? now : -1;
                },1,
                    delegate { return guard() && speed == pc.pcStats.speedArmorCostReduction.Base; },delegate {});
            }
            else if (selected is EdgeAdvancement)
            {
                var edge = (EdgeAdvancement)selected;
                Stat stat;
                if (!StoryEnum(parts[2],out stat)) return false;
                return Train(pc,edge,caption + PoolName(stat) + " · " + T("edge"),Stats(pc),delegate { return pc.GetRawEdge(stat); },1,
                    delegate { return guard() && (stat == Stat.Might ? edge.MightEnabled :
                        stat == Stat.Speed ? edge.SpeedEnabled : edge.IntellectEnabled); },delegate { edge.ChosenStat = stat; });
            }
            else if (selected is StatPoolAdvancement)
            {
                int m = parts[2][0]-'0', s = parts[3][0]-'0', i = parts[4][0]-'0';
                int m0 = pc.MightStatPool.Maximum, s0 = pc.SpeedStatPool.Maximum, i0 = pc.IntellectStatPool.Maximum;
                var pool = (StatPoolAdvancement)selected;
                return Train(pc,pool,caption + T("pool") + " · " + token,Stats(pc)+" · "+PartyPolicy17.Growth(m0,s0,i0,m,s,i),delegate {
                    return checked(pc.MightStatPool.Maximum + pc.SpeedStatPool.Maximum + pc.IntellectStatPool.Maximum);
                },m+s+i,delegate {
                    return guard() && m+s+i == pool.NumPointsToIncrease && m <= pool.MaxMightIncrease &&
                        s <= pool.MaxSpeedIncrease && i <= pool.MaxIntellectIncrease && m0 == pc.MightStatPool.Maximum &&
                        s0 == pc.SpeedStatPool.Maximum && i0 == pc.IntellectStatPool.Maximum;
                },delegate { pool.SelectIncreases(m,s,i); });
            }
            else if (selected is SkillTrainingAdvancement)
            {
                var training = (SkillTrainingAdvancement)selected;
                CharacterStats.SkillType type;
                if (!StoryEnum(parts[2],out type) || !Skill.IsSkillTypeValid(type)) return false;
                return Train(pc,training,caption + Clean(GUIUtils.GetSkillTypeString(type)),Stats(pc),delegate { return (int)pc.GetSkillValue(type); },1,
                    delegate { return guard() && training.AvailableSkills.Contains(type) &&
                        pc.GetSkillValue(type) < CharacterStats.SkillValue.Specialized; },delegate { training.ChosenSkill = type; });
            }
            else if (selected is NewAbilityAdvancement)
            {
                var learn = (NewAbilityAdvancement)selected;
                Ability_Template ability = null;
                if (learn.AvailableAbilities() == null) return false;
                foreach (Ability_Template item in learn.AvailableAbilities())
                    if (item != null && item.name == parts[2]) { if (ability != null) return false; ability = item; }
                if (ability == null || ability.hideFromPlayer || !ability.HasValidDisplayName() || pc.HasLearnedAbility(ability)) return false;
                return Train(pc,learn,caption + T("nLearn") + " · " + Clean(ability.DisplayName),Stats(pc),delegate {
                    return pc.HasLearnedAbility(ability) ? 1 : 0;
                },1,delegate {
                    return guard() && ability != null && !ability.hideFromPlayer && !pc.HasLearnedAbility(ability)
                        && ability.name == parts[2] && learn.AvailableAbilities().Contains(ability);
                },delegate { learn.ChosenAbility = ability; },ability.name);
            }
            else if (selected is AbilityTrainingAdvancement)
            {
                var training = (AbilityTrainingAdvancement)selected;
                Ability ability = null;
                foreach (Ability candidate in pc.CharacterAbilities)
                {
                    if (!PlayerAbility(candidate) || candidate.Template.name != parts[2]) continue;
                    if (ability != null) return false;
                    ability = candidate;
                }
                var rank = ability as IVsDefenseTrainable;
                if (rank == null) return false;
                return Train(pc,training,caption + Clean(ability.DisplayName),Stats(pc),delegate { return (int)rank.TrainingLevel; },1,
                    delegate { return guard() && LearnedInstance(pc,ability) && ability.Template.name == parts[2] &&
                        !rank.IsAtMaxTrainingLevel() && pc.IsAbilityKnownAndTrainable(ability.Template) &&
                        training.AvailableAbilities.Contains(rank); },delegate { training.ChosenAbility = rank; },ability.Template.name);
            }
            else return false;
        }

        private static bool StoryEnum<TValue>(string input, out TValue value) where TValue : struct
        {
            value = default(TValue);
            if (string.IsNullOrEmpty(input) || !Enum.IsDefined(typeof(TValue),input)) return false;
            value = (TValue)Enum.Parse(typeof(TValue),input,false);
            return true;
        }
    }
}
