// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace ProjectTsunami.Runtime
{
    internal static class StorefrontProfile
    {
        private const string GameName = "Assembly-CSharp";
        private const string FirstpassName = "Assembly-CSharp-firstpass";
        private const string GogGame = "657CFE1DDE9D3B9ABDCD4F3703E58ACFEE3FA1959FA53E5AF338524FD0F49A22";
        private const string GogFirstpass = "6C16778E0E4F0C79F16CCC424DD9589E9F8A964ACC63F15426F11040AFFD22D5";
        private const string SteamGame = "677CB9884B3ADC18A65005D37A55784164821F484F970339CD15297105686664";
        private const string SteamFirstpass = "59A4F58568CA57229DEA6648D653875986713EEE5BCC878CBA0B619FB91A37CC";

        internal static void RequireSupportedBuild()
        {
            Assembly nativeGame = typeof(Conditionals).Assembly;
            if (!object.ReferenceEquals(typeof(FlowChart).Assembly, nativeGame))
                throw new InvalidOperationException("The condition and conversation types must come from the same game assembly.");

            string gamePath = RequireLoadedLocation(nativeGame, GameName);
            string firstpassPath = RequireLoadedLocation(typeof(FlowChart).BaseType.Assembly, FirstpassName);
            string expectedFirstpass = Path.Combine(Path.GetDirectoryName(gamePath), FirstpassName + ".dll");
            if (!string.Equals(firstpassPath, expectedFirstpass, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The loaded firstpass assembly must be next to the loaded game assembly.");

            string gameHash;
            string firstpassHash;
            using (FileStream game = File.OpenRead(gamePath))
            using (FileStream firstpass = File.OpenRead(firstpassPath))
            using (SHA256 sha = SHA256.Create())
            {
                gameHash = BitConverter.ToString(sha.ComputeHash(game)).Replace("-", "");
                firstpassHash = BitConverter.ToString(sha.ComputeHash(firstpass)).Replace("-", "");
            }

            RequirePair(gameHash, firstpassHash);
        }

        internal static void RequirePair(string gameHash,string firstpassHash)
        {
            if (!((gameHash == GogGame && firstpassHash == GogFirstpass)
                || (gameHash == SteamGame && firstpassHash == SteamFirstpass)))
                throw new InvalidOperationException("Unsupported game and firstpass assembly pair: "
                    + gameHash + " / " + firstpassHash + ".");
        }

        private static string RequireLoadedLocation(Assembly assembly, string expectedName)
        {
            string location = assembly.Location;
            if (!string.Equals(assembly.GetName().Name, expectedName, StringComparison.Ordinal)
                || string.IsNullOrEmpty(location) || !Path.IsPathRooted(location)
                || !string.Equals(Path.GetFileName(location), expectedName + ".dll", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected a loaded " + expectedName + " assembly with a rooted DLL location.");
            return Path.GetFullPath(location);
        }
    }
}
