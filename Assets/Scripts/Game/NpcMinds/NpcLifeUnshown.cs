// NPC Minds - one more "-npclife" check in the world: a finished house that does not stand yet.
// Reason: a house the town finishes gets its plan (the building key its rooms are borrowed from) only when its
// site is first shown. Until then its owner carries the new house's name and still lives where they did. The
// household repair read such a house as a home with the key 0: whoever joined the owner (a spouse) was written
// onto key 0 together with them - homeless - the next day both were given free houses, apart, and the repair made
// them homeless again; so it went day after day (seen in a plain run of days). The check makes that owner and a
// spouse: they live together under a real roof, stay there over the following days, and move into the new house,
// both of them, on the day it stands.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeUnshown
    {
        const string What = "the family of a finished house that does not stand yet stays where it lives, and moves in when it stands";

        static NpcProfile Make(string id, string name, string gender, int homeKey)
        {
            NpcProfile p = NpcProfileStore.GetOrCreate(new NpcTarget
            {
                Key = NpcLifeLive.region + "|" + NpcLifeLive.town + "|" + id, Name = name, Race = "Breton", Gender = gender,
                Role = "Townsperson", Town = NpcLifeLive.town, Region = NpcLifeLive.region, Place = NpcLifeLive.town
            });
            p.Occupation = "carter";
            p.Status = "home";
            p.Age = 30;
            p.AgeDay = NpcWorldStore.Today();
            p.ArrivedDay = NpcWorldStore.Today();
            p.HomeKey = homeKey;
            p.HomeName = name + "'s house";
            p.Spouse = "";
            return p;
        }

        static string Where(NpcProfile a, NpcProfile b)
        {
            return a.HomeKey + " '" + a.HomeName + "' / " + b.HomeKey + " '" + b.HomeName + "'";
        }

        public static void Check()
        {
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            TownSim ts = NpcSimStore.Town(region, town);
            Project pr = null;
            NpcProfile man = null, wife = null;
            var empty = new List<int>();
            try
            {
                GameManager gm = GameManager.Instance;
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownState t = NpcWorldStore.Town(region, town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                if (dir != null && ts != null && ts.Projects != null)
                    foreach (int k in NpcHomes.AllHouses(dir))
                        if (empty.Count < 3 && NpcHomes.Occupants(folk, k) == 0 && !ts.Projects.Exists(x => x != null && x.TemplateKey == k))
                            empty.Add(k);
                if (empty.Count < 3)
                {
                    NpcLifeLive.Say("the check on a finished house that does not stand yet was NOT RUN - no three empty houses here to stand for the homes");
                    return;
                }
                man = Make("987671|n2", "Check Builder", "Male", empty[0]);
                wife = Make("987672|n2", "Check Bride", "Female", empty[1]);
                pr = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = "house", Name = "Check Builder's new house", Status = "done", Progress = 100,
                    OwnerKey = man.Key, OwnerName = man.Name, TemplateKey = 0
                };
                ts.Projects.Add(pr);
                // 1. finished, but it does not stand: he carries its name and keeps his bed
                NpcProperty.MoveIn(pr, ts);
                bool named = man.HomeKey == empty[0] && man.HomeName == pr.Name;
                // 2. he marries: the town's day (the household repair, then beds for the homeless) puts them under one roof
                man.Spouse = wife.Name;
                wife.Spouse = man.Name;
                int housed, homeless, freed;
                NpcHomes.Settle(t, NpcProfileStore.AllInTown(region, town), out housed, out homeless, out freed);
                string day1 = Where(man, wife);
                bool together = man.HomeKey != 0 && man.HomeKey == wife.HomeKey && (man.HomeKey == empty[0] || man.HomeKey == empty[1]);
                // 3. the following days change nothing
                NpcHomes.Settle(t, NpcProfileStore.AllInTown(region, town), out housed, out homeless, out freed);
                string day2 = Where(man, wife);
                NpcHomes.Settle(t, NpcProfileStore.AllInTown(region, town), out housed, out homeless, out freed);
                string day3 = Where(man, wife);
                bool stays = together && day2 == day1 && day3 == day1;
                // 4. the house stands (its site was shown and it has its plan): both move in
                pr.TemplateKey = empty[2];
                NpcProperty.MoveIn(pr, ts);
                bool movedIn = man.HomeKey == empty[2] && wife.HomeKey == empty[2] && man.HomeName == pr.Name && wife.HomeName == pr.Name &&
                               NpcSiteDoors.BuiltOn(man, empty[2], true) == pr && NpcSiteDoors.BuiltOn(wife, empty[2], true) == pr;
                bool knows = wife.Memories != null && wife.Memories.Exists(m => m != null && m.IndexOf("We moved into " + pr.Name) >= 0);
                string day4 = Where(man, wife);
                NpcHomes.Settle(t, NpcProfileStore.AllInTown(region, town), out housed, out homeless, out freed);
                bool kept = Where(man, wife) == day4;
                NpcLifeLive.Check(What, named && together && stays && movedIn && knows && kept,
                    "'" + pr.Name + "' is finished and has no plan yet; " + man.Name + " lives in house " + empty[0] + ", " + wife.Name + " in house " + empty[1] +
                    ": he carries the new house's name and keeps his bed=" + named + "; they marry, after the town's day: " + day1 +
                    " (under one real roof=" + together + "); after two more days: " + day3 + " (the same=" + stays +
                    "); the house stands on plan " + empty[2] + ": " + day4 + " (both moved in=" + movedIn + ", she remembers it=" + knows +
                    "); after the next day the same=" + kept);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            // Reason: the made house and people do not stay in the town of this window; the houses used get their
            // names back on the map.
            if (pr != null && ts != null && ts.Projects != null)
                ts.Projects.Remove(pr);
            if (man != null)
            {
                man.HomeKey = 0;
                man.HomeName = "";
                man.Spouse = "";
                man.Status = "exiled";
            }
            if (wife != null)
            {
                wife.HomeKey = 0;
                wife.HomeName = "";
                wife.Spouse = "";
                wife.Status = "exiled";
            }
            try
            {
                if (pr != null && GameManager.Instance.PlayerGPS != null)
                    GameManager.Instance.PlayerGPS.UndiscoverBuilding(NpcSiteDoors.KeyOf(pr));
                foreach (int k in empty)
                    NpcHouseName.Publish(k, false);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Say("the check on a finished house that does not stand yet could not put the map back: " + ex.Message);
            }
        }
    }
}
