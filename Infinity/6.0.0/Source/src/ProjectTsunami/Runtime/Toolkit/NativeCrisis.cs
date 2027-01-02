// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-008.01..04. No synthetic turns, free-cost flags or actor swaps.
using System;
using System.Globalization;
using Combat;
using Game.Character;
using InXile;
using InXile.Combat;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private sealed class Turn
        {
            private readonly CombatManager manager;
            private readonly RoundKeeper keeper;
            private readonly Round round;
            private readonly TurnTaker turn;
            private readonly Combatant combatant;
            internal readonly PC Actor;
            internal readonly ITurnLogic Logic;
            internal readonly int RoundNumber, AP, Moves, Items, Health, MaxHealth;
            private readonly int might, speed, intellect;
            private readonly float used, range, second;
            private readonly int maximumMoves;

            internal Turn(CombatManager manager)
            {
                this.manager = manager;
                keeper = manager.RoundKeeper;
                round = keeper.currentRound;
                turn = round[0];
                combatant = manager.CurrentCombatant;
                Actor = (PC)combatant.Mob;
                Logic = combatant.Logic;
                RoundNumber = keeper.CurrentRoundNumber;
                AP = Logic.RemainingActions;
                Moves = Logic.RemainingMoves;
                Items = Logic.RemainingItems;
                Health = Actor.GetHealth();
                MaxHealth = Actor.GetMaxHealth();
                might = Actor.MightStatPool.Current;
                speed = Actor.SpeedStatPool.Current;
                intellect = Actor.IntellectStatPool.Current;
                used = Logic.UsedMovement;
                range = Logic.MaximumMovement;
                second = Logic.MaximumSecondMovement;
                maximumMoves = combatant.NumCombatMoveActions;
            }

            internal bool Same(int ap, int moves, int hp)
            {
                return manager != null && MonoBehaviourSingleton<CombatManager>.HasInstance()
                    && MonoBehaviourSingleton<CombatManager>.GetInstance() == manager
                    && manager.IsInCombatExcludingStartupAndShutdown && manager.IsCurrentlyPlayersTurn()
                    && ReferenceEquals(manager.RoundKeeper, keeper) && ReferenceEquals(keeper.currentRound, round)
                    && keeper.CurrentRoundNumber == RoundNumber && round.Count > 0 && ReferenceEquals(round[0], turn)
                    && combatant != null && turn.combatant == combatant && manager.CurrentCombatant == combatant
                    && combatant.Mob == Actor && Actor.Combatant == combatant && combatant.IsPlayerControlled()
                    && combatant.CanTakeTurn && combatant.IsActionAllowed && !combatant.IsFinished
                    && combatant.ActiveInCombat && !combatant.IsDoingAction && !combatant.IsDead
                    && ReferenceEquals(combatant.Logic, Logic) && Logic.RemainingActions == ap
                    && Logic.RemainingMoves == moves && Logic.RemainingItems == Items && Logic.UsedMovement == used
                    && Logic.MaximumMovement == range && Logic.MaximumSecondMovement == second
                    && combatant.NumCombatMoveActions == maximumMoves && Actor.GetHealth() == hp
                    && Actor.GetMaxHealth() == MaxHealth && Actor.MightStatPool.Current == might
                    && Actor.SpeedStatPool.Current == speed && Actor.IntellectStatPool.Current == intellect;
            }

            internal bool Unchanged() { return Same(AP, Moves, Health); }
        }

        private void Crisis()
        {
            Turn turn;
            try
            {
                if (!MonoBehaviourSingleton<CombatManager>.HasInstance()) throw new InvalidOperationException();
                turn = new Turn(MonoBehaviourSingleton<CombatManager>.GetInstance());
                if (!turn.Unchanged() || !Eligible(turn.Actor) || turn.Health <= 0 || turn.Health > turn.MaxHealth)
                    throw new InvalidOperationException();
            }
            catch (Exception)
            {
                results.Add(new NativeRow(T("noTurn"), Waiting17()));
                return;
            }
            PC pc = turn.Actor;
            if(!IsDirectory) activeTurn17=turn;
            string who = Clean(pc.Name()) + " · ";
            string round = T("turn") + " " + N(turn.RoundNumber);
            See(who+"Round "+N(turn.RoundNumber),"Actions "+turn.AP+" · moves "+turn.Moves+" · distance "+
                turn.Logic.RemainingMovement.ToString("0.##",CultureInfo.CurrentCulture)+" · items "+turn.Items+
                " · HP "+turn.Health+"/"+turn.MaxHealth);
            Func<bool> valid = delegate { return Eligible(pc) && turn.Unchanged(); };
            if (turn.AP >= 0 && turn.AP < 8)
                Edit(who + T("ap"), round, turn.AP, turn.AP + 1, turn.AP + 1, turn.AP + 1, "apEffect",
                    valid, delegate(int target) {
                        turn.Logic.GrantAdditionalActionAction(1);
                        return turn.Same(target, turn.Moves, turn.Health) ? N(target) : null;
                    });
            else See(who + T("ap"), N(turn.AP) + " · " + round);

            string distance = T("distance") + " " + turn.Logic.RemainingMovement.ToString("0.##", CultureInfo.CurrentCulture);
            if (turn.Moves >= 0 && turn.Moves < 8 && turn.Logic.MaximumMovement > 0
                && turn.Logic.GetType().FullName == "Combat.MovementPoolCombatTurnLogic" && turn.Logic.UsedMovement >= 0)
                Edit(who + T("move"), round + " · " + distance, turn.Moves, turn.Moves + 1, turn.Moves + 1,
                    turn.Moves + 1, "moveEffect", valid, delegate(int target) {
                        float before = turn.Logic.RemainingMovement;
                        turn.Logic.GrantAdditionalMoveAction(1);
                        float after = turn.Logic.RemainingMovement;
                        return turn.Same(turn.AP, target, turn.Health) && after > before
                            ? N(target) + " · " + T("distance") + " " + after.ToString("0.##", CultureInfo.CurrentCulture)
                            : null;
                    });
            else See(who + T("move"), N(turn.Moves) + " · " + distance);
            Edit(who + T("health"), "/ " + N(turn.MaxHealth) + " · " + round, turn.Health, turn.Health + 1,
                turn.MaxHealth, turn.MaxHealth, "healthEffect", valid, delegate(int target) {
                    pc.HealStat(Stat.Health, target - turn.Health, pc, false, false);
                    return turn.Same(turn.AP, turn.Moves, target) ? N(target) : null;
                });

            foreach (Ability ability in pc.CharacterAbilities)
            {
                try
                {
                    ActiveAbility active = ability as ActiveAbility;
                    if (!PlayerAbility(active) || !ReferenceEquals(active.Owner, pc)) continue;
                    string label = who + Clean(active.DisplayName);
                    int uses = active.CurrentUsageCount, cap = active.MaxUsageCount;
                    bool cooling = active.IsInCooldownRecovery();
                    GameUtilities.DurationTimeframes period = active.CooldownLength, capPeriod = active.MaxUsageType;
                    string detail = T("used") + " " + N(uses) + (cap > 0 ? "/" + N(cap) : "")
                        + " · " + T("cooldown") + " " + (cooling ? "1" : "0");
                    // Native reset only. Usage caps and the real new-turn event are independent.
                    if (cooling && !active.IsInitializedForUsage && !active.IsGrantedByItem && !active.AtMaxUsage()
                        && (period == GameUtilities.DurationTimeframes.ROUND || period == GameUtilities.DurationTimeframes.CRISIS))
                        Edit(label + " · " + T("cooldown"), detail, 1, 0, 0, 0, "cooldownEffect", delegate {
                            return valid() && PlayerAbility(active) && pc.HasAbility(active) && ReferenceEquals(active.Owner, pc)
                                && active.CooldownLength == period && active.IsInCooldownRecovery()
                                && !active.AtMaxUsage() && active.CurrentUsageCount == uses && active.MaxUsageCount == cap
                                && active.MaxUsageType == capPeriod && !active.IsInitializedForUsage && !active.IsGrantedByItem;
                        }, delegate(int ignored) {
                            active.ForceCooldownComplete();
                            return turn.Unchanged() && !active.IsInCooldownRecovery() && active.CurrentUsageCount == uses
                                && active.MaxUsageCount == cap && active.MaxUsageType == capPeriod ? "0" : null;
                        }, active.Template.name);
                    else See(label, detail, active.Template.name);
                }
                catch (Exception) { incomplete = true; }
            }
        }
    }
}
