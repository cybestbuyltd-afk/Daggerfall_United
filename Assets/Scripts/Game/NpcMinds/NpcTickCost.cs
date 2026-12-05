// NPC Minds - measures what each per-frame system costs, for the "-perfshot" test only.
// Reason: the frame rate dropped and nobody knew which system was the heavy one. Off in normal play.
using System.Collections.Generic;
using System.Diagnostics;

namespace NpcMinds
{
    public static class NpcTickCost
    {
        public static bool On;

        static long[] total, worst;
        static string[] names;
        static int frames;

        /// <summary>Runs one system and adds the time it took.</summary>
        public static void Run(System.Action[] ticks, int i)
        {
            if (total == null || total.Length != ticks.Length)
            {
                total = new long[ticks.Length];
                worst = new long[ticks.Length];
                names = new string[ticks.Length];
                for (int k = 0; k < ticks.Length; k++)
                    names[k] = ticks[k].Method.DeclaringType.Name + "." + ticks[k].Method.Name;
            }
            if (i == 0)
                frames++;
            long start = Stopwatch.GetTimestamp();
            try
            {
                ticks[i]();
            }
            finally
            {
                long took = Stopwatch.GetTimestamp() - start;
                total[i] += took;
                if (took > worst[i])
                    worst[i] = took;
            }
        }

        public static void Clear()
        {
            total = null;
            frames = 0;
        }

        static double Ms(long stamp)
        {
            return stamp * 1000.0 / Stopwatch.Frequency;
        }

        /// <summary>"all=0.42ms/frame; NpcLooks.Tick 0.20 avg 31.0 worst; ..." for the heaviest systems.</summary>
        public static string Report(int show)
        {
            if (total == null || frames == 0)
                return "no frames measured";
            var order = new List<int>();
            long sum = 0;
            for (int i = 0; i < total.Length; i++)
            {
                order.Add(i);
                sum += total[i];
            }
            order.Sort((a, b) => total[b].CompareTo(total[a]));
            string text = "frames=" + frames + " all=" + (Ms(sum) / frames).ToString("0.000") + "ms/frame";
            for (int k = 0; k < order.Count && k < show; k++)
            {
                int i = order[k];
                text += "; " + names[i] + " " + (Ms(total[i]) / frames).ToString("0.000") + " avg " + Ms(worst[i]).ToString("0.0") + " worst";
            }
            order.Sort((a, b) => worst[b].CompareTo(worst[a]));
            text += " | longest single calls:";
            for (int k = 0; k < order.Count && k < 5; k++)
                text += " " + names[order[k]] + " " + Ms(worst[order[k]]).ToString("0.0") + "ms";
            return text;
        }
    }
}
