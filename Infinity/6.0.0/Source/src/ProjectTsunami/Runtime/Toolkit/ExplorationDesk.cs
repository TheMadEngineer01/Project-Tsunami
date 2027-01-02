// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Game.Character;
using HarmonyLib;
using InXile;
using InXile.Combat;
using InXile.SaveLoad;
using UnityEngine;
using UnityEngine.SceneManagement;
using inXile.UI;
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // Preferences affect the display and input only. Campaign offsets and
        // combat switches expire with the player object and are never serialized.
        private sealed class Expedition
        {
            internal int Keys, MapClick, Follow, Gait, Pan, Zoom, Ui = 100;
            internal int Walk = 100, Run = 100, Hidden = 100;
            internal int Guard, Timers, Untargetable, Healing, Recover, Notify, Avoid, Terrain;
            internal int Incoming = 100, Outgoing = 100, Summons = 100;
            internal int HitParty, HitHostile, CritParty, CritHostile;
            internal int Sales = 100, Buys = 100, Shins = 100;
            internal int Rest = 100;
        }
        private static Expedition ex = new Expedition();
        private static UnifiedPreferences exPrefs;
        private static Player exPlayer;
        private static Guid exSession;
        private static Scene exScene;
        private static bool exOpen, exFault, exSubscribed;
        private static bool exFocused = true;

        internal static void ExplorationFocus(bool focused)
        {
            exFocused = focused;
            if (!focused)
            {
                try { ExReleaseWalking(); }
                catch { exErrors++; exFault = true; }
                exPanTail = Vector3.zero;
                exZoomTail = 0;
            }
        }
        private static int exErrors;
        private static readonly Dictionary<string,Harmony> exHooks = new Dictionary<string,Harmony>();

        private static bool ExHook(string name, Type type, string method, string before, string after, params Type[] exact)
        {
            if (exHooks.ContainsKey(name)) return true;
            Harmony owner = null;
            try
            {
                const BindingFlags flags = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
                MethodInfo target = exact.Length > 0 ? type.GetMethod(method,flags,null,exact,null) : type.GetMethod(method,flags);
                if (target == null || target.IsAbstract || target.ContainsGenericParameters) return false;
                owner = new Harmony("org.jecs.projecttsunami.exploration." + name);
                RuntimePatches.Add(owner,target,before == null ? null : new HarmonyMethod(typeof(NativeToolkit), before),
                    after == null ? null : new HarmonyMethod(typeof(NativeToolkit), after));
                exHooks.Add(name,owner);
                return true;
            }
            catch
            {
                if (owner != null) { try { RuntimePatches.Remove(owner); } catch { exErrors++; } }
                exErrors++;
                return false;
            }
        }

        private static int Preference(string suffix, int min, int max, int fallback)
        {
            int value;
            return exPrefs != null && int.TryParse(exPrefs.Read("explore." + suffix,""),NumberStyles.None,
                CultureInfo.InvariantCulture,out value) && ExplorationPolicy.Supported(value,min,max) ? value : fallback;
        }

        private static void ExLoad()
        {
            ex = new Expedition();
            ex.Keys = Preference("keys",0,2,0);
            ex.MapClick = Preference("map",0,1,0);
            ex.Follow = Preference("follow",0,1,0);
            ex.Pan = Preference("pan",0,150,0);
            ex.Zoom = Preference("zoom",0,150,0);
            int preset = Preference("interface",0,7,4);
            ex.Ui = preset == 0 ? 0 : 80+preset*5;
            exLostScale = false;
            exPanTail = Vector3.zero;
            exZoomTail = 0;
            if (ex.Pan != 0 && !ExPanHook()) ex.Pan = 0;
            if (ex.Zoom != 0 && !ExZoomHook()) ex.Zoom = 0;
        }

        internal static void ExplorationConfigure(UnifiedPreferences preferences)
        {
            exPrefs = preferences;
            ExLoadPrivacy();
            try
            {
                ExLoad();
                if (!exSubscribed)
                {
                    EventInfoBase<EventInfo_CrisisStarted>.Subscribe(ExCrisisStart);
                    try { EventInfoBase<EventInfo_CrisisEnded>.Subscribe(ExCrisisEnd); }
                    catch { EventInfoBase<EventInfo_CrisisStarted>.Unsubscribe(ExCrisisStart); throw; }
                    exSubscribed = true;
                }
            }
            catch { exErrors++; ex = new Expedition(); }
        }

        private static bool ExStandard()
        {
            return !exFault && exPlayer != null && GameState.Instance != null && GameState.Mode != null
                && !GameState.Instance.TrialOfIron && !GameState.Mode.TrialOfIron && !GameState.IsLoading
                && !GameState.ApplicationQuitting && GameState.s_playerCharacter == exPlayer && exPlayer.SessionID == exSession
                && exPlayer.PC != null && !exPlayer.PC.IsDead() && exScene.isLoaded && exScene == SceneManager.GetActiveScene()
                && !SaveLoadExecutor.IsSaving() && !SaveLoadExecutor.IsLoadingData()
                && MonoBehaviourSingleton<SceneTransitionManager>.HasInstance()
                && !MonoBehaviourSingleton<SceneTransitionManager>.GetInstance().InTransition;
        }

        private static bool ExClear()
        {
            return ExStandard() && !Cutscene.CutsceneActive && !Conditionals.IsInConversation()
                && (FadeManager.Instance == null || !FadeManager.Instance.IsFading);
        }

        private static void ExLeave()
        {
            previewOwner17=null;zoomStatus17="";
            ExReleaseWalking();
            ExRestoreCanvas();
            ExRestoreFog();
            exRecovery = null;
            recovered17=null; dismissed17.Clear();
            exMarker = null;
            queued17 = null;
            exTrapCache.Clear();
            exPlayer = null;
            exSession = Guid.Empty;
            exScene = default(Scene);
            ex = new Expedition();
        }

        internal static void ExplorationTick(bool overlayOpen)
        {
            exOpen = overlayOpen;
            try
            {
                Player current = GameState.s_playerCharacter;
                if (GameState.IsLoading || current == null || current.PC == null || GameState.Instance == null || GameState.Mode == null
                    || GameState.Instance.TrialOfIron || GameState.Mode.TrialOfIron || current.SessionID == Guid.Empty || GameState.ApplicationQuitting)
                {
                    if (!ReferenceEquals(exPlayer,null)) ExLeave();
                    return;
                }
                Scene here = SceneManager.GetActiveScene();
                if (!here.isLoaded) return;
                if (exPlayer != current || current.SessionID != exSession || here != exScene)
                {
                    ExLeave();
                    exPlayer = current;
                    exSession = current.SessionID;
                    exScene = here;
                    exFault = false;
                    ExLoad();
                }
                if (exFault) return;
                if (Tick17()) return;
                ExCanvasUpdate();
                if (ex.Terrain != 0 || !ReferenceEquals(exFogLayer,null)) ExMapLayer();
                if (exRecovery != null) ExSettle();
                if (ex.Gait != 0 || ex.Keys != 0 || ex.MapClick != 0 || exMarker != null || ex.Follow != 0
                    || exHeld || exFollowTarget != null || exPending != null || ex.Notify != 0 || exTimingPending)
                    ExWalkTick();
                else if (exOpen || !exFocused) ExReleaseWalking();
            }
            catch (Exception)
            {
                exErrors++;
                exFault = true;
                ex = new Expedition();
                try { ExReleaseWalking(); ExRestoreCanvas(); ExRestoreFog(); } catch { exErrors++; }
            }
        }

        internal static string ExplorationStatus()
        {
            return "hooks=" + exHooks.Count + " events=" + (exSubscribed ? 1 : 0)
                + " errors=" + exErrors + " fault=" + (exFault ? 1 : 0)
                + " walk=" + exWalkSamples.Summary() + " run=" + exRunSamples.Summary()
                + " frame=" + exFrameSamples.Summary() + " blocked=" + exRejectedMoves
                + " recovery=" + exSettled + " scale=" + exLiveScale;
        }

        internal static void ExplorationShutdown()
        {
            previewOwner17=null;zoomStatus17="";
            ex = new Expedition();
            try { ExLeave(); } catch { exErrors++; }
            if (exSubscribed)
            {
                try { EventInfoBase<EventInfo_CrisisStarted>.Unsubscribe(ExCrisisStart); } catch { exErrors++; }
                try { EventInfoBase<EventInfo_CrisisEnded>.Unsubscribe(ExCrisisEnd); } catch { exErrors++; }
            }
            exSubscribed = false;
            foreach (Harmony owner in exHooks.Values) { try { RuntimePatches.Remove(owner); } catch { exErrors++; } }
            exHooks.Clear();
            exCrashOptOut = 0;
            exPrefs = null;
        }

        private void ExSetting(string key, Func<int> get, Action<int> set, int low, int high, int suggestion,
            string detail, string saved, Func<bool> prepare)
        {
            int old = get();
            Expedition observed = ex;
            if (old == suggestion) suggestion = low == old ? high : low;
            Edit(T("ex" + key), detail, old, low, high, suggestion, saved == null ? "exSession" : "exPreference",
                delegate { return ex == observed && ExStandard() && get() == old; }, delegate(int target) {
                    if (target < low || target > high || get() != old || ex != observed || !ExStandard()) return null;
                    if (prepare != null && !prepare()) return null;
                    if (saved != null)
                    {
                        if (exPrefs == null) return null;
                        exPrefs.Save(new Dictionary<string,string> { { "explore." + saved, N(target) } });
                    }
                    set(target);
                    return Readback(get(),target);
                });
        }

        private void ExToggle(string key, Func<int> get, Action<int> set, Func<bool> prepare, string saved)
        {
            ExSetting(key,get,set,0,1,1,T(get()==1 ? "enabled" : "disabled"),saved,prepare);
        }

        private void ExPercent(string key, Func<int> get, Action<int> set, int min, int max, Func<bool> prepare)
        {
            ExSetting(key,get,set,min,max,get() == 100 ? 125 : 100,"% · " + T("exLocal"),null,prepare);
        }

        private void ExplorationDesk(int page)
        {
            if (exFault) See(T("exState"), T("partial"));
            if (page == 0) ExMovementMenu();
            else if (page == 1) ExCrisisMenu();
            else if (page == 2) ExAchievementMenu();
            else if (page == 3) ExDisplayMenu();
            else if (page == 4) ExUtilityMenu();
        }
    }
}
