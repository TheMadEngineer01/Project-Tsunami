// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using InXile.SaveLoad;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectTsunami.Runtime;

namespace InfinityToolkit
{
    internal sealed class CastSamples17
    {
        string sample;
        internal void Reset(){sample=null;}
        internal bool Ready(string next)
        {
            bool ready=!String.IsNullOrEmpty(next) && sample==next;
            sample=next;
            return ready;
        }
        internal static string Scope(string store,string file,long stamp,long length)
        {
            if(String.IsNullOrEmpty(store)||String.IsNullOrEmpty(file)||stamp<=0||length<=0)return null;
            using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(
                    store+"\n"+file.ToLowerInvariant()+"\n"+stamp+"\n"+length))).Replace("-","").Substring(0,32);
        }
    }

    public static partial class Hub
    {
        internal static string SpeechState17="Waiting for a visible line";
        internal static string snapshot17;
        static string fromFilter17,queuedCard17;
        static int fromOffset17;
        static Vector2 fromScroll17;
        internal static bool fromCatalog17;
        internal static string route17;
        static Entry repeat17;
        internal static void Repeat17(){if(repeat17!=null)Say(repeat17);}
        internal static string SaveScope17()
        {
            try
            {
                if(GameState.IsLoading || GameState.s_playerCharacter==null || SaveLoadExecutor.IsLoadingData()
                    || SaveLoadExecutor.IsSaving() || String.IsNullOrEmpty(GameState.LoadedFileName))return null;
                string raw=GameState.LoadedFileName;
                string name=Path.GetFileName(raw);
                string ext=SaveFileNameAndPathHelper.GetCompoundSaveExtension();
                if(!name.EndsWith(ext,StringComparison.OrdinalIgnoreCase))name+=ext;
                var file=new FileInfo(Path.Combine(SaveFileNameAndPathHelper.GetCompoundSaveFilePath(),name));
                if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
                if(Path.IsPathRooted(raw) && !String.Equals(Path.GetFullPath(raw),file.FullName,StringComparison.OrdinalIgnoreCase))return null;
                return CastSamples17.Scope(Store,file.FullName,file.LastWriteTimeUtc.Ticks,file.Length);
            } catch(Exception){return null;}
        }
        internal static string HistoryName17()
        {
            if(snapshot17==null || snapshot17!=SaveScope17())throw new IOException();
            return Project+"-"+snapshot17+".dialogue.tsv";
        }
        internal static bool OutfitCard17(string audit)
        {
            if(!optedIn || BackerPolicy.Find(audit)==null || (rewardRows==null && !LoadRewards()))return false;
            foreach(var row in rewardRows)
                if(row.Id==audit)
                {
                    ShowFeature("Digital Rewards");
                    if(!FeatureActive || page!="Digital Rewards")return false;
                    queuedCard17=audit;
                    return true;
                }
            return false;
        }
        static void Record17(string[] item)
        {
            var piece=BackerPolicy.Find(item[1]);
            if(piece==null)
            {
                Info(item[1]=="TSU-001"?"Backer’s Outfit Set · three pieces · reference only":
                     item[4].IndexOf("actor",StringComparison.OrdinalIgnoreCase)>=0?"Related actor · reference":
                     item[4].IndexOf("ITM_",StringComparison.OrdinalIgnoreCase)>=0?"Equipment · reference":"Reference record");
                return;
            }
            if(Click("Backer outfit · Item sources · "+item[2]))
            {
                fromFilter17=filter;fromOffset17=offset;fromScroll17=scroll;
                route17=piece.Id;
            }
        }
        internal static void ResumeCatalog17()
        {
            fromCatalog17=false;
            ShowFeature("Catalog");
            if(FeatureActive && page=="Catalog" && optedIn)
            {filter=fromFilter17;offset=fromOffset17;scroll=fromScroll17;}
        }
    }
}

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        internal static bool Combat17()
        {
            return MonoBehaviourSingleton<InXile.Combat.CombatManager>.HasInstance() &&
                MonoBehaviourSingleton<InXile.Combat.CombatManager>.GetInstance()!=null &&
                MonoBehaviourSingleton<InXile.Combat.CombatManager>.GetInstance().IsInCombatExcludingStartupAndShutdown;
        }
    }
}
