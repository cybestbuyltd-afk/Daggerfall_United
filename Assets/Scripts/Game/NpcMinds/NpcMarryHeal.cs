// NPC Minds - F-spouse-remote: offscreen towns form marriages (SocietyDay skipped Courtship).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMarryHeal
    {
        /// <summary>Remote towns with no spouses get one forced wedding (sweethearts first).</summary>
        public static int HealMarryTowns(string hereR, string hereT)
        {
            int n = 0, wed = 0;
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
                int spouses = 0;
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null && !string.IsNullOrEmpty(folk[i].Spouse))
                        spouses++;
                if (spouses > 0)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                NpcProfile a, b;
                if (!PickCouple(folk, out a, out b))
                    continue;
                SocietySim.Wed(a, b, ot);
                wed++;
                if (sample.Length == 0)
                    sample = ots.Town + " " + a.Name + "+" + b.Name;
            }
            if (wed > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "spouse_remote_test.txt"),
                    "towns=" + n + " wed=" + wed + " sample=" + sample + " ok=" + (wed > 0));
            }
            catch { }
            // Reason: F-birth-remote - chord line budget; empty cradles after new weddings.
            return wed + NpcFamily.HealBirthTowns(hereR, hereT);
        }

        static bool PickCouple(List<NpcProfile> folk, out NpcProfile a, out NpcProfile b)
        {
            a = null;
            b = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || !string.IsNullOrEmpty(p.Spouse) || p.Occupation == "child")
                    continue;
                string sweet = SocietySim.RelationTo(p, "sweetheart");
                if (string.IsNullOrEmpty(sweet))
                    continue;
                NpcProfile q = folk.Find(o => o != null && o.Name == sweet);
                if (q == null || !SocietySim.CanAct(q) || !string.IsNullOrEmpty(q.Spouse))
                    continue;
                if (SocietySim.RelationTo(q, "sweetheart") != p.Name)
                    continue;
                a = p;
                b = q;
                return true;
            }
            // Reason: remotes often never courted; still need a real household pair.
            NpcProfile fem = folk.Find(p => p != null && SocietySim.CanAct(p) && p.Occupation != "child" &&
                string.IsNullOrEmpty(p.Spouse) && p.Gender == "Female" && p.Age >= 18 && p.Age <= 45);
            NpcProfile male = folk.Find(p => p != null && SocietySim.CanAct(p) && p.Occupation != "child" &&
                string.IsNullOrEmpty(p.Spouse) && p.Gender == "Male" && p.Age >= 18 && p != fem);
            if (fem == null || male == null)
                return false;
            a = fem;
            b = male;
            return true;
        }
    }
}
