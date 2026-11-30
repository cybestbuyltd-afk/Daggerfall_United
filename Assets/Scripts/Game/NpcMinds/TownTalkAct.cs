// NPC Minds - F-claim-act: town-talk believers really stock food, warn kin, hide savings, tell the watch.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
namespace NpcMinds
{
    public static class TownTalkAct
    {
        static readonly Regex StockWords = new Regex(@"\bstock|\bgrain|\bfood|\bmeal|\bprovisions?\b", RegexOptions.IgnoreCase);
        static readonly Regex HideWords = new Regex(@"\bhide|\bvaluables?|\bsavings?|\bstash\b", RegexOptions.IgnoreCase);
        static readonly Regex FamilyWords = new Regex(@"\bfamily|\bkin|\bhousehold|\bspouse|\bchildren\b", RegexOptions.IgnoreCase);
        static readonly Regex WatchWords = new Regex(@"\bwatch|\bguards?|\bcaptain\b", RegexOptions.IgnoreCase);
        static readonly Regex LaughWords = new Regex(@"\blaugh|\bnonsense|\bscoff|\bjoke\b", RegexOptions.IgnoreCase);
        static readonly Regex PrepWords = new Regex(@"\bprepare|\bready|\bwary|\bcareful\b", RegexOptions.IgnoreCase);
        static readonly Regex WarnWords = new Regex(@"\bwarn", RegexOptions.IgnoreCase);

        /// <summary>Carry out a believer's deed from their action words (or a default prepare). Empty = nothing done.</summary>
        public static string Do(NpcProfile o, string action, string claim)
        {
            return Do(o, action, claim, false);
        }

        /// <summary>F-news-truth: fromNews uses road-word provenance, not a local stranger claim.</summary>
        public static string Do(NpcProfile o, string action, string claim, bool fromNews)
        {
            if (o == null)
                return "";
            string kind = Kind(action);
            string reason = fromNews ? "word reached them from another town" : "they believed the stranger's claim";
            if (kind == "laugh")
            {
                NpcFeelings.Feel(o, 4, 0, -6, 0, 0, "laughed off the stranger's claim");
                NpcEconomy.Doing(NpcSimStore.Life(o), "laughing it off", "they did not believe the stranger");
                return "laughed the claim off";
            }
            if (kind == "stock")
            {
                if (!NpcEconomy.TryStockFood(o))
                    return "";
                LifeState ls = NpcSimStore.Life(o);
                NpcEconomy.Doing(ls, "stocking food", reason);
                // Reason: F-war-prepare / F-claim-prepare - stock against war teaches WantsGuard.
                if (ls != null && !NpcLessonChoice.WantsGuard(ls))
                    NpcSimStore.Lesson(ls, fromNews ? "Word of war reached us - go better prepared next time."
                        : "I believed war was coming - go better prepared next time.");
                // Reason: F-war-granary - town history of famine word tips GranaryScore.
                TownSim tStock = NpcSimStore.Town(o.Region, o.Town);
                if (fromNews && tStock != null)
                    NpcSimStore.Remember(tStock, "stock", o.Name + " stocked food after word of famine from another town.", o.Name);
                return "stocked food at home against trouble";
            }
            if (kind == "hide")
            {
                LifeState l = NpcSimStore.Life(o);
                if (l == null)
                    return "";
                // Reason: SaveTarget reserves coin in the budget; no separate stash field exists.
                int want = Mathf.Max(l.SaveTarget, Mathf.Min(o.Gold, Mathf.Max(25, o.Gold / 2)));
                if (want <= l.SaveTarget && o.Gold < 10)
                    return "";
                l.SaveTarget = want;
                NpcSimStore.Lesson(l, fromNews
                    ? "I hid my savings after word from another town."
                    : "I hid my savings after the stranger's claim.");
                NpcEconomy.Doing(l, "hiding valuables", reason);
                NpcPlanReach.HeedWarning(o, reason); // Reason: F-hide-caution.
                return "hid my savings";
            }
            if (kind == "watch")
            {
                string about = string.IsNullOrEmpty(claim) ? "the trouble the stranger spoke of" : claim;
                // Reason: F-claim-watch / F-news-truth - ForPlan invents promises; news must not invent local talk.
                if (fromNews)
                    NpcAlarm.ForNews(o, about);
                else
                    NpcAlarm.ForBelief(o, about);
                return "told the watch about the claim";
            }
            if (kind == "family")
            {
                int warned = WarnKin(o, claim);
                NpcPlanReach.HeedWarning(o, fromNews ? "word from another town" : "believed the stranger's claim");
                NpcEconomy.Doing(NpcSimStore.Life(o), "warning family", reason);
                return warned > 0 ? "warned my family to keep close after dark" : "kept close to home and meant to warn kin";
            }
            // prepare (default for believers with no clear action)
            NpcPlanReach.HeedWarning(o, fromNews ? "word from another town" : "believed the stranger's claim");
            NpcEconomy.Doing(NpcSimStore.Life(o), "preparing for trouble", reason);
            return "prepared to stay close after dark";
        }

