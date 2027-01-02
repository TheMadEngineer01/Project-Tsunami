// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;

namespace ProjectTsunami.Runtime
{
    // Search has a fixed button. The remaining game pages can scroll without
    // pushing Infinity features or the store footer out of the window.
    internal struct CastoffRailLayout
    {
        internal static readonly int[] Pages={
            -1,0,-3,1,25,26,3,5,2,-9,
            6,15,23,-8,-2,-4,-5,-6,4,7,8,9,10,11,12,13,14,16,17,18,19,20,21,22,24
        };
        internal readonly float Margin,SearchHeight,GameTop,GameHeight,RowHeight,FeatureTop,FeatureHeight;
        internal static float Reveal(float scroll,float top,float height,float view)
        {
            if (top<scroll || height>=view) return Math.Max(0,top);
            return Math.Max(scroll,top+height-view);
        }
        internal CastoffRailLayout(float width,float height,int font,float requested)
        {
            Margin=Math.Max(5f,Math.Min(12f,(width-135f)*.12f));
            SearchHeight=font+22;
            GameTop=SearchHeight+2*Margin;
            FeatureHeight=Math.Min(height-GameTop-90f,Math.Max(0,requested));
            FeatureTop=height-FeatureHeight;
            GameHeight=FeatureTop-GameTop-Margin;
            RowHeight=Math.Max(font+13f,Math.Min(font+22f,GameHeight/10f));
        }
    }
}
