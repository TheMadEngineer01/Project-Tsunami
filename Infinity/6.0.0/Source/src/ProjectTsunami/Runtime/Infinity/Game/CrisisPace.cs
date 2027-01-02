// SPDX-License-Identifier: MPL-2.0
namespace ProjectTsunami.Runtime
{
    // Borrow only an unchanged normal-speed clock during a confirmed hostile activation.
    internal sealed class CrisisPace
    {
        internal int Percent=100;
        internal bool Active { get { return owner!=null; } }
        object owner, blocked;
        float baseline, applied;
        internal float Sample(object hostile,float clock,float normal,bool allowed)
        {
            if (owner!=null)
            {
                bool changed=clock!=applied;
                if (changed) blocked=owner;
                if (!changed && allowed && object.ReferenceEquals(owner,hostile) && baseline==normal &&
                    Percent>100 && Percent<=300 && applied==baseline*Percent/100f) return clock;
                owner=null;
                // The game, another mod or a pause already replaced our time scale.
                return changed ? clock : baseline;
            }
            if (!object.ReferenceEquals(hostile,blocked)) blocked=null;
            if (!allowed || hostile==null || blocked!=null || Percent<=100 || Percent>300 ||
                !(normal>0 && normal<=1.5f) || clock!=normal) return clock;
            owner=hostile;
            baseline=normal;
            applied=normal*Percent/100f;
            return applied;
        }
        internal float Release(float clock)
        {
            float restore=Active && clock==applied ? baseline : clock;
            owner=blocked=null;
            Percent=100;
            return restore;
        }
    }
}
