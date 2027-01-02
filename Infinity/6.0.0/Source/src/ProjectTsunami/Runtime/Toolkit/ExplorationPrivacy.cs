// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Reflection;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // The standalone Unity CrashLog component registers a callback when present.
        // Gate only its exception path. Do not replace Unity's shared callbacks,
        // capture message text, query identities, or block unrelated network calls.
        private static volatile int exCrashOptOut;
        private static bool exPrivacyMissing;
        private static Type ExCrashType(string suffix)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != "UnityEngine.CrashLog") continue;
                return assembly.GetType("UnityEngine.CrashLog."+suffix,false);
            }
            return null;
        }

        private static bool ExGuardPrivacy()
        {
            if (exHooks.ContainsKey("crashlog")) return true;
            Type runner = ExCrashType("LoggingCoroutineRunner");
            if (runner == null)
            {
                // Resolve only a direct game reference at startup, before a scene
                // can register a bound delegate. Assemblies are never downloaded.
                foreach (AssemblyName reference in typeof(UnityCloud).Assembly.GetReferencedAssemblies())
                {
                    if (reference.Name != "UnityEngine.CrashLog") continue;
                    runner = Assembly.Load(reference).GetType("UnityEngine.CrashLog.LoggingCoroutineRunner",false);
                    break;
                }
            }
            if (runner == null || !typeof(MonoBehaviour).IsAssignableFrom(runner) ||
                InfinityToolkit.Hub.Digest(runner.Assembly.Location) != CastoffPrivacy.Reporter) return false;
            Type[] signature = {typeof(string),typeof(string),typeof(LogType)};
            MethodInfo target = runner.GetMethod("PostLog",signature);
            return target != null && !target.IsStatic && target.ReturnType == typeof(void)
                && ExHook("crashlog",runner,"PostLog","ExAllowLog",null,signature);
        }

        private static bool ExAllowLog(LogType __2)
        {
            return CastoffPrivacy.Allow(__2 == LogType.Exception,exCrashOptOut);
        }

        private static void ExLoadPrivacy()
        {
            exCrashOptOut = Preference("crash",0,1,CastoffPrivacy.DefaultOptOut);
            exPrivacyMissing = false;
            if (exCrashOptOut == 0) return;
            try { exPrivacyMissing = !ExGuardPrivacy(); }
            catch { exPrivacyMissing = true; }
        }

        private static int ExCrashActive()
        {
            try
            {
                Type reporting = ExCrashType("CrashReporting");
                if (reporting == null) return 0;
                FieldInfo field = reporting.GetField("Runner",BindingFlags.NonPublic|BindingFlags.Static);
                if (field == null) return -1;
                return field.GetValue(null) as MonoBehaviour == null ? 0 : 1;
            }
            catch { return -1; }
        }

        private void ExPrivacyMenu()
        {
            int state = ExCrashActive();
            See(T("exCrash"),T(state < 0 ? "partial" : state == 1 ? "exPresent" : "exAbsent"));
            if (exPrivacyMissing) See(T("exCrash"),T("exUnavailable"));
            ExToggle("OptOut",delegate {return exCrashOptOut;}, delegate(int n){exCrashOptOut=n;exPrivacyMissing=false;},
                delegate {return exCrashOptOut!=0 || ExGuardPrivacy();},"crash");
        }
    }
}
