// NPC Minds - F-news-heed / F-news-deed: regional warn-news makes listeners act by claim words.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class TownTalkNews
    {
        const int MaxHeed = 3;
        static readonly Regex WarWords = new Regex(@"\bwar\b|\bfamine\b|\bsiege\b|\bstarving\b", RegexOptions.IgnoreCase);
        static readonly Regex BanditWords = new Regex(@"\bbandits?\b|\braid|\bthieves\b|\borcs?\b", RegexOptions.IgnoreCase);

        /// <summary>SocietyDay: if news says a stranger warned folk, a few adults act on the claim (once per day).</summary>
        public static int HeedDay(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return 0;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null || Already(ts, day))
                return 0;
            string claim;
            if (!HasWarnNews(t.Region, t.Town, out claim))
                return 0;
            string deed = DeedForClaim(claim);
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Occupation == "child" || p.Status == "dead" || p.Status == "exiled")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l != null && NpcLessonChoice.StaysHome(l))
                    continue;
                // Reason: F-news-deed/truth - claim words pick the deed; fromNews keeps road provenance.
                string did = TownTalkAct.Do(p, deed, claim, true);
                if (did.Length == 0)
                    continue;
                n++;
                if (n >= MaxHeed)
                    break;
            }
            if (n > 0)
                NpcSimStore.Remember(ts, "newsheed", n + " folk heeded news of a stranger's warning", "");
            return n;
        }

        /// <summary>Map claim wording to the same deed kinds local believers use.</summary>
        public static string DeedForClaim(string claim)
        {
            string c = claim ?? "";
            string k = TownTalkAct.Kind(c);
            if (k == "stock") return "stock food";
            if (k == "hide") return "hide valuables";
            if (k == "watch") return "tell the watch";
            if (k == "family") return "warn family";
            if (WarWords.IsMatch(c)) return "stock food";
            if (BanditWords.IsMatch(c)) return "tell the watch";
            return "prepare";
        }

        static bool Already(TownSim ts, int day)
        {
            if (ts.History == null)
                return false;
            string prefix = day + "|newsheed|";
            for (int i = ts.History.Count - 1; i >= 0 && i >= ts.History.Count - 8; i--)
                if (ts.History[i] != null && ts.History[i].StartsWith(prefix))
                    return true;
            return false;
        }

        static bool HasWarnNews(string region, string town, out string claim)
        {
            claim = "trouble the stranger spoke of";
            List<string> news = NpcWorldStore.NewsFor(region, town, 10);
            if (news == null)
                return false;
            for (int i = 0; i < news.Count; i++)
            {
                string n = news[i];
                if (n == null)
                    continue;
                if (n.IndexOf("stranger warned") < 0 && n.IndexOf("Folk say a stranger") < 0)
                    continue;
                int q1 = n.IndexOf('"');
                int q2 = n.LastIndexOf('"');
                if (q1 >= 0 && q2 > q1)
                    claim = n.Substring(q1 + 1, q2 - q1 - 1);
                return true;
            }
            return false;
        }

        /// <summary>Force aged warn-news from another town so NewsFor/Arrived yields an act.</summary>
        public static int HealNewsHeed(string hereR, string hereT)
        {
            int n = 0, heeded = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                string src = OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                n++;
                // Reason: NewsFor skips same-town and blocks until road delay; age past MaxDays.
                int ago = Mathf.Max(NpcNewsTravel.Delay(ots.Region, src, ots.Town), 1);
                NpcWorldStore.AddNewsDay(ots.Region, src,
                    "Folk say a stranger warned them: \"bandits on the road\"", day - ago);
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("|newsheed|") >= 0);
                foreach (NpcProfile p in folk)
                {
                    if (p == null || p.Occupation == "child")
                        continue;
                    LifeState l = NpcSimStore.Life(p);
                    if (l != null && l.Lessons != null)
                        l.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                }
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int got = HeedDay(ot, folk, day);
                if (got > 0)
                {
                    heeded++;
                    if (sample.Length == 0)
                        sample = ots.Town + " from=" + src + " acted=" + got;
                }
            }
            if (heeded > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_heed_test.txt"),
                    "towns=" + n + " heeded=" + heeded + " sample=" + sample + " ok=" + (heeded > 0));
            }
            catch { }
            return heeded + HealNewsDeed(hereR, hereT);
        }

        /// <summary>F-news-deed: war claim news must stock food (not only prepare).</summary>
        public static int HealNewsDeed(string hereR, string hereT)
        {
            int n = 0, stocked = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                string src = OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled");
                if (p == null)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                n++;
                int ago = Mathf.Max(NpcNewsTravel.Delay(ots.Region, src, ots.Town), 1);
                NpcWorldStore.AddNewsDay(ots.Region, src,
                    "Folk say a stranger warned them: \"war is coming\"", day - ago);
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("|newsheed|") >= 0);
                foreach (NpcProfile cl in folk)
                {
                    LifeState ll = NpcSimStore.Life(cl);
                    if (ll != null && ll.Lessons != null)
                        ll.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                }
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                int food0 = l.Food;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int got = HeedDay(ot, folk, day);
                if (got > 0 && l.Food > food0)
                {
                    stocked++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " food=" + l.Food + " deed=" + DeedForClaim("war is coming");
                }
            }
            if (stocked > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_deed_test.txt"),
                    "towns=" + n + " stocked=" + stocked + " sample=" + sample + " ok=" + (stocked > 0));
            }
            catch { }
            return stocked + TownTalkNewsHeal.AfterDeed(hereR, hereT);
        }

        public static string OtherTown(string region, string notTown)
        {
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return "";
            foreach (TownSim t in NpcSimStore.State.Towns)
                if (t != null && t.Region == region && t.Town != notTown && !string.IsNullOrEmpty(t.Town))
                    return t.Town;
            return "";
        }
    }
}
