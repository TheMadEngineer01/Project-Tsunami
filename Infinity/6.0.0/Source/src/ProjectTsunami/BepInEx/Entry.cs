// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using BepInEx;
using BepInEx.Logging;
using ProjectTsunami.Runtime;

namespace ProjectTsunami.BepInExAdapter
{
    [BepInPlugin("org.jecs.projecttsunami", "Project Tsunami", TsunamiRuntime.Version)]
    [BepInProcess("TidesOfNumenera.exe")]
    public sealed class Entry : BaseUnityPlugin
    {
        private void Awake()
        {
            TsunamiRuntime.Start(new Host(Logger));
        }

        private sealed class Host : IRuntimeHost
        {
            private readonly ManualLogSource log;

            internal Host(ManualLogSource log) { this.log = log; }
            public string LoaderName { get { return "BepInEx"; } }
            public string ConfigurationDirectory { get { return Paths.ConfigPath; } }

            public void Log(string module, string level, string message)
            {
                string line = "[" + module + "] " + message;
                if (level == "Error") log.LogError(line);
                else if (level == "Warning") log.LogWarning(line);
                else log.LogInfo(line);
            }
        }
    }
}
