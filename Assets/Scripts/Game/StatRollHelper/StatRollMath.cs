// Reason: core port of Stat Roll Helper — roll maths / fast auto-roller (was a dfmod).
using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;

namespace DaggerfallWorkshop.Game.StatRollHelper
{
    public static class StatRollMath
    {
        public const int MaxBonusPerAttribute = 10;
        public const int MinPool = 6;
        public const int MaxPool = 14;
        public const int MaxExtra = DaggerfallStats.Count * MaxBonusPerAttribute + MaxPool;

        static double[] tail;

        public static int SumPermanent(DaggerfallStats s)
        {
            if (s == null)
                return 0;
            int sum = 0;
            for (int i = 0; i < DaggerfallStats.Count; i++)
                sum += s.GetPermanentStatValue(i);
            return sum;
        }

        public static int ClassBaseSum(DFCareer career)
        {
            return career != null ? SumPermanent(CharacterDocument.GetClassBaseStats(career)) : 0;
        }

        public static double ChanceAtLeast(int extra)
        {
            if (tail == null)
                tail = BuildTail();
            if (extra <= 0)
                return 1.0;
            if (extra > MaxExtra)
                return 0.0;
            return tail[extra];
        }

        static double[] BuildTail()
        {
            double[] dist = { 1.0 };
            for (int i = 0; i < DaggerfallStats.Count; i++)
                dist = AddUniform(dist, 0, MaxBonusPerAttribute);
            dist = AddUniform(dist, MinPool, MaxPool);

            var result = new double[dist.Length + 1];
            for (int k = dist.Length - 1; k >= 0; k--)
                result[k] = result[k + 1] + dist[k];
            return result;
        }

        static double[] AddUniform(double[] dist, int min, int max)
        {
            double p = 1.0 / (max - min + 1);
            var next = new double[dist.Length + max];
            for (int a = 0; a < dist.Length; a++)
                for (int r = min; r <= max; r++)
                    next[a + r] += dist[a] * p;
            return next;
        }

        public static string FormatOdds(double chance)
        {
            if (chance <= 0)
                return "impossible";
            return "1 in " + FormatCount(Math.Max(1L, (long)Math.Round(1.0 / chance)));
        }

        public static string FormatCount(long n)
        {
            if (n >= 1000000000L)
                return (n / 1e9).ToString("0.0") + "B";
            if (n >= 1000000L)
                return (n / 1e6).ToString("0.0") + "M";
            if (n >= 10000L)
                return (n / 1e3).ToString("0") + "K";
            return n.ToString();
        }
    }

    public class FastStatRoller
    {
        public readonly int[] Bonus = new int[DaggerfallStats.Count];
        public int Pool;
        public int Extra;
        public long Attempts;

        ulong state;

        public FastStatRoller()
        {
            state = (ulong)DateTime.Now.Ticks ^ ((ulong)(uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue) << 32);
            if (state == 0)
                state = 0x9E3779B97F4A7C15UL;
        }

        public bool RollUntil(int need, float budgetSeconds)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            long budgetTicks = (long)(budgetSeconds * System.Diagnostics.Stopwatch.Frequency);
            while (true)
            {
                for (int i = 0; i < 4096; i++)
                {
                    Attempts++;
                    if (TryOnce(need))
                        return true;
                }
                if (watch.ElapsedTicks >= budgetTicks)
                    return false;
            }
        }

        bool TryOnce(int need)
        {
            int total = 0;
            int stillPossible = StatRollMath.MaxExtra;
            for (int i = 0; i < Bonus.Length; i++)
            {
                int r = Next(StatRollMath.MaxBonusPerAttribute + 1);
                Bonus[i] = r;
                total += r;
                stillPossible -= StatRollMath.MaxBonusPerAttribute;
                if (total + stillPossible < need)
                    return false;
            }
            Pool = StatRollMath.MinPool + Next(StatRollMath.MaxPool - StatRollMath.MinPool + 1);
            Extra = total + Pool;
            return Extra >= need;
        }

        int Next(int range)
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            return (int)(((state >> 32) * (ulong)range) >> 32);
        }
    }
}
