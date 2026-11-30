// NPC Minds - F-wed-feel: second friend still shares wedding joy.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWedFeelHeal
    {
        /// <summary>GuestJoy raises Joy for second friend; RelationTo still names first.</summary>
        public static int HealWedFeel(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile bride = null, first = null, guest = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (bride == null) { bride = x; continue; }
                    if (first == null) { first = x; continue; }
                    guest = x;
                    break;
                }
                if (bride == null || first == null || guest == null)
                    continue;
                n++;
                if (guest.Relations != null) guest.Relations.Clear();
                // Reason: F-wed-feel — first friend listed first; guest is second friend of bride.
                NpcProfileStore.SetRelation(guest, "friend", first.Name);
                NpcProfileStore.SetRelation(guest, "friend", bride.Name);
                guest.Joy = 10;
                string only = SocietySim.RelationTo(guest, "friend");
                NpcPartnerLife.GuestJoy(bride, new List<NpcProfile> { bride, first, guest });
                bool ok = guest.Joy >= 35 && only == first.Name && NpcClose.Is(guest, bride);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + guest.Name + " joy=" + guest.Joy + " for=" + bride.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " joy=" + guest.Joy + " only=" + only +
                             " close=" + NpcClose.Is(guest, bride);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "wed_feel_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-plan-rival — coldest rival backs the plan choice.
            return okTowns + NpcPlanRivalHeal.HealPlanRival(hereR, hereT);
        }
    }
}
