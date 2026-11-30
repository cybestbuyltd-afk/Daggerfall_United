// NPC Minds - T3.05: routine memories fade into a short weekly summary; lasting facts stay.
// Called on town days so profiles do not drown in "I decided to…" / "I set out…" lines.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcMemoryFade
    {
        const int RoutineMin = 3;

        /// <summary>Once a week: compress routine deed/trip lines into one summary per person.</summary>
        public static void Day(List<NpcProfile> folk, int day)
        {
            if (folk == null || day % 7 != 0)
                return;
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Memories == null || p.Memories.Count < RoutineMin + 2)
                    continue;
                if (FadeOne(p))
                    n++;
            }
            if (n > 0)
                NpcHandover.Dbg("H263", "memory fade", "{\"day\":" + day + ",\"folk\":" + n + "}");
        }

        /// <summary>H263: planted routine lines become one summary; lasting lines stay.</summary>
        public static string TestFade()
        {
            var p = new NpcProfile { Name = "FadeTest", Key = "fade|test" };
            p.Memories = new List<string>();
            p.Memories.Add("I decided to do something about it: warn the watch.");
            p.Memories.Add("I set out to sell my wares in Ashford.");
            p.Memories.Add("I left for the wilds with 2 meals.");
            p.Memories.Add("I saw it with my own eyes: a fight in the street.");
            bool faded = FadeOne(p);
            bool keptSaw = p.Memories.Exists(m => m != null && m.StartsWith("I saw it with my own eyes"));
            bool hasSum = p.Memories.Exists(m => m != null && m.StartsWith("Of late I kept"));
            bool ok = faded && keptSaw && hasSum && p.Memories.Count <= 3;
            NpcHandover.Dbg("H263", "memory fade test", "{\"faded\":" + NpcHandover.B(faded) +
                ",\"keptSaw\":" + NpcHandover.B(keptSaw) + ",\"hasSum\":" + NpcHandover.B(hasSum) +
                ",\"count\":" + p.Memories.Count + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "faded=" + faded + " keptSaw=" + keptSaw + " hasSum=" + hasSum + " ok=" + ok;
        }

        static bool FadeOne(NpcProfile p)
        {
            var routine = new List<string>();
            foreach (string m in p.Memories)
                if (IsRoutine(m))
                    routine.Add(m);
            if (routine.Count < RoutineMin)
                return false;
            foreach (string m in routine)
                p.Memories.Remove(m);
            string sum = "Of late I kept setting out on small deeds and trips - the details blur.";
            if (!p.Memories.Exists(x => x != null && x.StartsWith("Of late I kept")))
                p.Memories.Insert(0, sum);
            return true;
        }

        static bool IsRoutine(string m)
        {
            if (string.IsNullOrEmpty(m))
                return false;
            // Reason: lasting facts (gifts, marriages, eyewitness) never enter the fade list.
            if (m.StartsWith("I saw it with my own eyes") || m.StartsWith("I married ") ||
                m.Contains("really gave me") || m.StartsWith(NpcHandover.UsedPrefix))
                return false;
            return m.StartsWith("I decided to do something") || m.StartsWith("I set out to") ||
                   m.StartsWith("I left for ");
        }
    }
}
