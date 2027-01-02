// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.IO;
using System.Security.Cryptography;
using InXile.SaveLoad;
using InfinityToolkit;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        // Only the native save created for an outfit action can produce this
        // record. No external names or user-supplied paths enter file operations.
        private sealed class OutfitCheckpoint
        {
            internal readonly string Name;
            private readonly string file, digest;
            private readonly NativeToolkit order;
            private readonly DateTime modified;
            private readonly long size;
            private readonly int epoch;
            private bool stale;

            private string CurrentPath()
            {
                if (SaveFileNameAndPathHelper.GetCompoundSaveExtension()!=".ttn")
                    throw new InvalidDataException();
                return ModuleConfiguration.OrdinaryPath(Path.Combine(
                    SaveFileNameAndPathHelper.GetCompoundSaveFilePath(),Name+".ttn"));
            }

            internal OutfitCheckpoint(NativeToolkit source,string nativeName)
            {
                order=source;
                epoch=outfitEpoch;
                Name=nativeName;
                file=CurrentPath();
                using (var stream=UnifiedPreferences.OpenOrdinary(file))
                using (var sha=SHA256.Create())
                {
                    if (stream==null || stream.Length<64 || stream.Length>128L*1024*1024)
                        throw new InvalidDataException();
                    size=stream.Length;
                    modified=File.GetLastWriteTimeUtc(file);
                    digest=BitConverter.ToString(sha.ComputeHash(stream));
                }
                EventInfoBase<EventInfo_SaveStarted>.Subscribe(NewSave);
                try { EventInfoBase<EventInfo_LoadingSaveGameDataStarted>.Subscribe(NewLoad); }
                catch (Exception) { Release(); throw; }
            }

            private void NewSave(EventInfo_SaveStarted info) { stale=true; }
            private void NewLoad(EventInfo_LoadingSaveGameDataStarted info) { stale=true; }

            internal void Release()
            {
                stale=true;
                try { EventInfoBase<EventInfo_SaveStarted>.Unsubscribe(NewSave); } catch (Exception) { }
                try { EventInfoBase<EventInfo_LoadingSaveGameDataStarted>.Unsubscribe(NewLoad); } catch (Exception) { }
            }

            internal bool Matches(string stamp)
            {
                if (stale || epoch!=outfitEpoch || stamp!=digest || CurrentPath()!=file) return false;
                var current=new FileInfo(file);
                return current.Exists && current.Length==size && current.LastWriteTimeUtc==modified;
            }

            internal bool Current()
            {
                return !stale && epoch==outfitEpoch && order.SameOutfitSession() &&
                    SaveLoadManager.CanLoad() && !SaveLoadExecutor.IsSaving() && !SaveLoadExecutor.IsLoadingData();
            }

            internal FileStream VerifyForLoad()
            {
                if (!Current() || !Matches(digest)) return null;
                // Keep a read-only handle without write/delete sharing until the
                // game's synchronous PC loader returns. Recheck the native header
                // and hash under that handle, including a same-size replacement.
                var hold=UnifiedPreferences.OpenOrdinary(file);
                if (hold==null) return null;
                try
                {
                    if (Matches(CheckpointStamp(Name)) && Current()) return hold;
                }
                catch (Exception) { hold.Dispose(); throw; }
                hold.Dispose();
                return null;
            }
        }

        private sealed class RestoreJob
        {
            internal OutfitCheckpoint Point;
            internal Action<bool,string> Done;
            private bool success;
            private int starts, finishes;
            private void Started(EventInfo_LoadingSaveGameDataStarted info) { starts++; }
            private void Accepted(EventInfo_LoadingSaveGameDataComplete info)
            {
                finishes++;
                success=info!=null && info.Success;
            }

            internal bool RequestLoad()
            {
                EventInfoBase<EventInfo_LoadingSaveGameDataStarted>.Subscribe(Started);
                try
                {
                    EventInfoBase<EventInfo_LoadingSaveGameDataComplete>.Subscribe(Accepted);
                    try { SaveLoadExecutor.Load(Point.Name); }
                    finally { EventInfoBase<EventInfo_LoadingSaveGameDataComplete>.Unsubscribe(Accepted); }
                }
                finally { EventInfoBase<EventInfo_LoadingSaveGameDataStarted>.Unsubscribe(Started); }
                return starts==1 && finishes==1 && success;
            }
        }

        private static OutfitCheckpoint lastCheckpoint;
        private static RestoreJob restoreJob;

        private static void ForgetCheckpoint()
        {
            if (lastCheckpoint!=null) lastCheckpoint.Release();
            lastCheckpoint=null;
        }

        internal string RestoreLabel()
        {
            // The label runs at GUI frequency. File validation is deferred until
            // the player explicitly confirms the displayed checkpoint.
            var point=lastCheckpoint;
            return point!=null && restoreJob==null && outfitJob==null && !RewardPending &&
                OutfitHost() && point.Current() ? point.Name : null;
        }

        internal void RestoreAddition(string choice,Action<bool,string> done)
        {
            if (done==null) return;
            try
            {
                if (Hub.CastoffAdding && !String.IsNullOrEmpty(choice) && choice==RestoreLabel())
                {
                    restoreJob=new RestoreJob { Point=lastCheckpoint, Done=done };
                    return;
                }
            }
            catch (Exception) { }
            done(false,"The selected checkpoint is unavailable. No load requested.");
        }

        private static void CancelRestore()
        {
            var job=restoreJob;
            restoreJob=null;
            if (job!=null) try { job.Done(false,"Restore cancelled before loading."); } catch (Exception) { }
        }

        private void DispatchRestore()
        {
            var job=restoreJob;
            restoreJob=null;
            bool accepted=false;
            string message="The checkpoint or active game changed. No load requested.";
            try
            {
                if (Hub.CastoffAdding && OutfitHost() && !RewardPending && outfitJob==null &&
                    ReferenceEquals(lastCheckpoint,job.Point))
                {
                    using (var hold=job.Point.VerifyForLoad())
                    {
                        // Disarm before load events can reset the inventory. No
                        // automatic retries, including a missing notification.
                        ForgetCheckpoint();
                        if (hold!=null)
                        {
                            if (lastOutfits!=null) lastOutfits.RetireOutfits();
                            lastOutfits=null;
                            message="The native load request could not be confirmed. Check the game before continuing.";
                            accepted=job.RequestLoad();
                            if (accepted) message="Torment accepted "+job.Point.Name+". Wait for the scene transition.";
                        }
                    }
                }
            }
            catch (Exception) { ForgetCheckpoint(); }
            try { job.Done(accepted,message); } catch (Exception) { }
        }
    }
}
