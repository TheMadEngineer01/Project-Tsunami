// SPDX-License-Identifier: MPL-2.0
using System;
using InXile.Combat;
using UnityEngine;
using InfinityToolkit;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal static bool HasGameFocus() { return exFocused; }
        internal static object ActiveEnemy()
        {
            if (!ExFight()) return null;
            var manager=MonoBehaviourSingleton<CombatManager>.GetInstance();
            var actor=manager.CurrentCombatant;
            if (actor==null || !actor.TurnReady || manager.IsCurrentlyPlayersTurn() ||
                actor.IsPlayerControlled() || actor.Mob==null || actor.Mob.Combatant!=actor ||
                ExPair(actor.Mob,exPlayer.PC)!=-1) return null;
            return actor;
        }
    }

    internal static class EnemyTurns
    {
        internal static readonly CrisisPace Pace=new CrisisPace();
        internal static string Notice="";
        internal static void Tick(bool window)
        {
            if (!Pace.Active && Pace.Percent==100) return;
            try
            {
                var clock=TimeController.Instance;
                bool enabled=clock!=null && !window && !clock.Paused && !clock.UiPaused && Hub.FocusedForCrisis;
                object hostile=enabled ? NativeToolkit.ActiveEnemy() : null;
                float now=Time.timeScale;
                float next=Pace.Sample(hostile,now,clock==null ? 0f : clock.NormalTime,enabled);
                if (next!=now) Time.timeScale=next;
            }
            catch (Exception) { End(); Notice="Enemy acceleration stopped because the current turn could not be verified."; }
        }
        internal static void End()
        {
            float now=Time.timeScale;
            float next=Pace.Release(now);
            if (next!=now) Time.timeScale=next;
            Notice="";
        }
    }
}

namespace InfinityToolkit
{
    public static partial class Hub
    {
        internal static bool FocusedForCrisis { get { return IsFocused(); } }
        internal static void CrisisOptions()
        {
            var pace=ProjectTsunami.Runtime.EnemyTurns.Pace;
            Info("Hostile turns   /   "+pace.Percent+"%");
            Info("Fast-forward the game clock only during a confirmed enemy turn. Includes animations and effects. Player turns, peaceful crises and conversations keep normal timing.");
            Info("Only runs from normal speed in standard campaigns. No turns are skipped. This setting lasts until the Toolkit unloads.");
            var clock=TimeController.Instance;
            Info("Actual clock "+Time.timeScale.ToString("0.00")+"× · "+(pace.Percent==100?"normal requested":clock==null?"clock unavailable":
                clock.Paused || clock.UiPaused?"paused":"suspended while the Toolkit is open. Resumes on a verified hostile turn at normal speed."));
            if (Click("Normal speed · 1×")) {pace.Percent=100;ProjectTsunami.Runtime.EnemyTurns.End();}
            if (Click("Enemy turns at 1.5×")) pace.Percent=150;
            if (Click("Enemy turns at 2×")) pace.Percent=200;
            if (Click("Enemy turns at 3×")) pace.Percent=300;
            if (ProjectTsunami.Runtime.EnemyTurns.Notice.Length>0) Info(ProjectTsunami.Runtime.EnemyTurns.Notice);
        }
    }
}
