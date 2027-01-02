// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer

using System;
using System.Collections.Generic;
using System.Globalization;
using Steamworks;
using UnityEngine;

namespace InfinityToolkit
{
    // Only read the Steam session the game already initialized. Never initialize a
    // second client, request stats, submit awards or query a different user's data.
    public static class CastoffAwards
    {
        private const uint Product = 272270;
        private const string Unavailable = "Steam account data unavailable. Reopen after the game connects to Steam.";
        private static readonly List<Texture2D> icons = new List<Texture2D>();
        private static ulong session;
        private static long bytesRemaining;

        internal static bool VerifiedSteam { get { return Hub.Project == "Tsunami" && Hub.Store == "Steam"; } }

        // Keep the page index intact for rail navigation, existing pins and bindings.
        // The privacy controls on that page are useful on every storefront.
        internal static string SectionKey(string id)
        {
            return id=="deskAwards" && !VerifiedSteam ? "exCrash" : id;
        }

        internal static void Bind()
        {
            Clear();
            // A null provider would delegate to the generic SDK discovery path.
            Hub.Provider = Unsupported;
            Hub.AccountCurrent = null;
            if (!VerifiedSteam) return;
            Hub.Provider = Read;
            Hub.AccountCurrent = Current;
        }

        private static string Unsupported(List<Award> records)
        {
            Clear();
            records.Clear();
            if (Hub.Project != "Tsunami") return "Torment is not active.";
            if (Hub.Store == "GOG") return "Torment on GOG has no achievements.";
            return "No verified achievement provider for this build. Local toolkit features remain available.";
        }

        private static ulong Active()
        {
            if (!VerifiedSteam) return 0;
            var manager = SteamManagerInXile.Instance;
            if (manager == null || !manager.IsSteamEnabled() || !SteamUser.BLoggedOn() ||
                SteamUtils.GetAppID().m_AppId != Product) return 0;
            CSteamID user = SteamUser.GetSteamID();
            return user.IsValid() && user.BIndividualAccount() ? user.m_SteamID : 0;
        }

        public static bool Current()
        {
            try { if (session != 0 && session == Active()) return true; }
            catch (Exception) { }
            Clear();
            return false;
        }

        internal static bool Available()
        {
            if (!VerifiedSteam) return false;
            try { return Active() != 0; }
            catch (Exception) { return false; }
        }

        public static void Clear()
        {
            session = 0;
            foreach (Texture2D image in icons)
                if (image != null) UnityEngine.Object.Destroy(image);
            icons.Clear();
            bytesRemaining = 4 * 1024 * 1024;
        }

        private static Texture Icon(string id)
        {
            Texture2D image = null;
            try
            {
                int handle = SteamUserStats.GetAchievementIcon(id);
                uint w, h;
                if (handle <= 0 || !SteamUtils.GetImageSize(handle, out w, out h) ||
                    w == 0 || h == 0 || w > 256 || h > 256) return null;
                int stride = (int)w * 4, size = stride * (int)h;
                if (size > bytesRemaining) return null;
                byte[] raw = new byte[size];
                if (!SteamUtils.GetImageRGBA(handle, raw, size)) return null;
                byte[] pixels = new byte[size];
                for (int i = 0; i < h; ++i)
                    Buffer.BlockCopy(raw,i*stride,pixels,size-(i+1)*stride,stride);
                image = new Texture2D((int)w, (int)h, TextureFormat.RGBA32, false);
                image.LoadRawTextureData(pixels);
                image.Apply(false, true);
                icons.Add(image);
                bytesRemaining -= size;
                return image;
            }
            catch (Exception)
            {
                if (image != null) UnityEngine.Object.Destroy(image);
                return null;
            }
        }

        private static string Text(string raw)
        {
            if (raw == null) return "";
            return raw.Replace('<','‹').Replace('>','›').Trim();
        }

        public static string Read(List<Award> records){return Read17(records,true);}
        internal static ulong Session17 {get{return session;}}
        internal static bool Matches17(ulong expected)
        {
            try{return expected!=0 && expected==Active();}
            catch(Exception){return false;}
        }
        internal static string Read17(List<Award> records,bool images)
        {
            if (!VerifiedSteam) return Unsupported(records);
            Clear();
            records.Clear();
            bool complete = false;
            try
            {
                ulong initial = Active();
                if (initial == 0) return Unavailable;
                uint count = SteamUserStats.GetNumAchievements();
                if (count == 0 || count > 512) return "Steam did not return a usable catalog. Progress is unknown.";
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (uint i=0; i<count; ++i)
                {
                    string id = SteamUserStats.GetAchievementName(i);
                    if (String.IsNullOrEmpty(id) || !seen.Add(id)) return "Incomplete Steam catalog. Reopen to refresh.";
                    bool earned;
                    uint since;
                    if (!SteamUserStats.GetAchievementAndUnlockTime(id, out earned, out since))
                    {
                        since = 0;
                        if (!SteamUserStats.GetAchievement(id, out earned)) return Unavailable;
                    }
                    var item = new Award { Earned=earned, Date="", Description="" };
                    if (!earned && SteamUserStats.GetAchievementDisplayAttribute(id,"hidden") != "0")
                        item.Name = "Secret achievement";
                    else
                    {
                        item.Name = Text(SteamUserStats.GetAchievementDisplayAttribute(id,"name"));
                        if (item.Name.Length == 0) return "A Steam achievement name is unavailable. Reopen to refresh.";
                        item.Description = Text(SteamUserStats.GetAchievementDisplayAttribute(id,"desc"));
                        if (earned && since != 0 && since != UInt32.MaxValue)
                            item.Date = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(since)
                                .ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
                        if(images)item.Icon = Icon(id);
                    }
                    records.Add(item);
                }
                if (initial != Active() || count != SteamUserStats.GetNumAchievements()) return Unavailable;
                session = initial;
                complete = true;
                return null;
            }
            catch (Exception) { return Unavailable; }
            finally { if (!complete) { records.Clear(); Clear(); } }
        }
    }
}
