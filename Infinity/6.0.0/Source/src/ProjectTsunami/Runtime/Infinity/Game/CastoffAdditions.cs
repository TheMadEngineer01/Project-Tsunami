// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using InXile.SaveLoad;
using InfinityToolkit;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private sealed class OutfitJob
        {
            internal NativeToolkit Order;
            internal bool Undo, Saved;
            internal int Notices;
            internal Action<bool,string> Done;
            internal string Name;
            internal OutfitCheckpoint Point;
            internal float Start, CheckAt;

            private void SavedEvent(EventInfo_SaveFinished info)
            {
                Notices++;
                Saved=info!=null && info.success;
            }

            internal bool StartSave()
            {
                // PCGameSaverLoader saves synchronously. The header cache
                // refreshes asynchronously after the native completion event.
                Name="Infinity_"+Guid.NewGuid().ToString("N");
                if (SaveFileNameAndPathHelper.GetCompoundSaveExtension()!=".ttn" ||
                    !new FilenameValidator().IsFilenameValid(Name) || !SaveLoadManager.CanSave() ||
                    SaveLoadExecutor.IsSaving() || SaveLoadExecutor.IsLoadingData()) return false;
                var path=Path.Combine(SaveFileNameAndPathHelper.GetCompoundSaveFilePath(),Name+".ttn");
                using (var existing=UnifiedPreferences.OpenOrdinary(path)) if (existing!=null) return false;
                EventInfoBase<EventInfo_SaveFinished>.Subscribe(SavedEvent);
                try { SaveLoadExecutor.Save(Name); }
                finally { EventInfoBase<EventInfo_SaveFinished>.Unsubscribe(SavedEvent); }
                Start=Time.realtimeSinceStartup;
                if (!Saved || Notices!=1 || SaveLoadExecutor.IsSaving() || !File.Exists(path)) return false;
                Point=new OutfitCheckpoint(Order,Name);
                return true;
            }
        }

        private static OutfitJob outfitJob;
        private static NativeToolkit lastOutfits;
        private static int outfitEpoch;
        private bool OutfitHost()
        {
            return Hub.Project=="Tsunami" && (failed&1)==0 && (!visible || EmbeddedRewards);
        }

        internal AddState CheckAddition(string id)
        {
            if (!OutfitHost() || outfitJob!=null || restoreJob!=null) return new AddState { Block="Wait for a stable game and refresh." };
            try
            {
                string stamp=NativeToolkit.DirectoryStamp();
                var state=new NativeToolkit(Text).CheckOutfit(id);
                if (stamp==null || stamp!=NativeToolkit.DirectoryStamp())
                    return new AddState { Block="The party changed. Refresh inventory." };
                // No character names, save filenames or identifiers in the UI snapshot.
                using (var hash=SHA256.Create())
                    state.Context=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(outfitEpoch+"|"+stamp)));
                return state;
            }
            catch (Exception) { return new AddState { Block="Could not inspect this outfit safely." }; }
        }

        internal string UndoLabel()
        {
            // The shared list draws on every GUI event. Validate the full
            // inventory only on click, never scan the party at repaint rate.
            var prior=lastOutfits;
            if (outfitJob!=null || restoreJob!=null || prior==null || !OutfitHost() || !prior.HasOutfitWitness) return null;
            return prior.PieceCount==1?"Undo last outfit addition":"Undo last outfit batch ("+prior.PieceCount+")";
        }

        internal void AddRewards(string[] ids,bool extra,Action<bool,string> done)
        {
            RequestOutfits(ids,extra,false,done);
        }

        internal void UndoAddition(Action<bool,string> done)
        {
            RequestOutfits(null,false,true,done);
        }

        private void RequestOutfits(string[] ids,bool extra,bool undo,Action<bool,string> done)
        {
            if (done==null) return;
            string error=null;
            try
            {
                if (!OutfitHost() || !Hub.CastoffAdding || outfitJob!=null || restoreJob!=null || RewardPending)
                    error="The inventory action is unavailable. Refresh and try again.";
                else
                {
                    var order=undo?lastOutfits:new NativeToolkit(Text);
                    if (!undo) error=order.PlanOutfits(ids,extra);
                    if (error==null && (order==null || !order.OutfitsCurrent(undo)))
                        error="Inventory or ownership changed. Use the earlier checkpoint if needed.";
                    if (error==null)
                        outfitJob=new OutfitJob { Order=order, Undo=undo, Done=done };
                }
            }
            catch (Exception) { error="Could not validate the selection. No edit was started."; }
            if (error!=null) done(false,error);
        }

        private static void FinishOutfits(OutfitJob job,bool ok,string message)
        {
            if (job==null || !ReferenceEquals(outfitJob,job)) return;
            outfitJob=null;
            if (job.Point!=null && job.Point!=lastCheckpoint) job.Point.Release();
            var finish=job.Done;
            job.Done=null;
            try { finish(ok,message); } catch (Exception) { }
        }

        internal void TickAdditions()
        {
            if (restoreJob!=null) { DispatchRestore(); return; }
            var job=outfitJob;
            if (job==null) return;
            bool applying=false;
            try
            {
                if (!OutfitHost() || !Hub.CastoffAdding || RewardPending)
                { CancelPendingAddition(); return; }
                if (job.Name==null)
                {
                    if (!job.Order.OutfitsCurrent(job.Undo) || !job.StartSave())
                        FinishOutfits(job,false,"Could not create a verified checkpoint. Inventory unchanged.");
                    return;
                }
                float now=Time.realtimeSinceStartup;
                if (now-job.Start>30f || now<job.Start)
                { FinishOutfits(job,false,"Checkpoint verification timed out. Inventory unchanged."); return; }
                if (now<job.CheckAt) return;
                job.CheckAt=now+.2f;
                string digest=CheckpointStamp(job.Name);
                if (digest.Length==0) return;
                if (job.Point==null || !job.Point.Matches(digest))
                { FinishOutfits(job,false,"The checkpoint changed. No edit was applied."); return; }
                if (!ReferenceEquals(job,outfitJob) || !job.Order.OutfitsCurrent(job.Undo))
                { FinishOutfits(job,false,"The inventory or party changed. No edit was applied."); return; }
                ForgetCheckpoint();
                lastCheckpoint=job.Point;
                applying=true;
                string message;
                bool ok=job.Order.ApplyOutfits(job.Undo,job.Name,out message);
                if (ok || job.Undo)
                {
                    if (lastOutfits!=null) lastOutfits.RetireOutfits();
                    lastOutfits=ok && !job.Undo ? job.Order : null;
                }
                FinishOutfits(job,ok,message);
            }
            catch (Exception)
            {
                FinishOutfits(job,false,applying?"Inventory uncertain. Stop without saving and load checkpoint "+job.Name+".":
                    "Checkpoint or inventory verification failed. No inventory change requested.");
            }
        }

        internal void CancelPendingAddition()
        {
            CancelRestore();
            FinishOutfits(outfitJob,false,"Addition cancelled before inventory changes.");
        }

        internal static void StopAdditions()
        {
            unchecked { outfitEpoch++; }
            CancelRestore();
            ForgetCheckpoint();
            if (lastOutfits!=null) lastOutfits.RetireOutfits();
            lastOutfits=null;
            FinishOutfits(outfitJob,false,"Inventory context changed. Refresh before another addition.");
        }
    }
}
