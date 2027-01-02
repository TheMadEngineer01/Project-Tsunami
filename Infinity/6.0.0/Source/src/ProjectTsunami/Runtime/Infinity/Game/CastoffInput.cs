// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using InfinityToolkit;
using UnityEngine;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        // Some Torment input maps assign no secondary axes. Do not let both
        // input paths deliver a press, or take buttons from another controller.
        internal static int CastoffFallback(int slot)
        {
            if (padUnavailable || slot>4) return 0;
            try
            {
                InputState state;
                for (int i=slot>0 ? slot-1 : 0; i<(slot>0 ? slot : 4); ++i)
                    if (AccessPadState((uint)i,out state)==0)
                        return state.Buttons & (slot==0 ? 0x300F : 0xF);
            }
            catch (DllNotFoundException) { padUnavailable=true; }
            catch (EntryPointNotFoundException) { padUnavailable=true; }
            return 0;
        }
    }
}

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private float bodyHeight;
        private void ApplyNavigationInput(float stickY,float x,float y,int tabStep,bool confirm,bool cancel)
        {
            if (!NativeToolkit.HasGameFocus() || lastFeature!=null) { heldDirection=-1; return; }
            bool up=Input.GetKeyDown(KeyCode.UpArrow), down=Input.GetKeyDown(KeyCode.DownArrow);
            bool enter=Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (tabStep!=0)
            {
                if (!Editing) { CycleDesk(tabStep); FocusListing(); }
                heldDirection=-1;
                return;
            }
            if (up || down || enter)
            {
                listRow=-1;
                NavigateActions(up,down,enter);
                return;
            }
            int mask=(x<-.6f ? 4 : x>.6f ? 8 : 0) | (y>.6f ? 1 : y<-.6f ? 2 : 0);
            if (mask==0) mask=Hub.CastoffFallback(padSlot);
            if (mask==0) mask=stickY>.6f ? 1 : stickY<-.6f ? 2 : 0;
            NavigateCastoff(mask | (confirm ? 4096 : 0) | (cancel ? 8192 : 0),Time.realtimeSinceStartup);
        }

        private void FollowSelection()
        {
            if (selected<0 || selected>=actionOffsets.Count) return;
            Rect row=actionOffsets[selected];
            if (row.height>0)
                scroll.y=CastoffRailLayout.Reveal(scroll.y,row.y,row.height,bodyHeight>0 ? bodyHeight : ViewHeight());
        }
    }
}
