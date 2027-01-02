// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using InfinityToolkit;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        // One ordered list, including Search and the visible Infinity rows.
        // Browsing never runs MoveTo/Query until the user actually enters a page.
        private static readonly int InfinityRow=1+CastoffRailLayout.Pages.Length;
        private int listRow=-1, heldDirection=-1;
        private float nextDirection;
        private string lastFeature;
        private int NativePage { get { return tab==6 ? section : -tab-1; } }
        private int FocusedPage
        {
            get
            {
                if (listRow<0) return NativePage;
                if (listRow==0) return -10;
                return listRow<InfinityRow ? CastoffRailLayout.Pages[listRow-1] : int.MinValue;
            }
        }
        private int FeatureRow
        {
            get { return listRow<InfinityRow || Hub.FeatureActive ? -1 :
                Math.Min(listRow-InfinityRow,Hub.FeatureCollapsed ? 0 : Hub.FeaturePages().Length-1); }
        }
        private bool Editing { get { return target!=null || review!=null || editingProfile!=null || listening>=0; } }

        private void FocusListing()
        {
            listRow=NativePage==-10 ? 0 : Math.Max(1,Array.IndexOf(CastoffRailLayout.Pages,NativePage)+1);
            useCursor=false;
            railReveal=true;
        }

        private void StartNavigation()
        {
            lastFeature=null;
            heldDirection=-1;
            FocusListing();
        }

        private void ReturnFromFeature()
        {
            heldDirection=-1; // Wait for a clean release after the shared input gate.
            if (lastFeature!=null && !Editing && !RewardPending)
            {
                listRow=InfinityRow+Math.Max(0,Array.IndexOf(Hub.FeaturePages(),lastFeature));
                if (Hub.FeatureCollapsed) listRow=InfinityRow;
                useCursor=false;
            }
            lastFeature=null;
        }

        private void EnterListing(bool confirm)
        {
            if (Editing || listRow<0) return;
            if (listRow>=InfinityRow)
            {
                if (!CanLeaveTools()) return;
                int row=FeatureRow;
                if (row==0 && confirm && Hub.FeatureCollapsed)
                {
                    Hub.FeatureCollapsed=false;
                    listRow=InfinityRow;
                    return;
                }
                ResetCursor();
                Hub.ShowFeature(Hub.FeaturePages()[row]);
                return;
            }
            int page=FocusedPage;
            if (page!=NativePage) MoveTo(page);
            ResetCursor();
            listRow=-1;
            selected=0;
            useCursor=true;
        }

        private int Direction(int mask,float now)
        {
            if (mask==0) { heldDirection=0; return 0; }
            if (heldDirection<0 || (mask & (mask-1))!=0) { heldDirection=-1; return 0; }
            if (mask==heldDirection)
            {
                if (mask>2 || now<nextDirection) return 0;
                nextDirection=now+.105f;
            }
            else
            {
                heldDirection=mask;
                nextDirection=now+.38f;
            }
            return mask;
        }

        // Values follow the XInput button mask. Right only enters a page.
        // A separate Confirm press is required to invoke a body action.
        private void NavigateCastoff(int buttons,float now)
        {
            int key=Direction(buttons,now);
            if (key==0) return;
            if (Editing) listRow=-1;
            if (key==4 || key==8192)
            {
                if (listRow<0 && !Editing) FocusListing();
                else if (key==8192 && !Editing) Close();
                return;
            }
            if (key==8 || key==4096)
            {
                if (listRow>=0) EnterListing(key==4096);
                else if (key==4096) NavigateActions(false,false,true);
                return;
            }
            if (key!=1 && key!=2) return;
            if (listRow<0) { NavigateActions(key==1,key==2,false); return; }
            int last=InfinityRow+(Hub.FeatureCollapsed ? 0 : Hub.FeaturePages().Length-1);
            listRow=Math.Max(0,Math.Min(last,Math.Min(listRow,last)+(key==1 ? -1 : 1)));
            railReveal=true;
        }
    }
}
