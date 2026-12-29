// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-014.03/.04. Never award or clear platform achievements.
using System;
using HarmonyLib;
using UnityEngine;
using InXile;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private void WorldExtras()
        {
            bool local = MonoBehaviourSingleton<AchievementManager>.HasInstance();
            var platform = SteamManagerInXile.Instance;
            See(T("achievement"), T(local ? "managerReady" : "managerMissing") + " · "
                + T(platform != null && platform.IsSteamEnabled() ? "steamReady" : "steamUnknown") + " · " + T("awardsUnknown"));
            if (GameState.Mode != null && GameState.Mode.Option != null)
            {
                var opt = GameState.Mode.Option;
                bool on = opt.AlwaysShowInteractablesInCombat;
                Edit(T("highlight"),T(on ? "enabled" : "disabled"),on ? 1 : 0,0,1,on ? 0 : 1,
                    "highlightEffect",delegate { return GameState.Mode != null && ReferenceEquals(opt,GameState.Mode.Option)
                        && opt.AlwaysShowInteractablesInCombat == on; },
                    delegate(int requested) {
                        if (requested != 0 && requested != 1) return null;
                        opt.AlwaysShowInteractablesInCombat = requested == 1;
                        return Readback(opt.AlwaysShowInteractablesInCombat ? 1 : 0,requested);
                    });
            }
            int visible = 0;
            foreach (var trigger in UnityEngine.Object.FindObjectsOfType<TrapTriggerGeneric>())
                if (trigger != null && trigger.isActiveAndEnabled && trigger.gameObject.activeInHierarchy
                    && FogOfWar.PointVisibleInFog(trigger.transform.position)) visible++;
            See(T("triggers"), N(visible) + " · " + T("triggerInfo"));
            if (AwardScaling.Ready)
            {
                int old = AwardScaling.Scale;
                Edit(T("xpPercent"),T("session"),old,50,300,old == 100 ? 125 : 100,"adjustAwards",
                    delegate { return AwardScaling.Ready && old == AwardScaling.Scale; },
                    delegate(int value) {
                        if (value < 50 || value > 300) return null;
                        AwardScaling.Scale = value;
                        return Readback(AwardScaling.Scale,value);
                    });
            }
        }
    }

    internal static class AwardScaling
    {
        private static Harmony harmony;
        internal static int Scale = 100;
        internal static bool Ready { get { return harmony != null; } }
        internal static void Start(IRuntimeHost log)
        {
            if (harmony != null) return;
            var owner = new Harmony("org.jecs.projecttsunami.awards");
            try
            {
                foreach (string name in new[] { "AddPlayerXP","AddPartyXP" })
                {
                    var method = typeof(Scripts).GetMethod(name,new[] { typeof(int) });
                    if (method == null || method.ReturnType != typeof(void) || !method.IsStatic)
                        throw new MissingMethodException();
                    RuntimePatches.Add(owner,method,new HarmonyMethod(typeof(AwardScaling),"Adjust"),null);
                }
                harmony = owner;
            }
            catch (Exception e)
            {
                RuntimePatches.Remove(owner);
                log.Log("Wellspring","Warning","TSUNAMI_AWARD_UNAVAILABLE " + e.GetType().Name);
            }
        }
        internal static int Adjusted(int value,int percent)
        {
            if (value <= 0 || value > 100000 || percent < 50 || percent > 300 || percent == 100) return value;
            return Math.Max(1,(value*percent + 50)/100);
        }
        private static void Adjust(ref int __0)
        {
            if (Scale == 100 || !Ready) return;
            try
            {
                if (GameState.IsLoading || GameState.Instance == null || GameState.Mode == null
                    || GameState.Instance.TrialOfIron || GameState.Mode.TrialOfIron || GameState.s_playerCharacter == null) return;
                __0 = Adjusted(__0,Scale);
            }
            catch { Scale = 100; }
        }
        internal static void Stop()
        {
            Scale = 100;
            if (harmony != null) { RuntimePatches.Remove(harmony); harmony = null; }
        }
    }
}
