// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// COM-007..009/018, TSU-003..010. Local only. No persisted native references.
using System;
using System.Collections.Generic;
using Game.Character;
using InXile;
using InXile.Combat;
using InXile.SaveLoad;
using inXile.UI.TTON;
using UnityEngine.SceneManagement;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private const int Limit = 64;
        private static readonly string[] Names = {
            "character", "training", "abilities", "inventory", "sources",
            "tides", "crisis", "map", "quests", "globals", "world",
            "deskCatalog", "deskLoot", "deskShop", "deskGear",
            "deskWalk", "deskCombat", "deskAwards", "deskDisplay", "deskUtility",
            "deskEffects", "deskBuilds", "deskTalent", "deskNarrative", "deskProfile", "deskCyphers", "deskArtifacts"
        };
        internal string[] Sections { get { return Array.ConvertAll<string,string>(Names, id => T(InfinityToolkit.CastoffAwards.SectionKey(id))); } }

        internal static string PageId(int page){return InfinityToolkit.CastoffAwards.SectionKey(Names[page]);}
        internal static string DirectoryStamp()
        {
            try {
                var active=GameState.s_playerCharacter;
                if(active==null || active.PC==null || GameState.IsLoading || GameState.ApplicationQuitting ||
                    SaveLoadExecutor.IsLoadingData() || SaveLoadExecutor.IsSaving())return null;
                var roster=Party.GetInstance();
                if(roster==null || roster.PartyMembers==null)return null;
                string stamp=active.SessionID.ToString("N")+"|"+N(active.GetInstanceID())+"|"+
                    SceneManager.GetActiveScene().name+"|"+GameState.LoadedFileName;
                foreach(var a in roster.PartyMembers)
                    stamp+=a==null || a.Mob==null ? "|-" : "|"+N(a.Mob.GetInstanceID())+"."+MemberId(a).ToString("N");
                return stamp;
            } catch(Exception) { return null; }
        }
        private string query, rowOwner;
        internal bool IsDirectory { get; set; }
        internal bool Truncated { get { return overflow; } }
        // Resolve against a fresh actor list before selecting an action. Names may collide.
        private void DescribeActor(PC actor)
        {
            rowOwner=null;
            if (actor==null) return;
            if (actor==hero) { rowOwner="PC"; return; }
            var identity=actor.GetComponent<CompanionInstanceID>();
            if (identity!=null && identity.Guid!=Guid.Empty)
                rowOwner=identity.Companion+" #"+identity.Guid.ToString("N");
            else rowOwner="@"+N(actor.GetInstanceID());
        }
        private bool overflow, incomplete, writable, inBattle;
        private Player player;
        private PC hero;
        private Party party;
        private PartyMemberAI[] members;
        private object[] occupied;
        private Guid[] identities;
        private static Guid MemberId(PartyMemberAI member)
        {
            if(member==null||member.Mob==null)return Guid.Empty;
            var companion=member.Mob.GetComponent<CompanionInstanceID>();
            return companion==null?Guid.Empty:companion.Guid;
        }
        private Guid session;
        private Scene scene;
        private string loaded;

        internal void Invalidate()
        {
            Cancel();
            CancelAdvancement();
            activeTurn17=null;
            rowOwner=null;
            results.Clear();
            player = null;
            hero = null;
            party = null;
            members = null;occupied=null;identities=null;
            loaded = query = null;
            session = Guid.Empty;
            scene = default(Scene);
        }

        // Private verification witness. No identifiers, text or save values.
        // A restored party can bypass SpawnPartyHere, the only method that clears
        // the new-game start marker. Check actual load and transition state instead.
        private int gate;
        internal int Gate { get { return gate; } }
        private bool Ready()
        {
            gate = 1;
            if (GameState.ApplicationQuitting || GameState.IsLoading || GameState.Instance == null
                || !SceneManager.GetActiveScene().isLoaded || GameState.s_playerCharacter == null
                || SaveLoadExecutor.IsSaving() || SaveLoadExecutor.IsLoadingData()) return false;
            gate = 2;
            if (!MonoBehaviourSingleton<SceneTransitionManager>.HasInstance()) return false;
            SceneTransitionManager transition = SceneTransitionManager.GetInstance();
            return transition != null && !transition.InTransition && GameState.s_playerCharacter.PC != null;
        }

        private bool MayEdit()
        {
            if (!Ready()) return false;
            gate = 4;
            if (player == null || party == null || hero == null || hero.IsDead()
                || GameState.Instance.TrialOfIron || GameState.Mode == null || GameState.Mode.TrialOfIron) return false;
            gate = 5;
            if (!ReferenceEquals(GameState.s_playerCharacter, player) || !ReferenceEquals(player.PC, hero)
                || !ReferenceEquals(Party.GetInstance(), party) || player.SessionID != session
                || !scene.Equals(SceneManager.GetActiveScene()) || GameState.LoadedFileName != loaded
                || !player.gameObject.activeInHierarchy || !party.IsInParty(hero)) return false;
            gate = 6;
            if (player.Attacking || player.Casting || Cutscene.CutsceneActive || Conditionals.IsInConversation()) return false;
            gate = 7;
            if (Windows.IsAnyWindowOpen() || CombatState.IsInCombatIncludingStartupAndShutdown() != inBattle) return false;
            gate = 8;
            PartyMemberAI[] current = party.PartyMembers;
            if (current == null || current.Length != members.Length) return false;
            for (int i = 0; i < current.Length; i++)
            {
                if (!ReferenceEquals(current[i], members[i]) || current[i]!=null && (!ReferenceEquals(current[i].Mob,occupied[i]) || MemberId(current[i])!=identities[i])) return false;
                if (current[i] != null && (!current[i].gameObject.activeInHierarchy || current[i].Slot != i))
                    return false;
            }
            gate = 9;
            if (inBattle) return CombatState.IsInCombatExcludingStartupAndShutdown();
            if (!SaveLoadManager.CanSave()) return false;
            gate = 10;
            if (hero.AIBehaviorController == null || hero.AIBehaviorController.IsDoingAction) return false;
            gate = 0;
            return true;
        }

        // Search is user-initiated only. No scans or state edits in the rendering loop.
        internal NativeRow[] Search(int section, string filter)
        {
            if (busy) return new NativeRow[0];
            Invalidate();
            query = (filter ?? string.Empty).Trim();
            if (Items17Policy.ItemPage(section)) Items17Begin(section);
            overflow = incomplete = writable = inBattle = false;
            busy = true;
            try
            {
                if (!Ready() || section < 0 || section >= Names.Length) return Unavailable();
                gate = 3;
                player = GameState.s_playerCharacter;
                hero = player.PC;
                party = Party.GetInstance();
                if (party == null || party.PartyMembers == null || !party.IsInParty(hero)) return Unavailable();
                members = (PartyMemberAI[])party.PartyMembers.Clone();
                occupied=new object[members.Length]; identities=new Guid[members.Length];
                for(int i=0;i<members.Length;i++)if(members[i]!=null){occupied[i]=members[i].Mob;identities[i]=MemberId(members[i]);}
                session = player.SessionID;
                CheckCampaign17();
                scene = SceneManager.GetActiveScene();
                loaded = GameState.LoadedFileName;
                inBattle = CombatState.IsInCombatIncludingStartupAndShutdown();
                writable = MayEdit() && (section == 16 || (section == 6) == inBattle);
                if(!outfitRequest) PartySearch17(section);
                if (outfitRequest) { outfitCaptured=true; return new NativeRow[0]; }
                if (section == 6 && !inBattle) return Notice("noTurn");
                if (!writable && section != 4 && section != 9)
                    results.Add(new NativeRow(T("readOnly"), T(inBattle && section != 6 ? "exploreOnly" : "blocked")));
                switch (section)
                {
                    case 0: Character(); break;
                    case 1: Training(); break;
                    case 2: Abilities(); break;
                    case 3: Inventory(false); break;
                    case 25: Inventory(false,1); break;
                    case 26: Inventory(true,2); break;
                    case 4: Inventory(true); break;
                    case 5: Tides(); break;
                    case 6: Crisis(); break;
                    case 7: Map(); break;
                    case 8: Quests(); break;
                    case 9: Globals17(); break;
                    case 10: World(); WorldExtras(); break;
                    default:
                        if (section < 15) InventoryDesk(section - 11);
                        else if (section < 20) ExplorationDesk(section - 15);
                        else NarrativeDesk(section - 20);
                        break;
                }
                if (incomplete) results.Add(new NativeRow(T("readOnly"), T("partial")));
                if (overflow) results.Add(new NativeRow(T("narrow"), string.Empty));
                if (results.Count == 0) return Notice("empty");
                return results.ToArray();
            }
            catch (Exception)
            {
                gate += 100;
                results.Clear();
                return Unavailable();
            }
            finally { busy = false; }
        }

        private NativeRow[] Unavailable() { return Notice("unavailable"); }

        private NativeRow[] Notice(string reason)
        {
            return new[] { new NativeRow(T(reason), string.Empty) };
        }

        private bool Match(string label, string detail)
        {
            return query.Length == 0 || rowOwner!=null && rowOwner.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0
                || label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || detail.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Add(NativeRow row, bool exact, string id=null, string route=null)
        {
            row.SearchId=id;
            row.Route=route;
            row.OwnerKey=rowOwner;
            row.Listed=true;
            if (results.Count >= Limit)
            {
                overflow = true;
                if (!exact) return;
                results.RemoveAt(results.Count - 1);
            }
            if (exact) results.Insert(0, row);
            else results.Add(row);
        }

        private void See(string label, string detail, string id = null, string route = null)
        {
            bool exact = id != null && string.Equals(id, query, StringComparison.OrdinalIgnoreCase);
            if (exact || Match(label, detail) || id!=null && id.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                Add(new NativeRow(label,detail),exact,id,route);
        }

        private void Edit(string label, string detail, int current, int min, int max, int suggestion,
            string effectKey, Func<bool> consistent, Func<int, string> apply, string id = null)
        {
            bool exact = id != null && string.Equals(id, query, StringComparison.OrdinalIgnoreCase);
            string reading = current>=0 && current<3 && effectKey=="checkEffect" ? World17Policy.Display[current] :
                current>=0 && current<3 && effectKey=="nSkillWarning" ? World17Policy.Skill[current] : N(current);
            string display = reading + "  " + detail;
            if (!exact && !Match(label, display) && (id==null || id.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)) return;
            if (!writable || min > max || suggestion == current || suggestion < min || suggestion > max)
            {
                Add(new NativeRow(label, display), exact,id);
                return;
            }
            string range = T("range") + " " + N(min) + (min == max ? "" : "–" + N(max));
            Add(new NativeRow(label, display, current, min, max, suggestion, range, T(effectKey),
                T(inBattle ? "battleRecovery" : "recovery"),
                delegate { return MayEdit() && consistent(); }, apply), exact,id);
        }

        private static string Clean(string label)
        {
            if (string.IsNullOrEmpty(label)) return string.Empty;
            return label.Replace('<', '‹').Replace('>', '›').Replace('\n', ' ').Replace('\r', ' ');
        }

        private bool Eligible(PC actor)
        {
            return actor != null && !actor.IsDead() && actor.gameObject.activeInHierarchy
                && party.IsInParty(actor) && actor.AIBehaviorController != null
                && !actor.AIBehaviorController.IsDoingAction && !actor.IsReflection;
        }

        private IEnumerable<PC> Characters()
        {
            yield return hero;
            foreach (PartyMemberAI member in members)
            {
                if (member == null || member.Secondary) continue;
                PC actor = member.Mob as PC;
                if (actor != null && actor != hero && !actor.IsReflection) yield return actor;
            }
        }
    }
}
