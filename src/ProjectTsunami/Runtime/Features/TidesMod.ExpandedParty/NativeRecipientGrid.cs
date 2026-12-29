using System;
using System.Collections.Generic;
using inXile.UI.TTON;
using UnityEngine;
using UnityEngine.UI;

namespace TidesMod.ExpandedParty
{
    // Profile provenance: QA4 report056, MoveItemWindow/Content Container/
    // Character Button Container. Native button/drop/callback/navigation logic
    // stays in MoveItemWindow; this helper changes only its measured arrangement.
    internal static class NativeRecipientGrid
    {
        internal static void Prepare(MoveItemWindow owner, MaskedPCButton[] buttons, List<Action> restore)
        {
            if (owner == null || !NativeUi.IsRuntimeUi(owner) || restore == null)
                throw new InvalidOperationException("Recipient layout requires an owned runtime UI instance and rollback state.");
            if (buttons == null || buttons.Length < 5 || buttons.Length > 8)
                throw new InvalidOperationException("Recipient layout expects the prepared five-to-eight native button array.");
            RectTransform row = buttons[0] == null ? null : buttons[0].transform.parent as RectTransform;
            RectTransform content = row == null ? null : row.parent as RectTransform;
            if (row == null || row.name != "Character Button Container" || content == null
                || content.name != "Content Container" || content.parent != owner.transform)
                throw new InvalidOperationException("Recipient hierarchy differs from measured native profile.");

            HorizontalLayoutGroup original = row.GetComponent<HorizontalLayoutGroup>();
            ContentSizeFitter rowFit = row.GetComponent<ContentSizeFitter>();
            VerticalLayoutGroup contentLayout = content.GetComponent<VerticalLayoutGroup>();
            ContentSizeFitter contentFit = content.GetComponent<ContentSizeFitter>();
            LayoutElement contentSize = content.GetComponent<LayoutElement>();
            if (original == null || !original.enabled || original.spacing != 48f
                || original.childAlignment != TextAnchor.UpperCenter
                || original.childForceExpandWidth || original.childForceExpandHeight
                || !Edges(original.padding, 32, 24, 32, 24)
                || rowFit == null || !rowFit.enabled
                || rowFit.horizontalFit != ContentSizeFitter.FitMode.Unconstrained
                || rowFit.verticalFit != ContentSizeFitter.FitMode.PreferredSize
                || contentLayout == null || !contentLayout.enabled || contentLayout.spacing != 24f
                || contentLayout.childAlignment != TextAnchor.UpperCenter
                || contentLayout.childForceExpandWidth || contentLayout.childForceExpandHeight
                || !Edges(contentLayout.padding, 12, 12, 24, 0)
                || contentFit == null || !contentFit.enabled
                || contentFit.horizontalFit != ContentSizeFitter.FitMode.Unconstrained
                || contentFit.verticalFit != ContentSizeFitter.FitMode.PreferredSize
                || contentSize == null || !contentSize.enabled || Mathf.Abs(contentSize.minWidth - 1200f) > 0.1f)
                throw new InvalidOperationException("Recipient layout owners/settings differ from QA4 native profile.");
            if (row.GetComponent<NativeSlotGrid>() != null)
                throw new InvalidOperationException("Recipient grid was already attached outside the owned initialization state.");
            for (Transform ancestor = row; ancestor != null; ancestor = ancestor.parent)
            {
                if (ancestor.GetComponent<Mask>() != null || ancestor.GetComponent<RectMask2D>() != null)
                    throw new InvalidOperationException("Recipient layout has an unreviewed clipping ancestor.");
                if (ancestor == owner.transform) break;
            }

            GameObject[] units = new GameObject[buttons.Length];
            List<NativeRectState> originals = new List<NativeRectState>();
            originals.Add(new NativeRectState(row));
            HashSet<int> identities = new HashSet<int>();
            for (int i = 0; i < buttons.Length; i++)
            {
                MaskedPCButton button = buttons[i];
                RectTransform rect = button == null ? null : button.transform as RectTransform;
                LayoutElement cell = button == null ? null : button.GetComponent<LayoutElement>();
                if (rect == null || rect.parent != row || !identities.Add(button.gameObject.GetInstanceID())
                    || cell == null || !cell.enabled || cell.ignoreLayout
                    || Mathf.Abs(cell.minWidth - 160f) > 0.1f || Mathf.Abs(cell.minHeight - 160f) > 0.1f
                    || Mathf.Abs(cell.preferredWidth - 160f) > 0.1f || Mathf.Abs(cell.preferredHeight - 160f) > 0.1f)
                    throw new InvalidOperationException("Recipient unit does not match its distinct native 160x160 layout contract.");
                units[i] = button.gameObject;
                originals.Add(new NativeRectState(rect));
            }

            // Native VLG reserves1200 units; its12+12 horizontal inset leaves1176.
            // Native160-unit cells and48-unit gaps fit four columns, with a second
            // row when enough eligible recipients remain after owner/dead hiding.
            float width = contentSize.minWidth - contentLayout.padding.horizontal;
            float required = original.padding.horizontal + 4f * 160f + 3f * original.spacing;
            if (width < required) throw new InvalidOperationException("Measured recipient content cannot fit four native cells.");
            NativeSlotGrid grid = null;
            bool wasEnabled = original.enabled;
            bool restored = false;
            Action undo = delegate
            {
                if (restored) return;
                restored = true;
                if (grid != null) { grid.enabled = false; UnityEngine.Object.Destroy(grid); }
                foreach (NativeRectState state in originals) state.Restore(false);
                if (original != null) original.enabled = wasEnabled;
                if (row != null && !CanvasUpdateRegistry.IsRebuildingLayout()) LayoutRebuilder.MarkLayoutForRebuild(row);
            };
            restore.Add(undo);
            try
            {
                original.enabled = false;
                grid = row.gameObject.AddComponent<NativeSlotGrid>();
                grid.Bind(units, 160f, 160f, original.spacing, original.spacing,
                    new RectOffset(32, 24, 32, 24), 4, width);
                NativeUi.Info("UI_RECIPIENT_LAYOUT_PREPARED instance=" + owner.GetInstanceID()
                    + " nativeCell=160x160 gap=48 columns=4 contentWidth=" + width
                    + " activeRecipientsOnly=true nativeOwnerDeadEligibilityAndSlotCallbacksPreserved=true visualQualification=false");
            }
            catch { undo(); throw; }
        }

        private static bool Edges(RectOffset value, int left, int right, int top, int bottom)
        {
            return value != null && value.left == left && value.right == right
                && value.top == top && value.bottom == bottom;
        }
    }
}
