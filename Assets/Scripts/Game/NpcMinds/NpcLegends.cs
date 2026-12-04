// NPC Minds - the town and the history of the Bay (Living World: Legends).
// Out: the news a town sends down the road is also written into the history book, so the book holds what the
// town really lived. In: once a day one piece of the wider world's news that has reached the region is told to
// a townsperson who meets travellers; they remember it as hearsay and the town notes that word came.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcLegends
    {
        const int Recent = 60;
        static readonly string[] Listeners = { "innkeeper", "merchant", "shop owner", "cook", "guard" };

        /// <summary>A town's news goes into the history book as well.</summary>
        public static void Tell(string region, string town, string text)
        {
            if (string.IsNullOrEmpty(text) || !LivingLegends.Ready())
                return;
            string kind = Kind(text);
            LivingLegends.Record(kind, region, town, Sentence(town, text), kind == "murder" || kind == "slain" ? 5 : 3);
        }

        /// <summary>One town day: one piece of news from the wider world reaches someone here.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            NpcProfile who;
            bool tale;
            // Reason: fresh news comes when there is some; on a quiet road an old tale is told every third day.
            string line = Next(t, folk, day, day % 3 == 0, out who, out tale);
            if (line.Length == 0)
                return;
            // Reason: they were not there. It is kept as what was told, never as something seen.
            NpcProfileStore.AddMemory(who, (tale ? "An old tale told in these parts (I did not see it myself): " : "A traveller told me (I did not see it myself): ") + line);
            NpcWorldStore.AddEvent(t, tale ? "Word came round " + t.Town + " again of an old tale, told by " + who.Name + ": " + line
                                           : "Word came to " + t.Town + " by the road, told to " + who.Name + ": " + line);
            // #region agent log
            NpcHandover.Dbg("H301", "word from afar", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"who\":" + NpcHandover.Q(who.Name) + ",\"line\":" + NpcHandover.Q(line) + "}");
            // #endregion
        }

        /// <summary>The next piece of news this town has not yet heard, and who would hear it. Nothing is changed.</summary>
        static string Next(TownState t, List<NpcProfile> folk, int day, bool tales, out NpcProfile who, out bool tale)
        {
            who = null;
            tale = false;
            if (t == null || folk == null || !LivingLegends.Ready())
                return "";
            var able = folk.FindAll(p => p != null && SocietySim.CanAct(p) && p.Occupation != "child");
            var meet = able.FindAll(p => System.Array.IndexOf(Listeners, p.Occupation ?? "") >= 0);
            if (meet.Count == 0)
                meet = able;
            if (meet.Count == 0)
                return "";
            for (int pass = 0; pass < (tales ? 2 : 1); pass++)
            {
                foreach (string raw in pass == 0 ? LivingLegends.News(t.Region, 6, Recent) : LivingLegends.Lore(t.Region, 8))
                {
                    string line = NpcProfileStore.Clip((raw ?? "").Trim(), 220);
                    // Reason: the town's own news came back to it from the book; it needs no traveller to hear that.
                    if (line.Length == 0 || line.Contains(t.Town) || t.Journal.Exists(e => e.Contains(line)))
                        continue;
                    who = meet[day % meet.Count];
                    tale = pass == 1;
                    return line;
                }
            }
            return "";
        }

        static string Kind(string text)
        {
            string s = text.ToLowerInvariant();
            if (s.Contains("masterwork"))
                return "masterwork";
            if (s.Contains("murder") || s.Contains("killed") || s.Contains("slain") || s.Contains("stabbed"))
                return "murder";
            if (s.Contains("stole") || s.Contains("robbed") || s.Contains("theft") || s.Contains("thief"))
                return "theft";
            if (s.Contains(" kept ") || s.Contains("feast") || s.Contains("fair") || s.Contains("celebrat"))
                return "festival";
            if (s.Contains("rebuilt") || s.Contains("repaired"))
                return "rebuilt";
            if (s.Contains("elected") || s.Contains("council"))
                return "leader";
            if (s.Contains("rescued") || s.Contains("came home from"))
                return "rescued";
            if (s.Contains("died") || s.Contains("death"))
                return "died";
            return "deed";
        }

        // Reason: news is written for people of the region ("Day 12: The well was dug."). The book is read far away, so it names the town.
        static string Sentence(string town, string text)
        {
            string s = text.Trim();
            int colon = s.IndexOf(": ");
            if (s.StartsWith("Day ") && colon > 0 && colon < 12)
                s = s.Substring(colon + 2);
            return s.Contains(town) ? s : "In " + town + ": " + s;
        }

        /// <summary>The picture test: what the book holds, what this town would hear next, and one real piece of its news written in.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (t == null || folk == null || folk.Count == 0)
                return "no town";
            string[] news = LivingLegends.News(region, 6, Recent);
            string[] lore = LivingLegends.Lore(region, 3);
            NpcProfile who;
            bool tale;
            string next = Next(t, folk, NpcWorldStore.Today(), true, out who, out tale);
            // Reason: only something that is already in the town's record is written into the book by the test.
            string real = "";
            for (int i = t.Journal.Count - 1; i >= 0 && real.Length == 0; i--)
            {
                int bar = t.Journal[i].IndexOf('|');
                string e = bar >= 0 ? t.Journal[i].Substring(bar + 1) : t.Journal[i];
                if (e.Contains(town) && !e.StartsWith("Word came"))
                    real = e;
            }
            int id = real.Length > 0 ? LivingLegends.Record(Kind(real), region, town, Sentence(town, real), 3) : 0;
            bool ok = LivingLegends.Ready() && next.Length > 0 && who != null && (real.Length == 0 || id > 0);
            return "ok=" + ok + " news=" + news.Length + " lore=" + lore.Length + " | next (" + (tale ? "old tale" : "news") + ") for " + (who != null ? who.Name + " (" + who.Occupation + ")" : "nobody") + ": " + next +
                   " | old tale: " + (lore.Length > 0 ? lore[0] : "none") + " | written into the book #" + id + " (" + Kind(real) + "): " + real;
        }
    }
}