        /// <summary>Pick a deed kind from free text; empty action → prepare.</summary>
        public static string Kind(string action)
        {
            string a = action ?? "";
            if (LaughWords.IsMatch(a))
                return "laugh";
            if (HideWords.IsMatch(a))
                return "hide";
            if (StockWords.IsMatch(a))
                return "stock";
            if (WatchWords.IsMatch(a) && (WarnWords.IsMatch(a) || a.IndexOf("tell") >= 0 || a.Length < 40))
                return "watch";
            if (FamilyWords.IsMatch(a) || (WarnWords.IsMatch(a) && FamilyWords.IsMatch(a)))
                return "family";
            if (WarnWords.IsMatch(a) && WatchWords.IsMatch(a))
                return "watch";
            if (WarnWords.IsMatch(a))
                return "family";
            if (PrepWords.IsMatch(a) || a.Trim().Length == 0)
                return "prepare";
            return "prepare";
        }

        static int WarnKin(NpcProfile o, string claim)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(o.Region, o.Town);
            if (folk == null)
                return 0;
            int n = 0;
            string why = o.Name + " warned me about the stranger's claim";
            foreach (NpcProfile k in folk)
            {
                if (k == null || k == o || !NpcFamily.IsKin(o, k) || !SocietySim.CanAct(k))
                    continue;
                NpcPlanReach.HeedWarning(k, why);
                n++;
            }
            return n;
        }

