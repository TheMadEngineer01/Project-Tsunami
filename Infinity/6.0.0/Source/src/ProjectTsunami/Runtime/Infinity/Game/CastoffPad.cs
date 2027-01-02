// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
namespace InfinityToolkit
{
    public static partial class Hub
    {
        // Hub.Draw polls XInput first. XInput indices are nonnegative, -1 is
        // unclaimed and -2..-9 identify the game's selected native controller.
        // The same shared release gate processes both paths, including hotplug.
        internal static bool CastoffPadNeeded
        {
            get { return FeatureActive && (pad<0 || padUnavailable) && IsFocused(); }
        }

        internal static void CastoffPad(int slot,float x,float y,bool previous,bool next,bool submit,bool cancel)
        {
            if (!CastoffPadNeeded) return;
            if (slot<1 || slot>8)
            {
                if (pad< -1) { chosen=null; ResetPad(); }
                return;
            }
            int mask=(x<-.6f ? 4 : x>.6f ? 8 : 0) | (y>.6f ? 1 : y<-.6f ? 2 : 0) |
                (previous ? 256 : 0) | (next ? 512 : 0) | (submit ? 4096 : 0) | (cancel ? 8192 : 0);
            PadSample(-slot-1,mask);
        }
    }
}
