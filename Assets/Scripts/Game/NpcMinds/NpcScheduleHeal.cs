// NPC Minds - F-schedule-remote: StampNow never ran offscreen; remote Activity/Place froze.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcScheduleHeal
    {
        /// <summary>Force StampNow on each remote town and count adults with Activity set.</summary>
        public static int HealScheduleTowns(string hereR, string hereT)
        {
            int n = 0, stamped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                string act0 = l.Activity ?? "";
                NpcSchedule.StampNow(folk);
                if (!string.IsNullOrEmpty(l.Activity) && (l.Activity != act0 || !string.IsNullOrEmpty(l.Place)))
                {
                    stamped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + act0 + "->" + l.Activity +
                                 " @" + (l.Place ?? "");
                }
            }
            if (stamped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "schedule_remote_test.txt"),
                    "towns=" + n + " stamped=" + stamped + " sample=" + sample + " ok=" + (stamped > 0));
            }
            catch { }
            return stamped;
        }

        /// <summary>F-indoors-why: warn-kept folk say warned, not "killing in the streets".</summary>
        public static int HealIndoorsWhy(string hereR, string hereT)
        {
            int n = 0, whyOk = 0;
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
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && NpcRoutine.IsRegular(x) &&
                    x.Occupation != "guard" && x.Occupation != "innkeeper" && x.Occupation != "cook" &&
                    x.Occupation != "priest" && x.Occupation != "child");
                if (p == null)
                    continue;
                // Reason: prove warn path; skip towns with a fresh street killing (that why is correct too).
                if (NpcStreetViolence.KillingsLately(ots.Region, ots.Town) > 0)
                    continue;
                n++;
                NpcPlanReach.HeedWarning(p, "indoors-why heal");
                LifeState l = NpcSimStore.Life(p);
                NpcSchedule.Apply(p, l, ots, 21);
                string why = l.Why ?? "";
                bool ok = (l.Doing ?? "").IndexOf("keeping indoors") >= 0 &&
                          why.IndexOf("warned") >= 0 && why.IndexOf("killing") < 0;
                if (ok)
                {
                    whyOk++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " why=" + why;
                }
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "indoors_why_test.txt"),
                    "towns=" + n + " whyOk=" + whyOk + " sample=" + sample + " ok=" + (whyOk > 0));
            }
            catch { }
            return whyOk;
        }
    }
}
