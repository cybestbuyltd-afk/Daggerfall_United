// NPC Minds - F-occupants chord: a built house door matches its household; the hall door matches the sitting council.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcOccupantTest
    {
        /// <summary>Chord: door key ↔ TemplateKey for house and hall; council WorkKey after Present.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return Write("occupants ok=False needFolk");
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null || ts.Projects == null)
                return Write("occupants ok=False needTown");
            System.Predicate<Project> built = p => p != null && p.Status == "done" && p.TemplateKey != 0 &&
                (p.Kind == "house" || p.Kind == NpcPublicWorks.TownHouse);
            // Reason: the first built house may stand empty (its owner died or left); the door check needs a
            // house somebody lives in, so one with a household is taken when the town has it.
            Project home = ts.Projects.Find(p => built(p) && (NpcProfileStore.FindByKey(p.OwnerKey) != null ||
                               folk.Exists(x => x != null && x.HomeKey == p.TemplateKey && x.HomeName == p.Name))) ??
                           ts.Projects.Find(built);
            Project hall = NpcHallPlace.Hall(ts);
            if (home == null)
                return Write("occupants ok=False needHome");
            int door = NpcSiteDoors.KeyOf(home);
            NpcProfile owner = NpcProfileStore.FindByKey(home.OwnerKey) ??
                               folk.Find(p => p != null && p.HomeKey == home.TemplateKey && p.HomeName == home.Name);
            if (owner == null)
            {
                // Reason: some townhouses keep residents by HomeName alone after an owner left.
                owner = folk.Find(p => p != null && NpcSiteDoors.LivesHere(p, door));
            }
            bool liveDoor = owner != null && NpcSiteDoors.LivesHere(owner, door);
            bool livePlan = owner != null && owner.HomeKey == home.TemplateKey;
            bool liveName = owner != null && owner.HomeName == home.Name;
            bool houseOk = liveDoor && livePlan && liveName && door != home.TemplateKey;

            bool hallOk = false;
            int councilDue = 0;
            string hallWho = "", seen = "";
            if (hall == null || hall.TemplateKey == 0)
                hallOk = false;
            else if (ts.Council == null || ts.Council.Count == 0)
                hallOk = false;
            else
            {
                // Reason: Present only seats during open hours; the chord must still prove the door key matches.
                NpcHallSession.Present(ts, folk);
                int hallDoor = NpcSiteDoors.KeyOf(hall);
                foreach (string key in ts.Council)
                {
                    NpcProfile c = NpcProfileStore.FindByKey(key);
                    seen += (seen.Length > 0 ? "," : "") + (c == null ? "?" : c.Name.Split(' ')[0] + ":" + c.Status);
                    if (c == null || !SocietySim.CanAct(c))
                        continue;
                    // Reason: prove the seat stamp (what SeatCouncil writes in hours) resolves through the hall door,
                    // then put back the real workplace so the test leaves no false record.
                    int oldKey = c.WorkKey;
                    string oldName = c.WorkName;
                    c.WorkKey = hall.TemplateKey;
                    c.WorkName = hall.Name;
                    bool seated = NpcSiteDoors.WorksHere(c, hallDoor);
                    c.WorkKey = oldKey;
                    c.WorkName = oldName;
                    if (!seated)
                        continue;
                    councilDue++;
                    if (hallWho.Length > 0)
                        hallWho += ",";
                    hallWho += c.Name;
                }
                // Reason: at least one councillor must resolve through the hall's own door, not the borrowed plan key.
                hallOk = councilDue > 0 && hallDoor != hall.TemplateKey;
            }

            // Reason: households - audit, repair once with the live building directory, audit again.
            string before = NpcHouseholds.Audit(t, folk);
            GameManager gm = GameManager.Instance;
            NpcHouseholds.Heal(t, folk, gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null);
            string after = NpcHouseholds.Audit(t, folk);
            bool homesOk = after.Contains(" invalid=0 ") && after.Contains(" spousesApart=0 ");

            bool ok = houseOk && hallOk && homesOk;
            string who = owner != null ? owner.Name : "?";
            return Write("occupants homes[" + before + " -> " + after + "] homesOk=" + homesOk + " house=" + houseOk + " hall=" + hallOk + " who=" + who +
                         " door=" + door + " tpl=" + home.TemplateKey +
                         " council=" + councilDue + (hallWho.Length > 0 ? "(" + hallWho + ")" : "") + " seen=" + seen +
                         " hallSite=" + (hall != null && NpcSiteDoors.SiteOf(NpcSiteDoors.KeyOf(hall)) == hall) +
                         " ok=" + ok);
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "occupant_test.txt"), line);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds occupant test write: " + ex.Message);
            }
            return line;
        }
    }
}
