// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
// TSU-016.01/.02/.05. Scope reads to local game assets. Never retain a chart or emit a path.
using System;
using System.IO;
using System.Security.Cryptography;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using ProjectTsunami.Runtime;

namespace TidesMod.Coexistence
{
    internal static class ResourceGuard
    {
        internal static void Initialize()
        {
            StorefrontProfile.RequireSupportedBuild();
            using (SHA256 sha = SHA256.Create())
            using (FileStream input = File.OpenRead(typeof(FlowChartData).Assembly.Location))
                if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "") !=
                    "9D325864B1311E08598143CCEA19B93497B668AE7294BBB49A104FFE94F132D7")
                    throw new InvalidOperationException("Unsupported conversation API.");
        }

        internal static bool Local(string path)
        {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal)
                || !string.Equals(Path.GetExtension(path), ".conversation", StringComparison.OrdinalIgnoreCase)) return false;
            string root = Path.GetFullPath(UnityEngine.Application.streamingAssetsPath).TrimEnd('\\','/') + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(path);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || full.IndexOf(':', 2) >= 0) return false;
            FileInfo source = new FileInfo(ModuleConfiguration.OrdinaryPath(full));
            return source.Exists && source.Length > 0 && source.Length <= 8 * 1024 * 1024;
        }

        internal static Guid Speaker(ConversationData data, CompanionNames.Companions companion)
        {
            if (data == null || data.CharacterMappings == null) return Guid.Empty;
            string name = companion.ToString();
            Guid found = Guid.Empty;
            foreach (ConversationData.CharacterMapping map in data.CharacterMappings)
            {
                if (map == null || string.IsNullOrEmpty(map.InstanceTag)) return Guid.Empty;
                if (!string.Equals(map.InstanceTag, name, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(map.InstanceTag, "Companion_" + name, StringComparison.OrdinalIgnoreCase)) continue;
                if (found != Guid.Empty || map.Guid == Guid.Empty) return Guid.Empty;
                found = map.Guid;
            }
            if (found == Guid.Empty) return found;
            int matches = 0;
            foreach (ConversationData.CharacterMapping map in data.CharacterMappings)
                if (map.Guid == found) matches++;
            return matches == 1 ? found : Guid.Empty;
        }
    }
}
