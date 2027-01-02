// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.IO;
using System.Text;

namespace ProjectTsunami.Runtime
{
    // Catalog identities follow the retail matrix, not class names in the UI.
    internal sealed class BackerPolicy
    {
        internal readonly string Audit, Id, ReceiptFlag;
        internal readonly int NameKey;
        private BackerPolicy(string audit, string slot, int key, string flag)
        {
            Audit = audit;
            Id = "ITM_BODY_Clothing_"+slot+"_Bonus_Outfit";
            NameKey = key;
            ReceiptFlag = "hasReceived"+flag;
        }
        internal static readonly BackerPolicy[] Outfits = {
            new BackerPolicy("TSU-002","Glaive",1347,"MindforgedPlating"),
            new BackerPolicy("TSU-003","Jack",1349,"WitchcraftedHarness"),
            new BackerPolicy("TSU-004","Nano",1351,"WillwovenRegalia")
        };

        internal static BackerPolicy Find(string audit)
        {
            foreach (var recipe in Outfits)
                if (recipe.Audit == audit) return recipe;
            return null;
        }

        internal bool Exact(string id, int label, string managerSlot, bool conflict)
        {
            return !conflict && Id == id && Id == managerSlot && NameKey == label;
        }

        internal static bool Permit(bool hasAccess, bool previouslyReceived, bool occupiedElsewhere, bool blocked,
            int count, bool claimExists, bool sameInstance, bool undo)
        {
            if (!hasAccess || !previouslyReceived || occupiedElsewhere || blocked) return false;
            return undo ? claimExists && sameInstance && count == 1 : !claimExists && !sameInstance && count == 0;
        }

        // Place a claim before touching inventory. A crash must never trigger a retry.
        // No save paths, character names, account IDs, platform records or save edits.
        internal string ClaimName(Guid campaign)
        {
            if (campaign == Guid.Empty) throw new InvalidDataException("Unknown save lineage.");
            return campaign.ToString("N")+"-"+Audit+".claim";
        }

        internal void Claim(string path)
        {
            byte[] header = Encoding.ASCII.GetBytes("Infinity 6.0.0 "+Audit+"\n");
            using (FileStream f = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                f.Write(header,0,header.Length);
        }
    }
}
