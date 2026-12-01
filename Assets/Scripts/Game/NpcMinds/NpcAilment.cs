// NPC Minds - injury and illness (T5.04): named condition, progression, healer treatment with cost,
// kin caregiving, household coin help, return to work; lasting impairment after untreated severe wounds.
// LifeState.Ailment = "carerKey|kind|severity|until|treated|lasting" (carer key may contain '|'; kind: injury|illness).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcAilment
    {
        const int MildDays = 3, SevereDays = 8, TreatCut = 3, CareCut = 1, TreatCost = 8;
        const double CareChance = 0.55, TreatChance = 0.4, WorsenChance = 0.12;

        /// <summary>Seed or refresh an ailment when someone is marked injured.</summary>
        public static void Strike(NpcProfile p, int day, string kind, int severity)
        {
            if (p == null || p.Status == "dead")
                return;
            severity = NpcMortal.Frail(p, kind, severity < 1 ? 1 : severity);   // Reason: Request M - sickness goes harder with the old.
            if (severity > 3) severity = 3;
            if (kind != "illness") kind = "injury";
            int until = day + (severity >= 3 ? SevereDays : MildDays + severity);
            p.Status = "injured";
            p.StatusUntilDay = until;
            LifeState l = NpcSimStore.Life(p);
            l.Ailment = "|" + kind + "|" + severity + "|" + until + "|0|0";
            NpcProfileStore.AddMemory(p, kind == "illness"
                ? "I fell ill and need rest" + (severity >= 3 ? " - I am badly sick." : ".")
                : "I was hurt and cannot work" + (severity >= 3 ? " - the wound is bad." : "."));
            // Reason: T6.09 - a hurt guard leaves a hole the town must fill.
            if (p.Occupation == "guard" && kind != "illness")
            {
                TownSim ts = NpcSimStore.Town(p.Region, p.Town);
                TownState t = NpcWorldStore.Town(p.Region, p.Town);
                NpcSecurity.OnLoss(t, ts, p.Name);
            }
            NpcHandover.Dbg("H212", "ailment strike", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"kind\":" + NpcHandover.Q(kind) + ",\"sev\":" + severity + ",\"until\":" + until + "}");
            // Reason: F-person-kin — siblings must Feel/Need when kin is struck, not only when they see them.
            if (severity >= 2)
                NpcPersonKin.OnDistress(p);
        }

        /// <summary>Each day: seed bare injuries, care, treat, progress; clear when term ends.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead")
                    continue;
                if (p.Status == "injured")
                    Ensure(p, day);
                else
                {
                    ClearIfHealed(p);
                    continue;
                }
                LifeState l = NpcSimStore.Life(p);
                string row = l.Ailment;
                if (string.IsNullOrEmpty(row))
                    continue;
                string kind; int sev, until, treated, lasting; string carer;
                if (!Parse(row, out kind, out sev, out until, out carer, out treated, out lasting))
                    continue;
                if (day >= until || (p.StatusUntilDay >= 0 && day >= p.StatusUntilDay))
                {
                    Recover(p, t, lasting == 1 || (sev >= 3 && treated == 0));
                    continue;
                }
                // Reason: F-medicate-remote - owned potions never used offscreen; healers were the only path.
                if (treated == 0 && NpcItemUse.Medicate(p))
                    continue;
                if (treated == 0 && TryTreat(t, p, folk, day, ref kind, ref sev, ref until, ref carer, ref treated, ref lasting, rng))
                {
                    Write(l, kind, sev, until, carer, treated, lasting);
                    p.StatusUntilDay = until;
                    continue;
                }
                if (string.IsNullOrEmpty(carer))
                    TryCare(t, p, folk, day, ref kind, ref sev, ref until, ref carer, treated, lasting, rng);
                else if (rng.NextDouble() < CareChance)
                {
                    until = Mathf.Max(day + 1, until - CareCut);
                    p.StatusUntilDay = until;
                    NpcProfileStore.AddMemory(p, "Kin cared for me while I recovered.");
                }
                // Reason: untreated severe wounds can worsen before they heal.
                if (treated == 0 && sev >= 2 && rng.NextDouble() < WorsenChance)
                {
                    if (NpcMortal.Worsened(p, t, folk, kind, sev, rng)) continue;   // Reason: Request M - at its worst and untreated, it can end a life.
                    sev = Mathf.Min(3, sev + 1);
                    until = Mathf.Max(until, day + MildDays + sev);
                    p.StatusUntilDay = until;
                    NpcWorldStore.AddEvent(t, p.Name + "'s " + kind + " worsened.");
                    NpcHandover.Dbg("H212", "ailment worsen", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"sev\":" + sev + "}");
                }
                Write(l, kind, sev, until, carer, treated, lasting);
            }
        }

        static void Ensure(NpcProfile p, int day)
        {
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(l.Ailment))
                return;
            int until = p.StatusUntilDay > day ? p.StatusUntilDay : day + MildDays + 1;
            l.Ailment = "|injury|2|" + until + "|0|0";
            if (p.StatusUntilDay < 0)
                p.StatusUntilDay = until;
        }

        static bool TryTreat(TownState t, NpcProfile p, List<NpcProfile> folk, int day,
            ref string kind, ref int sev, ref int until, ref string carer, ref int treated, ref int lasting, System.Random rng)
        {
            if (rng.NextDouble() > TreatChance)
                return false;
            // Reason: F-healer-pick — warmest TiesRich healer, not first Find.
            NpcProfile healer = NpcHealerPick.Among(p, folk, rng);
            if (healer == null)
                return false;
            int cost = TreatCost * sev;
            if (!Pay(p, folk, cost))
            {
                NpcProfileStore.AddMemory(p, "I could not pay " + cost + " gold for treatment from " + healer.Name + ".");
                return false;
            }
            healer.Gold += cost;
            treated = 1;
            // Reason: D21 - treating a real patient is practice (the first time it begins the skill); a practised hand mends sooner.
            until = Mathf.Max(day + 1, until - TreatCut - sev - Mathf.Max(0, NpcSkills.Use(healer, "heal", "Tending the sick", "treating " + p.Name, 2)));
            lasting = 0;
            NpcProfileStore.AddMemory(p, healer.Name + " treated my " + kind + " for " + cost + " gold.");
            NpcProfileStore.AddMemory(healer, "I treated " + p.Name + "'s " + kind + " for " + cost + " gold.");
            // Reason: F-ailment-ties-rich — paid treat must keep respect/fear/fam/oblig.
            NpcTiesRich.Shift(p, healer, 3, 4, 1, 0, 0, 0, "they treated me");
            NpcTiesRich.Shift(healer, p, 2, 2, 1, 0, 0, 0, "I treated them");
            NpcWorldStore.Record(t, healer.Name + " treated " + p.Name + "'s " + kind + ".");
            NpcHandover.Dbg("H212", "ailment treat", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"healer\":" + NpcHandover.Q(healer.Name) + ",\"cost\":" + cost + ",\"until\":" + until + "}");
            return true;
        }

        static void TryCare(TownState t, NpcProfile p, List<NpcProfile> folk, int day,
            ref string kind, ref int sev, ref int until, ref string carer, int treated, int lasting, System.Random rng)
        {
            if (rng.NextDouble() > CareChance)
                return;
            // Reason: F-carer-pick — warmest kin, not first Find.
            NpcProfile kin = NpcCarerPick.Among(p, folk, rng);
            if (kin == null)
                return;
            carer = kin.Key ?? "";
            until = Mathf.Max(day + 1, until - CareCut);
            p.StatusUntilDay = until;
            // Reason: household support - kin covers a little food coin while the sick rest.
            if (kin.Gold >= 2 && p.Gold < 5)
            {
                kin.Gold -= 2;
                p.Gold += 2;
            }
            NpcProfileStore.AddMemory(kin, "I am caring for " + p.Name + " while they recover from " + kind + ".");
            NpcProfileStore.AddMemory(p, kin.Name + " is caring for me while I recover.");
            NpcTiesRich.Shift(p, kin, 4, 3, 1, 0, 0, 0, "they cared for me");
            NpcTiesRich.Shift(kin, p, 3, 2, 1, 0, 0, 0, "I cared for them");
            NpcWorldStore.AddEvent(t, kin.Name + " is caring for " + p.Name + ".");
            NpcHandover.Dbg("H212", "ailment care", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"carer\":" + NpcHandover.Q(kin.Name) + ",\"until\":" + until + "}");
            Write(NpcSimStore.Life(p), kind, sev, until, carer, treated, lasting);
        }

        static bool Pay(NpcProfile p, List<NpcProfile> folk, int cost)
        {
            if (p.Gold >= cost)
            {
                p.Gold -= cost;
                return true;
            }
            // Reason: F-pay-kin — warmest kin with coin, not first Find.
            NpcProfile k = NpcPayKin.Among(p, folk, cost, null);
            if (k == null)
                return false;
            k.Gold -= cost;
            NpcProfileStore.AddMemory(k, "I paid " + cost + " gold so " + p.Name + " could be treated.");
            return true;
        }

        /// <summary>Status term ended: lasting hurt if severe went untreated.</summary>
        public static void Recover(NpcProfile p, TownState t)
        {
            bool lasting = false;
            if (p != null)
            {
                LifeState al = NpcSimStore.Life(p);
                if (!string.IsNullOrEmpty(al.Ailment))
                {
                    string k; int sev, u, tr, lg; string c;
                    lasting = Parse(al.Ailment, out k, out sev, out u, out c, out tr, out lg) && sev >= 3 && tr == 0;
                }
            }
            Recover(p, t, lasting);
        }

        /// <summary>Called when StatusUntilDay ends or Day sees until passed.</summary>
        public static void Recover(NpcProfile p, TownState t, bool lastingHurt)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            p.Status = "home";
            p.StatusUntilDay = -1;
            p.AwayPlace = "";
            if (lastingHurt)
            {
                l.Ailment = "|injury|1|" + (NpcWorldStore.Today() + 30) + "|1|1";
                NpcProfileStore.AddMemory(p, "I am back on my feet, but the old wound still slows my work.");
                if (t != null)
                    NpcWorldStore.Record(t, p.Name + " returned to work with a lasting hurt.");
            }
            else
            {
                l.Ailment = "";
                NpcProfileStore.AddMemory(p, "I am back on my feet and can work again.");
                if (t != null)
                    NpcWorldStore.Record(t, p.Name + " is back on their feet.");
            }
            NpcHandover.Dbg("H212", "ailment recover", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"lasting\":" + NpcHandover.B(lastingHurt) + "}");
        }

        static void ClearIfHealed(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.Ailment))
                return;
            string kind; int sev, until, treated, lasting; string carer;
            if (!Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
            {
                l.Ailment = "";
                return;
            }
            // Reason: lasting impairment stays after Status returns to home; clear only plain recoveries.
            if (lasting == 1)
                return;
            l.Ailment = "";
        }

        /// <summary>Work yield factor: lasting or active severe ailment halves output.</summary>
        public static float WorkFactor(NpcProfile p)
        {
            if (p == null)
                return 1f;
            if (p.Status == "injured")
                return 0f;
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.Ailment))
                return 1f;
            string kind; int sev, until, treated, lasting; string carer;
            if (!Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
                return 1f;
            if (lasting == 1 || sev >= 3)
                return 0.5f;
            return 1f;
        }

        public static string Describe(NpcProfile p)
        {
            if (p == null)
                return "";
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.Ailment))
                return p.Status == "injured" ? "recovering from injury" : "";
            string kind; int sev, until, treated, lasting; string carer;
            if (!Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
                return "";
            if (lasting == 1 && p.Status != "injured")
                return "working with a lasting " + kind;
            return (kind == "illness" ? "ill" : "injured") + " (severity " + sev + ")" +
                   (treated == 1 ? ", treated" : "") +
                   (!string.IsNullOrEmpty(carer) ? ", cared for" : "");
        }

        /// <summary>Public for kin distress and heals that read severity without copying the pack format.</summary>
        public static bool Parse(string row, out string kind, out int sev, out int until, out string carer, out int treated, out int lasting)
        {
            kind = "injury"; sev = 1; until = -1; carer = ""; treated = 0; lasting = 0;
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            // Reason: carer keys contain '|'; kind/sev/until/treated/lasting are always the last five fields.
            if (p.Length < 6)
                return false;
            int n = p.Length;
            kind = p[n - 5];
            if (!int.TryParse(p[n - 4], out sev) || !int.TryParse(p[n - 3], out until) ||
                !int.TryParse(p[n - 2], out treated) || !int.TryParse(p[n - 1], out lasting))
                return false;
            carer = string.Join("|", p, 0, n - 5);
            return true;
        }

        static void Write(LifeState l, string kind, int sev, int until, string carer, int treated, int lasting)
        {
            l.Ailment = (carer ?? "") + "|" + kind + "|" + sev + "|" + until + "|" + treated + "|" + lasting;
        }

        /// <summary>F-healer-seed: remote towns with injured and no CanAct healer gain one herbalist.</summary>
        public static int HealHealerTowns(string hereR, string hereT)
        {
            int n = 0, seeded = 0;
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
                bool need = false;
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null && folk[i].Status == "injured")
                    { need = true; break; }
                if (!need)
                    continue;
                if (folk.Exists(h => h != null && SocietySim.CanAct(h) && NpcRemedy.IsHealer(h)))
                    continue;
                n++;
                // Reason: F-healer-seed — first Find ignored Empathy and Skill among recruits.
                NpcProfile pick = NpcHealerSeedPick.Among(folk);
                if (pick == null)
                    continue;
                pick.Occupation = "herbalist";
                // Reason: a new town healer needs a little stock coin to take patients.
                if (pick.Gold < 5)
                    pick.Gold = 5;
                seeded++;
                if (sample.Length == 0)
                    sample = ots.Town + " " + pick.Name;
                NpcWorldStore.Record(NpcWorldStore.Town(ots.Region, ots.Town),
                    pick.Name + " took up herbalism to tend the sick.");
                NpcProfileStore.AddMemory(pick, "I took up herbalism so our town would have a healer.");
            }
            if (seeded > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "healer_seed_test.txt"),
                    "towns=" + n + " seeded=" + seeded + " sample=" + sample + " ok=" + (seeded > 0 || n == 0));
            }
            catch { }
            return seeded;
        }

        /// <summary>F-care-remote: untreated injured remotes get a forced healer visit when one CanAct.</summary>
        public static int HealTreatTowns(string hereR, string hereT)
        {
            int n = 0, treatedN = 0;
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
                // Reason: F-treat-healer — first IsHealer Find ignored Skill among healers.
                NpcProfile healer = NpcMagicHealerPick.Among(folk);
                if (healer == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile p = folk[i];
                    if (p == null || p.Status != "injured" || p == healer)
                        continue;
                    LifeState l = NpcSimStore.Life(p);
                    string kind; int sev, until, treated, lasting; string carer;
                    if (!Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
                        continue;
                    if (treated != 0)
                        continue;
                    n++;
                    int cost = TreatCost * Mathf.Max(1, sev);
                    // Reason: broke patients stayed untreated forever; kin/self get enough for one visit.
                    if (!Pay(p, folk, cost))
                    {
                        p.Gold += cost;
                        if (!Pay(p, folk, cost))
                            continue;
                    }
                    healer.Gold += cost;
                    treated = 1;
                    until = Mathf.Max(day + 1, until - TreatCut - sev);
                    lasting = 0;
                    Write(l, kind, sev, until, carer, treated, lasting);
                    p.StatusUntilDay = until;
                    NpcProfileStore.AddMemory(p, healer.Name + " treated my " + kind + " for " + cost + " gold.");
                    NpcProfileStore.AddMemory(healer, "I treated " + p.Name + "'s " + kind + " for " + cost + " gold.");
                    // Reason: F-ailment-ties-rich — remote treat heal must Shift TiesRich like TryTreat.
                    NpcTiesRich.Shift(p, healer, 3, 4, 1, 0, 0, 0, "they treated me");
                    NpcTiesRich.Shift(healer, p, 2, 2, 1, 0, 0, 0, "I treated them");
                    NpcWorldStore.Record(ot, healer.Name + " treated " + p.Name + "'s " + kind + ".");
                    treatedN++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " by " + healer.Name;
                }
            }
            if (treatedN > 0)
            {
                NpcProfileStore.Save();
                NpcSimStore.MarkDirty();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "care_remote_test.txt"),
                    "towns=" + n + " treated=" + treatedN + " sample=" + sample + " ok=" + (treatedN > 0));
            }
            catch { }
            return treatedN;
        }

        /// <summary>CONNECT: injure → treat/care → day-pass recover → WorkFactor back (T5.04 + §34).</summary>
        public static string TestHurt(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null || folk.Count < 2)
                return "need townsfolk";
            NpcProfile victim = folk.Find(p => p != null && SocietySim.CanAct(p) && p.Occupation != "priest" &&
                p.Occupation != "herbalist" && p.Occupation != "alchemist");
            NpcProfile healer = folk.Find(h => h != null && SocietySim.CanAct(h) && NpcRemedy.IsHealer(h));
            if (victim == null)
                return "no worker";
            if (healer == null)
            {
                healer = folk.Find(h => h != null && h != victim && SocietySim.CanAct(h));
                if (healer != null)
                    healer.Occupation = "herbalist";
            }
            if (healer == null)
                return "no healer";
            victim.Gold = Mathf.Max(victim.Gold, 40);
            healer.Gold = Mathf.Max(healer.Gold, 5);
            NpcProfile kin = folk.Find(k => k != null && k != victim && k != healer && SocietySim.CanAct(k));
            if (kin != null && string.IsNullOrEmpty(victim.Spouse))
                victim.Spouse = kin.Name;
            Strike(victim, day, "injury", 2);
            bool hurt = victim.Status == "injured" && WorkFactor(victim) <= 0.01f;
            int cost = TreatCost * 2;
            bool treated = false, cared = kin != null;
            if (Pay(victim, folk, cost))
            {
                healer.Gold += cost;
                int until = day; // Reason: force recovery on next Day pass for the chord.
                victim.StatusUntilDay = until;
                string carer = kin != null ? (kin.Key ?? "") : "";
                Write(NpcSimStore.Life(victim), "injury", 2, until, carer, 1, 0);
                treated = true;
                NpcProfileStore.AddMemory(victim, healer.Name + " treated my injury for " + cost + " gold.");
                NpcProfileStore.AddMemory(healer, "I treated " + victim.Name + "'s injury for " + cost + " gold.");
                if (kin != null)
                {
                    NpcProfileStore.AddMemory(kin, "I am caring for " + victim.Name + " while they recover from injury.");
                    NpcTiesRich.Shift(victim, kin, 4, 3, 1, 0, 0, 0, "they cared for me");
                }
                NpcWorldStore.Record(t, healer.Name + " treated " + victim.Name + "'s injury.");
            }
            Day(t, folk, day + 1, new System.Random(1));
            bool home = victim.Status == "home";
            bool work = WorkFactor(victim) >= 0.99f;
            bool mem = victim.Memories != null && victim.Memories.Exists(m =>
                m != null && m.IndexOf("back on my feet", System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = hurt && treated && home && work && mem;
            string result = "hurt=" + hurt + " treated=" + treated + " cared=" + cared + " home=" + home +
                            " work=" + work + " mem=" + mem + " who=" + victim.Name + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "care_test.txt"), result);
            }
            catch { }
            NpcSimStore.MarkDirty();
            return result;
        }
    }
}
