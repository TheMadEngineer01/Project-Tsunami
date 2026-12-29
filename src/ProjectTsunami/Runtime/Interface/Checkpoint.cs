// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using InXile.SaveLoad;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private string checkpointName="", checkpointStamp="";
        private bool requireCheckpoint;
        // Query the game's header index. Never extract a header or overwrite a game slot.
        private static string CheckpointStamp(string name)
        {
            try
            {
                if (String.IsNullOrEmpty(name) || name.Length>80 || name!=name.Trim() || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0
                    || name=="." || name==".." || name.EndsWith(".",StringComparison.Ordinal)
                    || name.StartsWith("AutoSave",StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("QuickSave",StringComparison.OrdinalIgnoreCase)
                    || GameState.s_playerCharacter==null || GameState.IsLoading || !SaveLoadManager.CanSave()
                    || SaveLoadExecutor.IsSaving() || SaveLoadExecutor.IsLoadingData()) return "";
                Type cache=typeof(SaveLoadExecutor).Assembly.GetType("InXile.SaveLoad.SavedGameCache",true);
                object index=cache.GetProperty("Instance").GetValue(null,null);
                if(index==null || !(bool)cache.GetProperty("IsReady").GetValue(index,null)) return "";
                string path=Path.GetFullPath(Path.Combine(SaveFileNameAndPathHelper.GetCompoundSaveFilePath(),
                    name+SaveFileNameAndPathHelper.GetCompoundSaveExtension()));
                var entries=(List<HeaderFileSaveData>)cache.GetMethod("GetExistingSaveHeaders").Invoke(index,null);
                foreach(var entry in entries)
                {
                    if(entry==null || !String.Equals(entry.CompoundSaveFilePath,path,StringComparison.OrdinalIgnoreCase)
                        || !CurrentSaveGameVersion.IsVersionCompatibleWithCurrent(entry.SaveGameVersion)
                        || entry.LevelName!=SceneManager.GetActiveScene().name
                        || entry.PlayerGender!=GameState.s_playerCharacter.PC.Gender) continue;
                    var info=new FileInfo(path);
                    if(!info.Exists || info.Length<64 || info.Length>128L*1024*1024
                        || Math.Abs((info.LastWriteTime-entry.TimeStamp).TotalSeconds)>120) return "";
                    using(FileStream input=UnifiedPreferences.OpenOrdinary(path))
                    using(SHA256 digest=SHA256.Create())
                    {
                        if(input==null || input.ReadByte()!=80 || input.ReadByte()!=75)return "";
                        input.Position=0;
                        return BitConverter.ToString(digest.ComputeHash(input));
                    }
                }
            }
            catch(Exception) { }
            return "";
        }

        private void CheckpointControls()
        {
            GUILayout.Label(Text("desk.checkpoint"),wrap);
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("tsu.save");
            string next=GUILayout.TextField(checkpointName,80,GUILayout.MinWidth(110));
            if(next!=checkpointName){checkpointName=next;checkpointStamp="";}
            Button(Text("desk.verify"),delegate {checkpointStamp=CheckpointStamp(checkpointName);});
            GUILayout.EndHorizontal();
            if(checkpointStamp.Length==0)GUILayout.Label(Text("desk.unverified"),wrap);
            else GUILayout.Label(Text("desk.verified")+"   "+checkpointStamp.Substring(0,11),wrap);
        }
        private bool CheckpointValid()
        {
            return !requireCheckpoint || checkpointStamp.Length>0&&checkpointStamp==CheckpointStamp(checkpointName);
        }
    }
}
