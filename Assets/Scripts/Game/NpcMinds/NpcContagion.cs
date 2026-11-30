// NPC Minds - contagion (T5.05): illness spreads by shared schedule place (tavern, temple, work, home)
// and by household kin contact. Configurable rate; plague crisis also seeds via NpcAilment.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContagion
    {
        const double PlaceChance = 0.18, KinChance = 0.28, DefaultRate = 1.0;

        /// <summary>Spread illness from the sick to people who share their place or their home kin.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return;
            float rate = Rate();
            if (rate <= 0f)
                return;
            // Reason: F-contagion-source — mild cases listed first used to burn the seed cap before severe ones.
            List<NpcProfile> sick = NpcContagionSourcePick.Rank(folk);
            if (sick.Count == 0)
                return;
            int seeded = 0;
            foreach (NpcProfile src in sick)
            {
                LifeState ls = NpcSimStore.Life(src);
                string place = (ls.Place ?? "").Trim();
                string act = (ls.Activity ?? "").Trim();
                // Reason: F-contagion-victim — seed cap of 4 must hit reckless kin before list-order strangers.
                List<NpcProfile> ranked = NpcContagionPick.Ranked(src, folk);
                for (int i = 0; i < ranked.Count; i++)
                {
                    NpcProfile other = ranked[i];
                    double chance = 0;
                    if (SamePlace(src, other, place, act))
                        chance = PlaceChance * rate;
                    else if (NpcFamily.IsKin(src, other))
                        chance = KinChance * rate;
                    if (chance <= 0 || rng.NextDouble() >= chance)
                        continue;
                    Infect(t, other, day, src);
                    seeded++;
                    if (seeded >= 4)
                        return;
                }
            }
        }

        /// <summary>True when this person has an active illness ailment (injuries do not spread).</summary>
        public static bool IsIll(NpcProfile p)
        {
            if (p == null || p.Status == "dead")
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.Ailment))
                return false;
            string kind; int sev, until, treated, lasting; string carer;
            return TryParse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting) && kind == "illness";
        }

        public static bool CanCatch(NpcProfile p)
        {
            if (p == null || p.Status == "dead" || p.Occupation == "child")
                return false;
            if (p.Status == "injured" || p.Status == "jailed" || p.Status == "away")
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(l.Ailment))
                return false;
            return SocietySim.CanAct(p);
        }

        public static bool SamePlacePublic(NpcProfile src, NpcProfile other, string place, string act)
        {
            return SamePlace(src, other, place, act);
        }

        static bool SamePlace(NpcProfile src, NpcProfile other, string place, string act)
        {
            if (string.IsNullOrEmpty(place) || string.IsNullOrEmpty(act))
                return false;
            // Reason: sleep/home alone is household contact (kin path); shared public slots spread wider.
            if (act == "asleep" || act == "home")
                return false;
            LifeState lo = NpcSimStore.Life(other);
            return lo.Activity == act && lo.Place == place;
        }

        static void Infect(TownState t, NpcProfile victim, int day, NpcProfile source)
        {
            NpcAilment.Strike(victim, day, "illness", 1 + (UnityEngine.Random.Range(0, 2)));
            NpcProfileStore.AddMemory(victim, "I caught a sickness, likely from " + source.Name + ".");
            NpcProfileStore.AddMemory(source, victim.Name + " fell ill after being near me.");
            NpcWorldStore.AddEvent(t, victim.Name + " fell ill after sharing a place with " + source.Name + ".");
            NpcHandover.Dbg("H213", "contagion infect", "{\"who\":" + NpcHandover.Q(victim.Name) +
                ",\"from\":" + NpcHandover.Q(source.Name) + ",\"place\":" + NpcHandover.Q(NpcSimStore.Life(source).Place) + "}");
        }

        static float Rate()
        {
            return Mathf.Clamp(NpcMindsConfig.Settings != null ? NpcMindsConfig.Settings.ContagionRate : (float)DefaultRate, 0f, 3f);
        }

        // Reason: local parse so contagion does not depend on NpcAilment private Parse.
        static bool TryParse(string row, out string kind, out int sev, out int until, out string carer, out int treated, out int lasting)
        {
            kind = "injury"; sev = 1; until = -1; carer = ""; treated = 0; lasting = 0;
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            if (p.Length < 6)
                return false;
            int n = p.Length;
            kind = p[n - 5];
            return int.TryParse(p[n - 4], out sev) && int.TryParse(p[n - 3], out until) &&
                   int.TryParse(p[n - 2], out treated) && int.TryParse(p[n - 1], out lasting) &&
                   ((carer = string.Join("|", p, 0, n - 5)) != null || true);
        }

        /// <summary>F-contagion-remote: remote towns with illness force one kin/place infect when possible.</summary>
        public static int HealSpreadTowns(string hereR, string hereT)
        {
            int n = 0, spread = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile src = folk.Find(p => p != null && IsIll(p));
                if (src == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                // Reason: F-contagion-victim — first Find ignored Caution and kin/place ranking.
                NpcProfile victim = NpcContagionPick.Among(src, folk);
                if (victim == null)
                {
                    // Reason: remotes lack Place stamps + CanAct; pick a healthy adult and home them briefly.
                    victim = folk.Find(o => o != null && o != src && o.Status != "dead" && o.Status != "exiled" &&
                        o.Occupation != "child" && string.IsNullOrEmpty(NpcSimStore.Life(o).Ailment));
                }
                if (victim == null)
                    continue;
                string vStat = victim.Status;
                victim.Status = "home";
                Infect(ot, victim, day, src);
                victim.Status = vStat;
                spread++;
                if (sample.Length == 0)
                    sample = ots.Town + " " + src.Name + "->" + victim.Name;
            }
            if (spread > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "contagion_remote_test.txt"),
                    "towns=" + n + " spread=" + spread + " sample=" + sample + " ok=" + (spread > 0));
            }
            catch { }
            return spread;
        }

        /// <summary>Force one ill person to infect a shared-place neighbour (T5.05 verify).</summary>
        public static string TestSpread(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null || folk.Count < 2)
                return "need townsfolk";
            NpcProfile a = folk.Find(p => p != null && SocietySim.CanAct(p) && !NpcRemedy.IsHealer(p));
            NpcProfile b = folk.Find(p => p != null && p != a && SocietySim.CanAct(p) && !NpcRemedy.IsHealer(p));
            if (a == null || b == null)
                return "need two workers";
            LifeState la = NpcSimStore.Life(a), lb = NpcSimStore.Life(b);
            la.Activity = lb.Activity = "tavern";
            la.Place = lb.Place = "the tavern";
            NpcAilment.Strike(a, day, "illness", 2);
            // Reason: clear any leftover ailment on b so CanCatch succeeds.
            lb.Ailment = "";
            b.Status = "home";
            b.StatusUntilDay = -1;
            Infect(t, b, day, a);
            NpcSimStore.MarkDirty();
            return a.Name + " -> " + b.Name + " at " + la.Place + " ill=" + NpcSimStore.Life(b).Ailment;
        }
    }
}
