using ProjectTsunami.Runtime;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using OEIFormats.FlowCharts;

namespace TidesMod.Coexistence
{
    internal sealed class Plugin : RuntimeModule
    {
        internal override string ModuleId { get { return Id; } }
        public const string Id = "org.jecs.tidesmod.coexistence";
        public const string Version = "6.0.0";
        private static Plugin instance;
        private Setting<bool> featureEnabled;
        private Harmony harmony;
        private bool installed, faulted, applicationQuitting, harmonyUnpatched;
        private int mainThread;
        private bool updateOwnershipAttempted, ownershipAwakeStarted, ownershipStopped;
        private int keptPair;
        private static System.Guid witnessed17;
        private static int witnessedPlayer17;
        internal static bool Witnessed17()
        {
            var active=GameState.s_playerCharacter;
            return active!=null && !GameState.IsLoading && witnessed17!=System.Guid.Empty
                && active.SessionID==witnessed17 && active.GetInstanceID()==witnessedPlayer17;
        }
        private static void Observe17()
        {
            var active=GameState.s_playerCharacter;
            if (active==null) return;
            witnessedPlayer17=active.GetInstanceID();
            witnessed17=active.SessionID;
        }
        private const string ArrivalHarmonyId = Id + ".resolved-circus-arrival";
        private Harmony arrivalHarmony;
        private bool arrivalInstallAttempted, arrivalInstalled, arrivalFaulted, arrivalStopped, arrivalUnpatchAttempted;
        private int suppressedResolvedArrivals;
        public static bool Ready { get { return instance != null && !instance.applicationQuitting && instance.installed && !instance.faulted && !instance.ownershipStopped && instance.mainThread > 0 && instance.featureEnabled.Value; } }

        internal override void Initialize()
        {
            if (ownershipAwakeStarted || ownershipStopped)
            {
                ownershipStopped = true; installed = false; faulted = true;
                Logger.LogError("COEXISTENCE_OWNERSHIP_LIFECYCLE_CLOSED duplicateOrStoppedAwake=true noRearm=true");
                try { UnpatchOwnedHarmony(); }
                catch (Exception error) { Logger.LogError("COEXISTENCE_UNPATCH_FAULT " + error.GetType().Name); }
                return;
            }
            ownershipAwakeStarted = true;
            instance = this;
            // Bootstrap Awake does not establish actual Unity Update ownership.
            featureEnabled = Config.Bind("General", "Enabled", false,
                "Keep both companions on an individual selection. Explicitly dismissing both still works. Requires restart.");
            Logger.LogInfo("COEXISTENCE_LOADED version=" + Version + " enabled=" + featureEnabled.Value);
            if (!featureEnabled.Value)
            {
                Logger.LogInfo("COEXISTENCE_DISABLED originalScriptsPreserved=true");
                return;
            }
            try
            {
                ResourceGuard.Initialize();
                MethodInfo target = NativeContext.Initialize();
                harmony = new Harmony(Id);
                RuntimePatches.Add(harmony, target, new HarmonyMethod(typeof(Plugin), "ExecuteScriptsPrefix"), null);
                installed = true;
                Logger.LogInfo("COEXISTENCE_PATCH_INSTALLED target=FlowChart.ExecuteScripts scope=validatedPair originalGraphUnchanged=true runtimeNarrativeQualified=false");
            }
            catch (Exception error)
            {
                faulted = true;
                Logger.LogError("COEXISTENCE_INSTALL_FAULT originalBehaviorPreserved=true " + error.GetType().Name);
                try { UnpatchOwnedHarmony(); }
                catch (Exception unpatchError) { Logger.LogError("COEXISTENCE_UNPATCH_FAULT " + unpatchError.GetType().Name); }
            }
            // This channel owns its binding/install catch; failure cannot fault the accepted removal hook.
            InitializeArrivalChannel();
        }

        // Isolated successor: once from actual Unity Update, never from bootstrap Awake.
        internal override void Tick()
        {
            if (!installed || applicationQuitting || ownershipStopped || faulted || updateOwnershipAttempted) return;
            updateOwnershipAttempted = true;
            try
            {
                int observed = Thread.CurrentThread.ManagedThreadId;
                if (observed <= 0) throw new InvalidOperationException("invalid_update_thread_identity");
                mainThread = observed;
                Logger.LogInfo("COEXISTENCE_UPDATE_OWNERSHIP_BOUND version=6.0.0 managedThread=" + mainThread + " once=true noNativeStateWritten=true");
            }
            catch (Exception error)
            {
                ownershipStopped = true; faulted = true; installed = false;
                Logger.LogError("COEXISTENCE_OWNERSHIP_FAULT noRearm=true originalBehaviorPreserved=true " + error.GetType().Name);
                try { UnpatchOwnedHarmony(); }
                catch (Exception unpatchError) { Logger.LogError("COEXISTENCE_UNPATCH_FAULT " + unpatchError.GetType().Name); }
            }
        }

