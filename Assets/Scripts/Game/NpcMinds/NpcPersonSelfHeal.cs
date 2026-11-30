// NPC Minds - F-person-self: three fishers, different SelfImage → different kin stances + Truth.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonSelfHeal
    {
        /// <summary>F-person-self: seed three SelfImages; assert divergent ChooseKinStance + Truth.</summary>
        public static int HealPersonSelf(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 6)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 3; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && c.Status != "dead" && c.Occupation != "child")
                        adults.Add(c);
                }
                if (adults.Count < 3)
                    continue;
                n++;
                NpcProfile a = adults[0], b = adults[1], c2 = adults[2];
                a.Occupation = b.Occupation = c2.Occupation = "fisherman";
                Neutral(a);
                Neutral(b);
                Neutral(c2);
                NpcSelfImage.Set(a, NpcSelfImage.Protector, 80);
                NpcSelfImage.Set(b, NpcSelfImage.Private, 75);
                NpcSelfImage.Set(c2, NpcSelfImage.Provider, 50);
                string sa = NpcSelfImage.ChooseKinStance(a);
                string sb = NpcSelfImage.ChooseKinStance(b);
                string sc = NpcSelfImage.ChooseKinStance(c2);
                int ba = NpcSelfImage.Bias(a, "care_kin");
                int bb = NpcSelfImage.Bias(b, "care_kin");
                string ta = NpcSelfImage.Truth(a, "who are you");
                string tb = NpcSelfImage.Truth(b, "who are you");
                bool stances = sa == "ask_help" && sb == "keep_private" && sc == "seek_advice";
                bool bias = ba > bb;
                bool truth = ta.IndexOf(NpcSelfImage.Protector) >= 0 &&
                             tb.IndexOf(NpcSelfImage.Private) >= 0;
                if (stances && bias && truth)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + sa + "/" + sb + "/" + sc + " bias=" + ba + "/" + bb;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " st=" + sa + "/" + sb + "/" + sc +
                             " biasOk=" + bias + " truthOk=" + truth;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "person_self_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcPersonTiesHeal.HealPersonTies(hereR, hereT);
        }

        /// <summary>
        /// Test people start blank: no self-image, no drives, a middling character, no vows, no learned care habits.
        /// Reason: the checks run one after another on the same first adults of each town, and what a person does
        /// for kin also follows drives, character, vows and habits (D18) - an earlier check's Empathy 80, "family"
        /// drive, help vow or tend habit decided a later one.
        /// </summary>
        public static void Neutral(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null)
                l.SelfImage = new List<string>();
            else
                l.SelfImage.Clear();
            l.DriveValue = l.DriveFear = l.DriveAim = "";
            l.Courage = l.Caution = l.Ambition = l.Generosity = l.Honesty = 50;
            l.Empathy = l.Patience = l.Curiosity = l.Sociability = l.Loyalty = 50;
            if (l.Vows != null)
                l.Vows.Clear();
            List<ActionTemplate> mine = NpcHabits.Of(p);
            for (int i = mine.Count - 1; i >= 0; i--)
                if (mine[i] != null && mine[i].Source == "cycle")
                    NpcHabits.State.Habits.Remove(mine[i]);
        }
    }
}
