using ProjectTsunami.Runtime;
using System;
using System.Reflection;
using HarmonyLib;

namespace TidesMod.ExpandedParty
{
    internal sealed class Plugin : RuntimeModule
    {
        internal override string ModuleId { get { return Id; } }
        public const string Id = "org.jecs.tidesmod.expandedparty";
        public const string Version = "0.1.4";
        private static Plugin instance;
        private Setting<bool> featureEnabled;
        private Setting<int> maximumSize;
        private Harmony harmony;
        private bool installed;
        private bool faulted;
        private bool applicationQuitting;
        private bool harmonyUnpatched;
        private bool overrideObserved;
        private bool unsupportedRosterObserved;
        private int activeCapacity;
        public static bool ExpansionReady
        {
            get { return instance != null && !instance.applicationQuitting && instance.installed && !instance.faulted && instance.featureEnabled.Value && NativeUi.CanExpand; }
        }
        public static int EffectiveCapacity { get { return ExpansionReady ? instance.activeCapacity : 4; } }

        internal override void Initialize()
        {
            instance = this;
            featureEnabled = Config.Bind("General", "Enabled", false,
                "Opt-in experimental expanded-party mechanics/UI. Restart after changes. Use protected test saves; do not disable and load an expanded-roster save into vanilla UI.");
            maximumSize = Config.Bind("Party", "MaximumActivePartySize", 8,
                "Maximum active party size (4 through 8).", 4, 8);
            Logger.LogInfo("EXPANDED_PARTY_LOADED version=" + Version + " enabled=" + featureEnabled.Value + " configuredMaximum=" + maximumSize.Value);
            if (!featureEnabled.Value || maximumSize.Value <= 4)
            {
                Logger.LogInfo("EXPANDED_PARTY_DISABLED originalConditionalsAndUiPreserved=true");
                return;
            }
            try
            {
                activeCapacity = maximumSize.Value;
                MethodInfo target = ValidateGameTargets();
                harmony = new Harmony(Id);
                if (!NativeUi.Install(harmony, activeCapacity, Logger))
                    throw new InvalidOperationException("Native UI target installation did not establish all prerequisites.");
                RuntimePatches.Add(harmony, target, new HarmonyMethod(typeof(Plugin), "IsPartyFullPrefix"), null);
                NativeArrival.Install(harmony, activeCapacity, Logger);
                installed = true;
                Logger.LogInfo("EXPANDED_PARTY_PATCHES_INSTALLED maximum=" + activeCapacity
                    + " partyGate=NativeUi.CanExpand firstNSlotSemantics=true knownGameplayQualification=false");
            }
            catch (Exception error)
            {
                faulted = true;
                Logger.LogError("EXPANDED_PARTY_INSTALL_FAULT " + error);
                RollBackPatches();
            }
            if (installed) OomStoredCapacityPolicy.Install(Logger);
        }

