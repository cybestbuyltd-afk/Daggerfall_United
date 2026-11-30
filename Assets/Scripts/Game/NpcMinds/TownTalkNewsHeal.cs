// NPC Minds - heal proofs for regional news room / watch / hide / family / truth.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class TownTalkNewsHeal
    {
        /// <summary>Chain after HealNewsDeed: room → watch → hide → family → truth.</summary>
        public static int AfterDeed(string hereR, string hereT)
        {
            return HealNewsRoom(hereR, hereT);
        }

        public static int HealNewsRoom(string hereR, string hereT)
        {
            int kept = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            TownSim dest = null, srcTs = null;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                string src = TownTalkNews.OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                dest = ots;
                foreach (TownSim s in NpcSimStore.State.Towns)
                    if (s != null && s.Region == ots.Region && s.Town == src)
                    { srcTs = s; break; }
                if (srcTs != null)
                    break;
            }
            if (dest == null || srcTs == null)
                return 0;
            int day = NpcWorldStore.Today();
            int ago = Mathf.Max(NpcNewsTravel.Delay(dest.Region, srcTs.Town, dest.Town), 1);
            string mark = "ROOMKEEP-" + day + "-" + dest.Town;
            for (int i = 0; i < 20; i++)
                NpcWorldStore.AddNewsDay(dest.Region, srcTs.Town, "pad before " + i, day - ago);
            NpcWorldStore.AddNewsDay(dest.Region, srcTs.Town,
                "Folk say a stranger warned them: \"" + mark + "\"", day - ago);
            // Reason: old NewsCap=30 dropped the marker once ~35 newer lines arrived; 120 keeps it.
            for (int i = 0; i < 35; i++)
                NpcWorldStore.AddNewsDay(dest.Region, srcTs.Town, "pad after " + i, day - ago);
            List<string> news = NpcWorldStore.NewsFor(dest.Region, dest.Town, 80);
            if (news != null)
                for (int i = 0; i < news.Count; i++)
                    if (news[i] != null && news[i].IndexOf(mark) >= 0)
                    {
                        kept = 1;
                        sample = dest.Town + " from=" + srcTs.Town + " cap=" + NpcWorldStore.NewsCap;
                        break;
                    }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_room_test.txt"),
                    "towns=1 kept=" + kept + " sample=" + sample + " ok=" + (kept > 0 && NpcWorldStore.NewsCap >= 100));
            }
            catch { }
            return kept + HealNewsWatch(hereR, hereT);
        }

        public static int HealNewsWatch(string hereR, string hereT)
        {
            int n = 0, told = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            NpcAlarm.Reset();
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                string src = TownTalkNews.OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                n++;
                int ago = Mathf.Max(NpcNewsTravel.Delay(ots.Region, src, ots.Town), 1);
                NpcWorldStore.AddNewsDay(ots.Region, src,
                    "Folk say a stranger warned them: \"bandits on the road\"", day - ago);
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("|newsheed|") >= 0);
                foreach (NpcProfile cl in folk)
                {
                    LifeState ll = NpcSimStore.Life(cl);
                    if (ll != null && ll.Lessons != null)
                        ll.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                }
                ots.GuardFund = 0;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int got = TownTalkNews.HeedDay(ot, folk, day);
                if (got > 0 && ots.GuardFund > 0 &&
                    TownTalkNews.DeedForClaim("bandits on the road") == "tell the watch")
                {
                    told++;
                    if (sample.Length == 0)
                        sample = ots.Town + " fund=" + ots.GuardFund;
                }
            }
            if (told > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_watch_test.txt"),
                    "towns=" + n + " told=" + told + " sample=" + sample + " ok=" + (told > 0));
            }
            catch { }
            return told + HealNewsHide(hereR, hereT);
        }

        public static int HealNewsHide(string hereR, string hereT)
        {
            int n = 0, hid = 0;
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
                string src = TownTalkNews.OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                if (folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && x.Gold >= 20) == null)
                    continue;
                n++;
                int ago = Mathf.Max(NpcNewsTravel.Delay(ots.Region, src, ots.Town), 1);
                NpcWorldStore.AddNewsDay(ots.Region, src,
                    "Folk say a stranger warned them: \"hide your valuables\"", day - ago);
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("|newsheed|") >= 0);
                foreach (NpcProfile cl in folk)
                {
                    if (cl == null || cl.Occupation == "child")
                        continue;
                    cl.Gold = Mathf.Max(cl.Gold, 20);
                    LifeState ll = NpcSimStore.Life(cl);
                    if (ll == null)
                        continue;
                    if (ll.Lessons != null)
                        ll.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                    ll.SaveTarget = 10;
                }
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int got = TownTalkNews.HeedDay(ot, folk, day);
                NpcProfile hidOne = folk.Find(x =>
                {
                    LifeState lx = NpcSimStore.Life(x);
                    return lx != null && lx.SaveTarget > 10;
                });
                if (got > 0 && hidOne != null &&
                    TownTalkNews.DeedForClaim("hide your valuables") == "hide valuables")
                {
                    hid++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + hidOne.Name + " save=" + NpcSimStore.Life(hidOne).SaveTarget;
                }
            }
            if (hid > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_hide_test.txt"),
                    "towns=" + n + " hid=" + hid + " sample=" + sample + " ok=" + (hid > 0));
            }
            catch { }
            return hid + HealNewsFamily(hereR, hereT);
        }

        public static int HealNewsFamily(string hereR, string hereT)
        {
            int n = 0, warned = 0;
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
                string src = TownTalkNews.OtherTown(ots.Region, ots.Town);
                if (src.Length == 0 || src == ots.Town)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    !string.IsNullOrEmpty(x.Spouse) && x.Status != "dead" && x.Status != "exiled");
                if (p == null)
                    continue;
                NpcProfile kin = folk.Find(x => x != null && x.Name == p.Spouse && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled");
                if (kin == null)
                    continue;
                n++;
                p.Status = "home";
                kin.Status = "home";
                int ago = Mathf.Max(NpcNewsTravel.Delay(ots.Region, src, ots.Town), 1);
                NpcWorldStore.AddNewsDay(ots.Region, src,
                    "Folk say a stranger warned them: \"warn your family\"", day - ago);
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("|newsheed|") >= 0);
                foreach (NpcProfile cl in folk)
                {
                    LifeState ll = NpcSimStore.Life(cl);
                    if (ll != null && ll.Lessons != null)
                        ll.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                }
                folk.Remove(p);
                folk.Insert(0, p);
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int got = TownTalkNews.HeedDay(ot, folk, day);
                LifeState lk = NpcSimStore.Life(kin);
                if (got > 0 && NpcLessonChoice.StaysHome(lk) &&
                    TownTalkNews.DeedForClaim("warn your family") == "warn family")
                {
                    warned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "->" + kin.Name;
                }
            }
            if (warned > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_family_test.txt"),
                    "towns=" + n + " warned=" + warned + " sample=" + sample + " ok=" + (warned > 0));
            }
            catch { }
            return warned + HealNewsTruth(hereR, hereT);
        }

        /// <summary>F-news-truth: fromNews watch memory cites another town, not local talk.</summary>
        public static int HealNewsTruth(string hereR, string hereT)
        {
            int n = 0, okN = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && x.Occupation != "guard");
                if (p == null)
                    continue;
                n++;
                // Reason: prior heals in this chord already told the watch; clear once per town.
                NpcAlarm.Reset();
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                // Reason: NpcMemory.Note skips when MemoryRecords still hold the same text.
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(r => r != null && r.Text != null && r.Text.IndexOf("city watch") >= 0);
                ots.GuardFund = 0;
                // Reason: prove Do(fromNews) provenance without NewsFor/Already noise after prior heals.
                string did = TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                bool memOk = p.Memories != null && p.Memories.Exists(m =>
                    m != null && m.IndexOf("city watch") >= 0 &&
                    m.IndexOf("another town") >= 0 &&
                    m.IndexOf("going around town") < 0 &&
                    m.IndexOf("promised the stranger") < 0);
                // Reason: GuardFund may already equal ExtraWatchDays from earlier heals; provenance is the memory.
                if (did.IndexOf("watch") >= 0 && memOk)
                {
                    okN++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " fund=" + ots.GuardFund;
                }
            }
            if (okN > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_truth_test.txt"),
                    "towns=" + n + " okN=" + okN + " sample=" + sample + " ok=" + (okN > 0));
            }
            catch { }
            return okN + HealWatchCaution(hereR, hereT);
        }

        /// <summary>F-watch-caution: news/belief watch tell raises Caution and StaysHome.</summary>
        public static int HealWatchCaution(string hereR, string hereT)
        {
            int n = 0, wary = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && x.Occupation != "guard");
                if (p == null)
                    continue;
                n++;
                NpcAlarm.Reset();
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(r => r != null && r.Text != null && r.Text.IndexOf("city watch") >= 0);
                l.Caution = 40;
                int c0 = l.Caution;
                string did = TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                bool ok = did.IndexOf("watch") >= 0 && l.Caution > c0 && NpcLessonChoice.StaysHome(l);
                if (ok)
                {
                    wary++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " caution=" + l.Caution;
                }
            }
            if (wary > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "watch_caution_test.txt"),
                    "towns=" + n + " wary=" + wary + " sample=" + sample + " ok=" + (wary > 0));
            }
            catch { }
            return wary + HealNewsWatchNeed(hereR, hereT);
        }

        /// <summary>F-news-watchneed: bandit ForNews plants WantsWatch so WatchBoost rises.</summary>
        public static int HealNewsWatchNeed(string hereR, string hereT)
        {
            int n = 0, need = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && x.Occupation != "guard" &&
                    SocietySim.CanAct(x));
                if (p == null)
                    continue;
                n++;
                NpcAlarm.Reset();
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                {
                    l.Lessons.RemoveAll(m => m != null &&
                        (m.IndexOf("needs more of the watch") >= 0 ||
                         m.IndexOf("willing to stand with it") >= 0 ||
                         m.IndexOf("keep close to home after dark") >= 0));
                }
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(r => r != null && r.Text != null && r.Text.IndexOf("city watch") >= 0);
                var just = new List<NpcProfile>();
                just.Add(p);
                int boost0 = NpcLessonChoice.WatchBoost(just);
                string did = TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                int boost1 = NpcLessonChoice.WatchBoost(just);
                bool ok = did.IndexOf("watch") >= 0 && NpcLessonChoice.WantsWatch(l) && boost1 > boost0;
                if (ok)
                {
                    need++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " boost=" + boost1;
                }
            }
            if (need > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "news_watchneed_test.txt"),
                    "towns=" + n + " need=" + need + " sample=" + sample + " ok=" + (need > 0));
            }
            catch { }
            return need + TownTalkAct.HealWarPrepare(hereR, hereT) +
                   NpcWorksNewsHeal.HealWorksNews(hereR, hereT) +
                   HealHideCaution(hereR, hereT);
        }

        /// <summary>F-hide-caution: fromNews hide raises Caution and StaysHome.</summary>
        public static int HealHideCaution(string hereR, string hereT)
        {
            int n = 0, wary = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && SocietySim.CanAct(x));
                if (p == null)
                    continue;
                n++;
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                l.Caution = 40;
                l.SaveTarget = 0;
                int c0 = l.Caution;
                string did = TownTalkAct.Do(p, "hide valuables", "thieves about", true);
                bool ok = did.IndexOf("hid") >= 0 && l.Caution > c0 && NpcLessonChoice.StaysHome(l);
                if (ok)
                {
                    wary++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " caution=" + l.Caution;
                }
            }
            if (wary > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hide_caution_test.txt"),
                    "towns=" + n + " wary=" + wary + " sample=" + sample + " ok=" + (wary > 0));
            }
            catch { }
            return wary;
        }
    }
}
