// SPDX-License-Identifier: MPL-2.0
using System;
using System.Globalization;

namespace ProjectTsunami.Runtime
{
    internal static class PartyPolicy17
    {
        internal static bool RecipientPage(int section)
        {
            return section==0 || section==1 || section==2 || section==20 || section==21 || section==22;
        }

        internal static string AfterSpend(int before,int next,int first)
        {
            string projected = next<before ? "Spend "+(before-next) : "Restore "+(next-before);
            projected += " · "+next+" left";
            if (first>=0)
                projected += " · First Effort costs "+first+
                    (next<first ? " (insufficient points)" : " · "+(next-first)+" left if used");
            return projected;
        }

        internal static string Growth(int m,int s,int i,int dm,int ds,int di)
        {
            return "Permanent maxima · Might "+m+" → "+checked(m+dm)+" · Speed "+s+" → "+checked(s+ds)
                +" · Intellect "+i+" → "+checked(i+di);
        }

        internal static string Blocked(bool eligible,bool free,bool boundary,int xp,int cost)
        {
            if (!eligible) return "Read only. Return to exploration with an active party member.";
            if (free) return "Pending free choice. Complete it in the game first.";
            if (boundary) return "Tier boundary. The game handles the next advancement.";
            if (xp<cost) return "Missing "+((long)cost-xp)+" XP · "+xp+" of "+cost;
            return "This choice is unavailable at this step.";
        }

        internal static string PlanName(string data,int slot)
        {
            var parts = (data??"").Replace("\r","").TrimEnd('\n').Split('\n');
            if (parts.Length<3 || parts[0]!=NarrativePolicy.Header) return "Unreadable plan "+slot;
            var step=parts[2].Split(':');
            return "Plan "+slot+" · "+parts[1]+" · "+(step.Length>1 ? step[1] : "?")+" · "+(parts.Length-2)+" steps";
        }

        internal static string PlanMismatch(string data,string id)
        {
            var parts=(data??"").Replace("\r","").Split('\n');
            if(parts.Length<3 || parts[0]!=NarrativePolicy.Header) return "Unknown plan format";
            if(parts[1]!=id) return "Requires "+parts[1]+" · current identity "+id;
            return "Purchased steps differ or the plan contains invalid or unsupported choices.";
        }

        internal static bool CapFits(int count,int highest,int cap)
        {
            return cap>=4 && cap<=8 && count>=0 && count<=cap && highest<cap;
        }

        internal static string Signed(int amount)
        {
            return amount.ToString("+0;-0;0",CultureInfo.InvariantCulture);
        }

        internal static int Press(int held,int prior,bool armed)
        {
            // A modifier pressed after a face button never activates a route.
            int down=held & ~prior;
            if (!armed || down!=held || down==0 || (down & (down-1))!=0) return -1;
            for (int i=0;i<4;i++) if ((1<<i)==down) return i;
            return -1;
        }
    }
}

namespace ProjectTsunami.Runtime
{
    internal sealed class Recovery17
    {
        private readonly long[] loss=new long[2], planned=new long[2], actual=new long[2];
        internal int Skipped;
        internal int Preview(bool hp,int start,int before,int maximum,int factor)
        {
            int i=hp?0:1;
            int returned=ExplorationPolicy.Restored(start,before,maximum,factor)-before;
            loss[i]+=Math.Max(0L,(long)start-before);
            planned[i]+=returned;
            return returned;
        }
        internal void Observe(bool hp,int delta) { actual[hp?0:1]+=delta; }
        internal string Summary(bool settled)
        {
            string result="";
            for(int i=0;i<2;i++) {
                result+=(i==0?"HP":" · pools")+" lost "+loss[i]+" · expected "+planned[i];
                if(settled)result+=" · observed "+actual[i]+(planned[i]==actual[i]?"":" (differs)");
            }
            return result+(Skipped==0?"":" · skipped "+Skipped);
        }
    }
}