        private static MethodInfo ValidateGameTargets()
        {
            StorefrontProfile.RequireSupportedBuild();
            MethodInfo target = typeof(Conditionals).GetMethod("IsPartyFull", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (target == null || target.ReturnType != typeof(bool) || target.GetMethodBody() == null)
                throw new MissingMethodException("Expected public static bool global Conditionals.IsPartyFull().");
            MethodInfo getParty = typeof(Party).GetMethod("GetInstance", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            PropertyInfo members = typeof(Party).GetProperty("PartyMembers", BindingFlags.Public | BindingFlags.Instance);
            if (getParty == null || getParty.ReturnType != typeof(Party) || members == null || members.PropertyType != typeof(PartyMemberAI[]))
                throw new MissingMemberException("Expected Party.GetInstance() and Party.PartyMembers PartyMemberAI[] accessors.");
            return target;
        }

        private static bool IsPartyFullPrefix(ref bool __result)
        {
            Plugin current = instance;
            if (current == null || current.applicationQuitting || !current.installed || current.faulted || !current.featureEnabled.Value
                || current.activeCapacity <= 4 || !NativeUi.CanExpand)
                return true;
            try
            {
                Party party = Party.GetInstance();
                if (party == null) return true;
                PartyMemberAI[] members = party.PartyMembers;
                int capacity = current.activeCapacity;
                if (members == null || capacity < 4 || capacity > 8 || members.Length < capacity)
                    throw new InvalidOperationException("Party slots cannot represent configured capacity " + capacity);
                for (int slot = capacity; slot < members.Length; slot++)
                    if (members[slot] != null)
                    {
                        __result = true;
                        if (!current.unsupportedRosterObserved)
                        {
                            current.unsupportedRosterObserved = true;
                            current.Logger.LogWarning("EXPANDED_PARTY_UNSUPPORTED_ROSTER occupiedSlotOutsideConfiguredPrefix=" + slot
                                + " maximum=" + capacity + " recruitmentGateClosed=true noRosterMutation=true");
                        }
                        return false;
                    }
                // Vanilla tests the first four slots rather than the total non-null
                // count. Preserve that exact rule over the configured first N slots.
                bool full = true;
                for (int slot = 0; slot < capacity; slot++)
                    if (members[slot] == null) { full = false; break; }
                __result = full;
                if (!current.overrideObserved)
                {
                    current.overrideObserved = true;
                    current.Logger.LogInfo("EXPANDED_PARTY_GATE_EXECUTED maximum=" + capacity + " result=" + full + " uiReady=true");
                }
                return false;
            }
            catch (Exception error)
            {
                current.faulted = true;
                current.Logger.LogError("EXPANDED_PARTY_GATE_FAULT revertingToOriginalConditionals=true " + error);
                return true;
            }
        }

        private void RollBackPatches()
        {
            installed = false;
            try { NativeUi.Cleanup(); }
            catch (Exception error) { Logger.LogError("EXPANDED_PARTY_UI_CLEANUP_FAULT " + error); }
            UnpatchOwnedHarmony();
        }

        private void UnpatchOwnedHarmony()
        {
            NativeArrival.Shutdown();
            try { OomStoredCapacityPolicy.Shutdown(!applicationQuitting); }
            catch (Exception error) { Logger.LogError("OOM_STORED_CAPACITY_CLEANUP_FAULT originalR06ChannelUnchanged=true " + error); }
            if (harmony != null && !harmonyUnpatched)
            {
                RuntimePatches.Remove(harmony);
                harmonyUnpatched = true;
                Logger.LogInfo("EXPANDED_PARTY_UNPATCHED owner=" + Id);
            }
        }

        internal override void ApplicationQuit()
        {
            if (applicationQuitting) return;
            applicationQuitting = true;
            installed = false;
            // Process teardown is not live feature rollback. Native Party/UI may
            // already be destroyed; do not query it or restore/refresh objects.
            NativeUi.BeginApplicationQuit();
            Logger.LogInfo("EXPANDED_PARTY_APPLICATION_QUIT capClosed=true skipNativeRefresh=true skipRuntimeRestore=true skipGameRosterAccess=true");
            try { UnpatchOwnedHarmony(); }
            catch (Exception error) { Logger.LogError("EXPANDED_PARTY_QUIT_UNPATCH_FAULT " + error); }
        }

        internal override void Stop()
        {
            if (applicationQuitting)
            {
                // Normally already removed in OnApplicationQuit. This is an
                // idempotent retry if that removal failed, never native cleanup.
                try { UnpatchOwnedHarmony(); }
                catch (Exception error) { Logger.LogError("EXPANDED_PARTY_QUIT_UNPATCH_FAULT " + error); }
                Logger.LogInfo("EXPANDED_PARTY_QUIT_DESTROY skipNativeRefresh=true skipRuntimeRestore=true skipGameRosterAccess=true");
            }
            else if (harmony != null) RollBackPatches();
            instance = null;
        }
    }
}