        /// <summary>Force remote adults through stock + prepare; prove Food and StaysHome change.</summary>
        public static int HealClaimAct(string hereR, string hereT)
        {
            int n = 0, acted = 0;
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
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                int food0 = l.Food;
                string stocked = Do(p, "stock food", "war is coming");
                string prepared = Do(p, "prepare", "war is coming");
                bool ok = l.Food > food0 && stocked.IndexOf("stock") >= 0 &&
                          NpcLessonChoice.StaysHome(l) && prepared.IndexOf("prepared") >= 0;
                if (ok)
                {
                    acted++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " food=" + l.Food + " " + prepared;
                }
            }
            if (acted > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "claim_act_test.txt"),
                    "towns=" + n + " acted=" + acted + " sample=" + sample + " ok=" + (acted > 0));
            }
            catch { }
            return acted + HealClaimHide(hereR, hereT) + HealClaimFamily(hereR, hereT) +
                   HealClaimWatch(hereR, hereT);
        }

        /// <summary>F-claim-family: warn family HeedWarnings kin under the same roof/town.</summary>
        public static int HealClaimFamily(string hereR, string hereT)
        {
            int n = 0, warned = 0;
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
                // Reason: remotes are often Status=moved; CanAct would skip every married pair.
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
                LifeState lk = NpcSimStore.Life(kin);
                if (lk != null && lk.Lessons != null)
                    lk.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                string did = Do(p, "warn family", "bandits on the road");
                if (did.IndexOf("warn") >= 0 && NpcLessonChoice.StaysHome(lk))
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
                File.WriteAllText(Path.Combine(dir, "claim_family_test.txt"),
                    "towns=" + n + " warned=" + warned + " sample=" + sample + " ok=" + (warned > 0));
            }
            catch { }
            return warned;
        }

        /// <summary>F-claim-hide: hide valuables raises SaveTarget (budget reserve).</summary>
        public static int HealClaimHide(string hereR, string hereT)
        {
            int n = 0, hid = 0;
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
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" &&
                    x.Gold >= 20);
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                l.SaveTarget = 10;
                int before = l.SaveTarget;
                string did = Do(p, "hide valuables", "war is coming");
                if (did.IndexOf("hid") >= 0 && l.SaveTarget > before)
                {
                    hid++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " save=" + l.SaveTarget;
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
                File.WriteAllText(Path.Combine(dir, "claim_hide_test.txt"),
                    "towns=" + n + " hid=" + hid + " sample=" + sample + " ok=" + (hid > 0));
            }
            catch { }
            return hid;
        }

        /// <summary>F-claim-watch: belief tell raises GuardFund; memory must not invent a stranger promise.</summary>
        public static int HealClaimWatch(string hereR, string hereT)
        {
            int n = 0, told = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            NpcAlarm.Reset();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" &&
                    x.Occupation != "guard");
                if (p == null)
                    continue;
                n++;
                int fund0 = ots.GuardFund;
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                string did = Do(p, "tell the watch", "bandits on the road");
                bool memOk = p.Memories != null && p.Memories.Exists(m =>
                    m != null && m.IndexOf("city watch") >= 0 && m.IndexOf("promised the stranger") < 0 &&
                    m.IndexOf("believed") >= 0);
                if (did.IndexOf("watch") >= 0 && ots.GuardFund > fund0 && memOk)
                {
                    told++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " fund=" + ots.GuardFund;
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
                File.WriteAllText(Path.Combine(dir, "claim_watch_test.txt"),
                    "towns=" + n + " told=" + told + " sample=" + sample + " ok=" + (told > 0));
            }
            catch { }
            return told + HealClaimLaugh(hereR, hereT);
        }

        /// <summary>F-claim-laugh: scoffers Feel + Doing when they laugh the claim off.</summary>
        public static int HealClaimLaugh(string hereR, string hereT)
        {
            int n = 0, laughed = 0;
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
                    x.Status != "dead" && x.Status != "exiled");
                if (p == null)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                n++;
                string did = Do(p, "laugh it off", "war is coming");
                bool doing = l.Doing != null && l.Doing.IndexOf("laughing") >= 0;
                if (did.IndexOf("laugh") >= 0 && doing)
                {
                    laughed++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name;
                }
            }
            if (laughed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "claim_laugh_test.txt"),
                    "towns=" + n + " laughed=" + laughed + " sample=" + sample + " ok=" + (laughed > 0));
            }
            catch { }
            return laughed;
        }
        /// <summary>F-war-prepare: fromNews stock plants WantsGuard.</summary>
        public static int HealWarPrepare(string hereR, string hereT)
        {
            int n = 0, ready = 0;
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
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null &&
                        (m.IndexOf("better prepared") >= 0 || m.IndexOf("prepare better") >= 0 ||
                         m.IndexOf("Word of war") >= 0 || m.IndexOf("robbed") >= 0 ||
                         m.IndexOf("nearly killed me") >= 0 || m.IndexOf("cost me") >= 0));
                // Reason: earlier chord heals already stocked; TryStockFood needs room to rise.
                l.Food = 0;
                int food0 = l.Food;
                string did = Do(p, "stock food", "war is coming", true);
                bool ok = did.IndexOf("stock") >= 0 && l.Food > food0 && NpcLessonChoice.WantsGuard(l);
                if (ok)
                {
                    ready++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " food=" + l.Food;
                }
            }
            if (ready > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "war_prepare_test.txt"),
                    "towns=" + n + " ready=" + ready + " sample=" + sample + " ok=" + (ready > 0));
            }
            catch { }
            return ready + HealClaimPrepare(hereR, hereT);
        }

        /// <summary>F-claim-prepare: local belief stock also plants WantsGuard.</summary>
        public static int HealClaimPrepare(string hereR, string hereT)
        {
            int n = 0, ready = 0;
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
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null &&
                        (m.IndexOf("better prepared") >= 0 || m.IndexOf("prepare better") >= 0 ||
                         m.IndexOf("Word of war") >= 0 || m.IndexOf("believed war") >= 0 ||
                         m.IndexOf("robbed") >= 0 || m.IndexOf("nearly killed me") >= 0 ||
                         m.IndexOf("cost me") >= 0));
                l.Food = 0;
                int food0 = l.Food;
                string did = Do(p, "stock food", "war is coming", false);
                bool ok = did.IndexOf("stock") >= 0 && l.Food > food0 && NpcLessonChoice.WantsGuard(l) &&
                          l.Lessons != null && l.Lessons.Exists(m => m != null && m.IndexOf("believed war") >= 0);
                if (ok)
                {
                    ready++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " food=" + l.Food;
                }
            }
            if (ready > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "claim_prepare_test.txt"),
                    "towns=" + n + " ready=" + ready + " sample=" + sample + " ok=" + (ready > 0));
            }
            catch { }
            return ready;
        }
    }
}