        private static bool ExecuteScriptsPrefix(FlowChart __instance, List<ScriptCall> scriptCalls, FlowChartPlayer player)
        {
            Plugin current = instance;
            if (current == null || current.applicationQuitting || current.ownershipStopped || !current.installed || current.faulted || !current.featureEnabled.Value || current.mainThread == 0) return true;
            try
            {
                if (Thread.CurrentThread.ManagedThreadId != current.mainThread)
                    throw new InvalidOperationException("not_plugin_update_main_thread");
                if (!NativeContext.IsCandidate(__instance, player, scriptCalls)) return true;
                FlowChartData data = NativeContext.RequireBoundChart(__instance, player);
                if (!CoexistencePolicy.TryMatch(data, player.CurrentNodeID, scriptCalls)) return true;
                NativeContext.RequireBothCompanions();
                current.Logger.LogInfo("COEXISTENCE_SINGLE_REMOVAL_SUPPRESSED count=" + (++current.keptPair));
                Observe17();
                // The whole list is exactly the one verified removal. Leave
                // native transition/read/quest/cutscene processing to its caller.
                return false;
            }
            catch (Exception error)
            {
                current.faulted = true;
                current.Logger.LogError("COEXISTENCE_CONTEXT_FAULT originalBehaviorPreserved=true suppressionClosedUntilRestart=true " + error.GetType().Name);
                return true;
            }
        }

        private void InitializeArrivalChannel()
        {
            if (!installed || faulted || applicationQuitting || ownershipStopped || !featureEnabled.Value
                || arrivalInstallAttempted || arrivalStopped) return;
            arrivalInstallAttempted = true;
            try
            {
                MethodInfo target = NativeContext.InitializeArrival();
                arrivalHarmony = new Harmony(ArrivalHarmonyId);
                RuntimePatches.Add(arrivalHarmony, target, new HarmonyMethod(typeof(Plugin), "ResolvedCircusArrivalPrefix"), null);
                arrivalInstalled = true;
                Logger.LogInfo("COEXISTENCE_ARRIVAL_PATCH_INSTALLED exactCallbackOnly=true storedHistoryRequired=true nativeQualified=false");
            }
            catch (Exception error)
            {
                StopArrivalChannel("install_fault", error);
            }
        }

        private static bool ResolvedCircusArrivalPrefix(OnLoadCircusMinor __instance)
        {
            Plugin current = instance;
            if (current == null || current.applicationQuitting || current.ownershipStopped || !current.installed
                || current.faulted || !current.featureEnabled.Value || current.mainThread == 0
                || !current.arrivalInstalled || current.arrivalFaulted || current.arrivalStopped) return true;
            try
            {
                if (Thread.CurrentThread.ManagedThreadId != current.mainThread)
                    throw new InvalidOperationException("arrival_not_plugin_update_main_thread");
                string witness;
                if (!NativeContext.HasResolvedCircusArrival(__instance, out witness)) return true;
                current.suppressedResolvedArrivals++;
                Observe17();
                current.Logger.LogInfo("COEXISTENCE_RESOLVED_ARRIVAL_STARTER_SUPPRESSED witness=" + witness
                    + " count=" + current.suppressedResolvedArrivals
                    + " finalExitDispatchWitnessOnly=true nativeEffectsComplete=false historyWritten=false otherOnLoadEffectsPreserved=true");
                return false;
            }
            catch (Exception error)
            {
                current.StopArrivalChannel("read_fault", error);
                return true;
            }
        }

        private void StopArrivalChannel(string reason, Exception failure)
        {
            arrivalStopped = true;
            arrivalInstalled = false;
            if (failure != null) arrivalFaulted = true;
            if (arrivalHarmony != null && !arrivalUnpatchAttempted)
            {
                arrivalUnpatchAttempted = true;
                try { RuntimePatches.Remove(arrivalHarmony); }
                catch (Exception error)
                {
                    try { Logger.LogError("COEXISTENCE_ARRIVAL_UNPATCH_FAULT oldRemovalChannelUntouched=true " + error.GetType().Name); }
                    catch { } // New-channel diagnostics cannot interrupt the old owner's teardown.
                }
            }
            if (failure != null)
            {
                try { Logger.LogError("COEXISTENCE_ARRIVAL_CHANNEL_CLOSED reason=" + reason
                    + " originalCallbackPreserved=true oldRemovalChannelUntouched=true noRearm=true " + failure.GetType().Name); }
                catch { } // Preserve the native callback and accepted removal channel even if logging fails.
            }
        }

        private void UnpatchOwnedHarmony()
        {
            StopArrivalChannel("owner_shutdown", null);
            installed = false;
            if (harmony != null && !harmonyUnpatched)
            {
                RuntimePatches.Remove(harmony);
                harmonyUnpatched = true;
                Logger.LogInfo("COEXISTENCE_UNPATCHED owner=" + Id);
            }
        }

        internal override void ApplicationQuit()
        {
            ownershipStopped = true;
            if (applicationQuitting) return;
            applicationQuitting = true;
            installed = false;
            Logger.LogInfo("COEXISTENCE_APPLICATION_QUIT suppressionClosed=true skipNativeAccess=true skipRuntimeRestore=true");
            try { UnpatchOwnedHarmony(); }
            catch (Exception error) { Logger.LogError("COEXISTENCE_QUIT_UNPATCH_FAULT " + error.GetType().Name); }
        }

        internal override void Stop()
        {
            ownershipStopped = true; installed = false;
            try { UnpatchOwnedHarmony(); }
            catch (Exception error) { Logger.LogError("COEXISTENCE_DESTROY_UNPATCH_FAULT " + error.GetType().Name); }
            if (object.ReferenceEquals(instance, this)) instance = null;
        }
    }
}
