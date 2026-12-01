// NPC Minds - one more "-npclife" check in the world: a house the town built belongs to its family.
// The town's list of buildings holds a built house under a door key of its own while its family is recorded on the
// plan's key; counted by key alone it looked empty and was given away. The check reads the town as it is (nobody on
// such a door, none in the list of free houses, beds counted per house) and then tries it: a stranger put on the
// door leaves on the town's own repair, a relative of the family stays as one of the household.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeBuiltHome
    {
        const string What = "a house the town built is its family's own: never handed out as an empty house";

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        static NpcProfile Make(string id, string name, int homeKey)
        {
            NpcProfile p = NpcProfileStore.GetOrCreate(new NpcTarget
            {
                Key = NpcLifeLive.region + "|" + NpcLifeLive.town + "|" + id, Name = name, Race = "Breton", Gender = "Male",
                Role = "Townsperson", Town = NpcLifeLive.town, Region = NpcLifeLive.region, Place = NpcLifeLive.town
            });
            p.Occupation = "carter";
            p.Status = "home";
            p.Age = 30;
            p.AgeDay = NpcWorldStore.Today();
            p.HomeKey = homeKey;
            p.HomeName = name + "'s house";
            return p;
        }

        const string WhatGiven = "an empty house of the council's is given to someone without a house, on the record";

        /// <summary>A finished council house with no owner and nobody in it, and one person without a house: the council gives it.</summary>
        static void CheckGiven()
        {
            TownSim ts = NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town);
            Project pr = null;
            NpcProfile roofless = null;
            try
            {
                TownState t = NpcWorldStore.Town(NpcLifeLive.region, NpcLifeLive.town);
                roofless = Make("987663|n2", "Check Roofless", 0);
                roofless.HomeName = "";
                // Reason: the council gives to the latest comer without a house or a spouse - that is this person.
                roofless.ArrivedDay = NpcWorldStore.Today() + 1000;
                pr = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.TownHouse, OwnerKey = "", OwnerName = "the council of " + NpcLifeLive.town,
                    Name = "the new houses of Checkrow", Status = "done", Progress = 100
                };
                // Reason: first in the list, so this is the house the council looks at first.
                ts.Projects.Insert(0, pr);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                bool given = NpcBuiltHomes.GiveEmpty(t, ts, folk);
                bool owner = pr.OwnerKey == roofless.Key && pr.OwnerName == roofless.Name;
                bool named = pr.Name == "Check's house" && roofless.HomeName == pr.Name;
                bool told = roofless.Memories != null && roofless.Memories.Exists(m => m != null && m.IndexOf("The council gave me a home of my own") >= 0);
                // Reason: the town keeps a short list of events - look for this one, do not count them.
                bool news = t.Events != null && t.Events.Exists(e => e != null && e.IndexOf(roofless.Name) >= 0 && e.IndexOf("stood empty") >= 0);
                // a second person without a house is not given the same house
                NpcProfile second = Make("987664|n2", "Other Roofless", 0);
                second.HomeName = "";
                second.ArrivedDay = NpcWorldStore.Today() + 2000;
                folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                NpcBuiltHomes.GiveEmpty(t, ts, folk);
                bool once = pr.OwnerKey == roofless.Key && second.HomeName != pr.Name;
                second.Status = "exiled";
                NpcLifeLive.Check(WhatGiven, given && owner && named && told && news && once,
                    "a finished council house without owner ('the new houses of Checkrow') and " + roofless.Name + ", who has no house: given=" + given +
                    ", the house's owner on record=" + pr.OwnerName + ", the house is now called '" + pr.Name + "', their home by name='" + roofless.HomeName +
                    "', remembers it=" + told + ", the town's events tell it=" + news + ", a second person is not given the same house=" + once);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(WhatGiven, false, ex.ToString());
            }
            // Reason: the made house and person do not stay in the town of this window.
            if (pr != null && ts != null && ts.Projects != null)
                ts.Projects.Remove(pr);
            if (roofless != null)
                roofless.Status = "exiled";
        }

        public static void Check()
        {
            CheckOwn();
            CheckGiven();
        }

        static void CheckOwn()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownSim ts = NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town);
                if (dir == null || ts == null || ts.Projects == null)
                {
                    NpcLifeLive.Say("the check on who a built house belongs to was NOT RUN - the town's list of buildings is not there");
                    return;
                }
                List<NpcProfile> folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                // 1. the town as it is
                int doors = 0, lived = 0;
                Project site = null;
                List<NpcProfile> family = null;
                foreach (Project pr in ts.Projects)
                {
                    BuildingSummary sum;
                    if (pr == null || pr.Status != "done" || pr.TemplateKey == 0 || (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse) ||
                        !dir.GetBuildingSummary(NpcSiteDoors.KeyOf(pr), out sum))
                        continue;
                    doors++;
                    List<NpcProfile> f = NpcBuiltHomes.Family(folk, pr);
                    if (f.Count == 0)
                        continue;
                    lived++;
                    // Reason: the try below says most at a house whose plan house has people of its own too.
                    bool both = folk.Exists(p => Alive(p) && p.HomeKey == pr.TemplateKey && NpcSiteDoors.BuiltOn(p, pr.TemplateKey, true) == null);
                    if (site == null || both)
                    {
                        site = pr;
                        family = f;
                    }
                }
                if (site == null)
                {
                    NpcLifeLive.Say("the check on who a built house belongs to was NOT RUN - no built house with a door and a living family here (" + doors + " built houses with a door)");
                    return;
                }
                List<int> free = NpcHomes.AllHouses(dir);
                int offered = free.FindAll(NpcSiteDoors.IsSiteKey).Count;
                List<NpcProfile> onDoor = folk.FindAll(p => Alive(p) && NpcSiteDoors.IsSiteKey(p.HomeKey));
                // 2. beds are counted per house: the plan's key holds two households
                int plan = site.TemplateKey, door = NpcSiteDoors.KeyOf(site);
                int onPlan = folk.FindAll(p => Alive(p) && p.HomeKey == plan).Count;
                int ofBuilt = folk.FindAll(p => Alive(p) && p.HomeKey == plan && NpcSiteDoors.BuiltOn(p, plan, true) == site).Count;
                NpcProfile one = family.Find(p => p.HomeKey == plan) ?? family[0];
                int counted = NpcHomes.Occupants(folk, plan), mates = NpcHomes.Housemates(folk, one);
                bool beds = counted == onPlan - ofBuilt && (one.HomeKey != plan || mates == ofBuilt);
                // 3. the try: a stranger and a relative of the family are put on the house's own door
                NpcProfile head = family.Find(f => f.Key == site.OwnerKey) ?? family[0];
                NpcProfile stranger = Make("987661|n2", "Check Lodger", door);
                NpcProfile cousin = Make("987662|n2", "Check Cousin", door);
                NpcProfileStore.SetRelation(cousin, "family", head.Name);
                bool before = NpcSiteDoors.LivesHere(stranger, door);
                folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                NpcBuiltHomes.Heal(folk, dir, ts);
                bool gone = !NpcSiteDoors.IsSiteKey(stranger.HomeKey) && !NpcSiteDoors.LivesHere(stranger, door) &&
                            stranger.HomeName != site.Name && NpcSiteDoors.BuiltOn(stranger, plan, true) == null;
                bool told = stranger.Memories != null && stranger.Memories.Exists(m => m != null && m.IndexOf(head.Name + "'s family") >= 0);
                bool stays = cousin.HomeKey == plan && cousin.HomeName == site.Name && NpcSiteDoors.LivesHere(cousin, door);
                // Reason: twenty people without a house ask for one - none may be sent to a built house.
                int sent = 0;
                for (int i = 0; i < 20; i++)
                {
                    NpcProfile asker = new NpcProfile { Name = "Check Asker " + i };
                    if (NpcSiteDoors.IsSiteKey(NpcHomes.FreeHouse(free, folk, asker)))
                        sent++;
                }
                string where = stranger.HomeKey == 0 ? "has no house now" : "lives at building " + stranger.HomeKey + " ('" + stranger.HomeName + "')";
                // Reason: the two made people do not stay in the town of this window.
                stranger.Status = "exiled";
                cousin.Status = "exiled";
                NpcLifeLive.Check(What, offered == 0 && onDoor.Count == 0 && beds && before && gone && told && stays && sent == 0,
                    doors + " built houses stand in the town's list of buildings, " + lived + " with a living family; in the list of houses to hand out: " + offered +
                    " of them (" + free.Count + " houses); people recorded on a built house's own door: " + onDoor.Count +
                    (onDoor.Count > 0 ? " (e.g. " + onDoor[0].Name + ")" : "") + "; '" + site.Name + "' (plan " + plan + ", door " + door + "): on the plan's key " + onPlan +
                    " people, " + ofBuilt + " of the built house; the plan's house counts " + counted + ", " + one.Name + "'s house counts " + mates +
                    " (right=" + beds + "); a stranger put on the door: lived there by the record=" + before + ", after the town's repair gone=" + gone + ", " + where +
                    ", remembers leaving=" + told + "; a relative of " + head.Name + " put on the door: stays as one of the household=" + stays +
                    " ('" + cousin.HomeName + "', key " + cousin.HomeKey + "); of 20 people asking for a free house, sent to a built house: " + sent);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
        }
    }
}
