// NPC Minds - the coven's nights (Living World: Witches).
// The book names the covens of the region. Every so often one gathers by night, and the town's own people who
// are drawn to such things - herbalists, alchemists, the curious and solitary - go out to it in secret: it is
// practice at lore, and they remember it. A sharp neighbour may see one of them slip out, and that is how talk of
// witchcraft in town comes to rest on something that happened. Word of the gathering reaches the town as hearsay.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcCoven
    {
        const int Every = 9, Most = 3, NoticeChance = 35;

        /// <summary>The coven that gathers on this night, or "".</summary>
        public static string Gathers(string region, string town, int day)
        {
            List<string> covens = LivingWitches.Covens(region);
            if (covens.Count == 0 || (Hash(region) + day) % Every != 0)
                return "";
            return covens[(Hash(region) + day) / Every % covens.Count];
        }

        /// <summary>Those of the town who would go: by trade, or by a curious and solitary nature. Nothing is changed.</summary>
        public static List<NpcProfile> Goers(List<NpcProfile> folk, int day)
        {
            var list = folk.FindAll(p => p != null && SocietySim.CanAct(p) && !p.Protected && p.Occupation != "priest" && p.Occupation != "guard" && Drawn(p));
            // Reason: not the same few every time; the turn moves through those who are drawn.
            var go = new List<NpcProfile>();
            for (int i = 0; i < list.Count && go.Count < Most; i++)
                go.Add(list[(day / Every + i) % list.Count]);
            return go;
        }

        static bool Drawn(NpcProfile p)
        {
            if (p.Occupation == "herbalist" || p.Occupation == "alchemist")
                return true;
            LifeState l = NpcSimStore.Life(p);
            return l.Curiosity >= 70 && l.Sociability <= 35;
        }

        /// <summary>One town day (the night before it).</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || ts.CovenDay >= day)
                return;
            string coven = Gathers(t.Region, t.Town, day);
            if (coven.Length == 0)
                return;
            ts.CovenDay = day;
            NpcSimStore.MarkDirty();
            Night(t, folk, coven, day, new System.Random(Hash(t.Town + "|coven|" + day)));
        }

        internal static void Night(TownState t, List<NpcProfile> folk, string coven, int day, System.Random rng)
        {
            List<NpcProfile> go = Goers(folk, day);
            foreach (NpcProfile p in go)
            {
                NpcSkills.Did(p, "lore", "Coven lore", "a night with " + coven, NpcSkills.DayPoints, true);
                NpcProfileStore.AddMemory(p, "I went out by night to the gathering of " + coven + ". I told nobody.");
                if (rng.Next(100) >= NoticeChance)
                    continue;
                // Someone sharp who was awake saw them go.
                NpcProfile saw = Noticer(folk, go, rng);
                if (saw == null)
                    continue;
                NpcProfileStore.AddMemory(saw, "I saw " + p.Name + " slip out of town after dark, the night " + coven + " gathered.");
                SocietyDrama.AdjustBelief(saw, SocietyDrama.Witch, p.Name, 30, "witness");
            }
            // Word of the gathering itself reaches the town as hearsay.
            NpcProfile hears = folk.Find(p => p != null && SocietySim.CanAct(p) && !go.Contains(p) && (p.Occupation == "innkeeper" || p.Occupation == "merchant" || p.Occupation == "hunter"));
            if (hears != null)
                NpcProfileStore.AddMemory(hears, "I heard that " + coven + " gathered by night not far from here. I did not see it myself.");
            NpcWorldStore.AddEvent(t, "Word went round " + t.Town + " that " + coven + " gathered by night.");
            NpcWorldStore.AddNews(t.Region, t.Town, "They say " + coven + " gathered by night near " + t.Town + ".");
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H309", "coven night", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"coven\":" + NpcHandover.Q(coven) + ",\"went\":" + go.Count + "}");
            // #endregion
        }

        static NpcProfile Noticer(List<NpcProfile> folk, List<NpcProfile> go, System.Random rng)
        {
            var sharp = folk.FindAll(p => p != null && SocietySim.CanAct(p) && !go.Contains(p) && NpcSimStore.Life(p).Caution >= 55);
            return sharp.Count == 0 ? null : sharp[rng.Next(sharp.Count)];
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char ch in s ?? "")
                h = h * 31 + ch;
            return h & 0x7fffffff;
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (ts == null || folk == null || folk.Count == 0)
                return "no town";
            List<string> covens = LivingWitches.Covens(region);
            int today = NpcWorldStore.Today(), inDays = -1;
            string next = "";
            for (int i = 0; i <= Every && next.Length == 0; i++)
            {
                next = Gathers(region, town, today + i);
                inDays = i;
            }
            string who = "";
            foreach (NpcProfile p in Goers(folk, today + inDays))
                who += (who.Length > 0 ? ", " : "") + p.Name + " (" + p.Occupation + ")";
            return "ok=" + (covens.Count == 0 || next.Length > 0) + " covens of " + region + ": " + (covens.Count > 0 ? string.Join(", ", covens.ToArray()) : "none in the book") +
                   " | next gathering: " + (next.Length > 0 ? next + " in " + inDays + " days" : "none") + " | would go: " + (who.Length > 0 ? who : "nobody") + " | last night kept: day " + ts.CovenDay;
        }
    }
}