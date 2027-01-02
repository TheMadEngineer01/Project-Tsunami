// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;

namespace ProjectTsunami.Runtime
{
    // Unit-independent policies shared by the game adapter and isolated regression checks.
    internal static class ExplorationPolicy
    {
        internal static bool Supported(int value, int minimum, int maximum)
        {
            return value >= minimum && value <= maximum;
        }

        internal static int Scale(int value, int percent, int maximum, bool zeroAllowed)
        {
            if (value <= 0 || value > maximum || percent == 100 || !Supported(percent, 0, 400)) return value;
            if (percent == 0 && zeroAllowed) return 0;
            return (int)Math.Min((long)maximum, Math.Max(1L, ((long)value * percent + 50L) / 100L));
        }

        // Exponential filter independent of framerate. Each update emits a fraction
        // and carries only the remainder. Pause, handoff and reversal drop residuals.
        internal static float Blend(int milliseconds, float seconds)
        {
            if (milliseconds < 1 || milliseconds > 200 || seconds <= 0 || seconds > .2f) return 1;
            return (float)(1.0 - Math.Exp(-1000 * seconds / milliseconds));
        }

        internal static int GaitFactor(bool stealth, bool walk, int walking, int running, int hidden)
        {
            int slider = stealth && hidden != 100 ? hidden : (walk ? walking : running);
            return Supported(slider, 50, 175) ? slider : 100;
        }

        internal static int Restored(int start, int current, int maximum, int percent)
        {
            if (current < 0 || start <= current || start > maximum || !Supported(percent, 1, 100)) return current;
            return Math.Min(start, current + Scale(start - current, percent, start, false));
        }

        internal static int EffectiveCanvas(int request, int width, int height)
        {
            if (!Supported(width,640,16384) || !Supported(height,360,16384)) return 100;
            if (request == 0) return width < 1360 || height < 800 ? 105 : height >= 2000 ? 110 : 100;
            return Supported(request, 85, 115) ? request : 100;
        }

        internal static int AttackScale(int pair, int guard, int incoming, int outgoing)
        {
            if (pair == -1 && guard == 1) return 0;
            int rate = pair == 1 ? outgoing : pair == -1 ? incoming : 100;
            return Supported(rate, 25, 300) ? rate : 100;
        }

        internal static bool ValidSample(float u, float v)
        {
            return u >= 0 && u <= 1 && v >= 0 && v <= 1;
        }

        internal static bool ValidPosition(float vertical, float direct, float route, bool keys)
        {
            return Math.Abs(vertical) <= (keys ? .85f : 1.5f) && direct >= .15f
                && direct <= (keys ? 4f : 120f) && route >= .1f && route <= (keys ? direct + .8f : direct * 2.5f + 2f);
        }

        internal sealed class Timing
        {
            private readonly int[] ticks = new int[128];
            private int write, count, first;

            internal void Record(float seconds)
            {
                if (!(seconds >= 0 && seconds <= 60)) return;
                int value = (int)Math.Round(seconds * 1000);
                if (count == 0) first = value;
                ticks[write++ & 127] = value;
                if (count < ticks.Length) ++count;
            }

            internal string Summary()
            {
                if (count == 0) return "0";
                int[] data = new int[count];
                Array.Copy(ticks,data,count);
                Array.Sort(data);
                return count + " / " + first + " / " + ((data[(count-1)/2] + data[count/2]) * .5).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)
                    + " / " + data[(count*95+99)/100 - 1] + " / " + data[count-1];
            }
        }
    }
}
