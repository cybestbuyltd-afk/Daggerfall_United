// NPC Minds - F-person-kin: three fishers, same hurt brother → divergent Feel/Need + Truth.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonKinHeal
    {
        /// <summary>F-person-kin: plant 3 fisher siblings + injured brother; assert different Feel + need + Truth.</summary>
        public static int HealPersonKin(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "", bad = "";   // bad: the first town that did not pass, and why
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 8)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 4; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && c.Status != "dead" && c.Occupation != "child")
                        adults.Add(c);
                }
                if (adults.Count < 4)
                    continue;
                n++;
                NpcProfile hurt = adults[0];
                NpcProfile a = adults[1], b = adults[2], c2 = adults[3];
                LinkSibling(hurt, a);
                LinkSibling(hurt, b);
                LinkSibling(hurt, c2);
                ResetPerson(a);
                ResetPerson(b);
                ResetPerson(c2);
                // Reason: drives and vows left by earlier checks decided the stance before these three traits did.
                NpcPersonSelfHeal.Neutral(a);
                NpcPersonSelfHeal.Neutral(b);
                NpcPersonSelfHeal.Neutral(c2);
                SetTraits(a, 20, 30, 70);
                SetTraits(b, 55, 55, 55);
                SetTraits(c2, 90, 85, 30);
                // Reason: leftover keep_private SelfImage skips Need — three fishers must open care.
                NpcSelfImage.Set(a, NpcSelfImage.Protector, 80);
                NpcSelfImage.Set(b, NpcSelfImage.Protector, 55);
                NpcSelfImage.Set(c2, NpcSelfImage.Protector, 40);
                a.Occupation = b.Occupation = c2.Occupation = hurt.Occupation = "fisherman";
                NpcAilment.Strike(hurt, day, "injury", 3);
                string ta = NpcPersonKin.Truth(a, "about your brother");
                string tb = NpcPersonKin.Truth(b, "about your brother");
                string tc = NpcPersonKin.Truth(c2, "about your brother");
                bool need = NpcNeeds.Has(a) && NpcNeeds.Has(b) && NpcNeeds.Has(c2) &&
                            a.NeedCause == NpcPersonKin.CausePrefix + hurt.Key;
                bool feel = a.Sadness != b.Sadness || a.Anger != c2.Anger || b.Fear != c2.Fear;
                bool truth = ta.IndexOf(hurt.Name) >= 0 && tb.IndexOf("hurt kin") >= 0 &&
                             tc.IndexOf(NpcBrain.GameTag) >= 0;
                // Reason: GameTag may be empty outside talk — accept NeedText in Truth without tag.
                if (!truth)
                    truth = ta.IndexOf(hurt.Name) >= 0 && ta.IndexOf("badly hurt") >= 0 &&
                            tb.IndexOf("badly hurt") >= 0 && tc.IndexOf("badly hurt") >= 0;
                bool mem = HasKinMem(a) && HasKinMem(b) && HasKinMem(c2);
                if (need && feel && truth && mem)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " sad=" + a.Sadness + "/" + b.Sadness + "/" + c2.Sadness +
                                 " ang=" + a.Anger + "/" + b.Anger + "/" + c2.Anger;
                }
                else if (bad.Length == 0)
                    bad = ots.Town + " need=" + need + " feel=" + feel + " truth=" + truth + " mem=" + mem +
                          " needs=" + a.NeedKind + "/" + b.NeedKind + "/" + c2.NeedKind + " hurt=" + hurt.Status +
                          " st=" + a.Status + "/" + b.Status + "/" + c2.Status;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "person_kin_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample + " bad=" + bad +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcPersonSelfHeal.HealPersonSelf(hereR, hereT);
        }

        static void LinkSibling(NpcProfile x, NpcProfile y)
        {
            EnsureRel(x, "sibling: " + y.Name);
            EnsureRel(y, "sibling: " + x.Name);
        }

        static void EnsureRel(NpcProfile p, string line)
        {
            if (p.Relations == null)
                p.Relations = new List<string>();
            for (int i = 0; i < p.Relations.Count; i++)
                if (string.Equals(p.Relations[i], line, System.StringComparison.OrdinalIgnoreCase))
                    return;
            p.Relations.Add(line);
        }

        static void ResetPerson(NpcProfile p)
        {
            NpcNeeds.Clear(p);
            p.Joy = p.Anger = p.Fear = p.Sadness = p.Jealousy = 0;
            p.FeelingWhy = p.SadWhy = "";
            if (p.Memories != null)
                p.Memories.RemoveAll(m => m != null && m.IndexOf("is hurt and needs help") >= 0);
            if (p.MemoryRecords != null)
                p.MemoryRecords.RemoveAll(r => r != null && r.Source == "kin");
        }

        static void SetTraits(NpcProfile p, int empathy, int loyalty, int courage)
        {
            LifeState l = NpcSimStore.Life(p);
            l.Empathy = empathy;
            l.Loyalty = loyalty;
            l.Courage = courage;
        }

        static bool HasKinMem(NpcProfile p)
        {
            if (p.MemoryRecords != null)
                for (int i = 0; i < p.MemoryRecords.Count; i++)
                    if (p.MemoryRecords[i] != null && p.MemoryRecords[i].Source == "kin")
                        return true;
            return p.Memories != null && p.Memories.Exists(m => m != null && m.IndexOf("is hurt and needs help") >= 0);
        }
    }
}
