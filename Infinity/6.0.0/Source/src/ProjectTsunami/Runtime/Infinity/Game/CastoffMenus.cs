// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using InfinityToolkit;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        internal bool IsVisible { get { return visible; } }

        internal void BindMenus()
        {
            Hub.OpenTools=StartTools;
            Hub.CloseTools=CloseTools;
            Hub.ToolsVisible=delegate { return IsVisible; };
            Hub.InputBlocked=HubBlocked;
            Hub.MenuReady=ToolkitMenu;
        }

        private bool HubBlocked()
        {
            return visible || listening>=0 || BlockedByGame();
        }

        private void StartTools()
        {
            if (!Hub.Visible && !HubBlocked()) Open();
        }

        private bool CanLeaveTools()
        {
            return visible && !Hub.Visible && listening<0 && target==null && review==null &&
                editingProfile==null && !BlockedByGame();
        }

        private bool EmbeddedRewards
        {
            get { return visible && !Hub.Visible && Hub.FeatureActive && Hub.FeatureName=="Digital Rewards"; }
        }

        private void CloseTools()
        {
            if (!textFocused && CanLeaveTools()) Close();
        }

        private void LeaveEmbedded()
        {
            if (!Hub.FeatureActive) return;
            Hub.LeaveFeature();
            CastoffAwards.Clear();
            ResetCursor();
        }

        private void InfinityFeatures()
        {
            if (Hub.FeatureActive || !CanLeaveTools()) return;
            ResetCursor();
            Hub.ShowFeature("Overview");
        }

        private void DrawInfinityLink()
        {
            // Also reachable with the original action cursor and controller.
            Button("Infinity features",InfinityFeatures);
        }
    }
}
