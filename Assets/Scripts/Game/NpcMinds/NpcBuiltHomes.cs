// NPC Minds - a house the town built is the home of the family it was built for.
// Reason: a built house stands in the town's list of buildings under a door key of its own, while its family is
// recorded on the key of the plan it borrowed. Counted by key alone the house looked empty, so the town gave it to
// somebody else as "a house of their own": a stranger stood in the family's rooms and called the place by their
// own name. The free-house list no longer holds built houses (NpcHomes.AllHouses); this file moves the people who
// were already recorded on such a door - kin and the house's own people stay, the others find another roof.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcBuiltHomes
    {
        public static int LastKept, LastJoined, LastMoved, LastHomeless;

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        static bool IsHouse(Project pr)
        {
            return pr != null && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse);
        }

        /// <summary>The living people this built house is the home of: its owner and whoever is recorded on its plan under its name.</summary>
        public static List<NpcProfile> Family(List<NpcProfile> folk, Project site)
        {
            var family = new List<NpcProfile>();
            if (folk == null || site == null)
                return family;
            foreach (NpcProfile p in folk)
                if (Alive(p) && ((!string.IsNullOrEmpty(site.OwnerKey) && p.Key == site.OwnerKey) ||
                                 (p.HomeKey != 0 && p.HomeKey == site.TemplateKey && NpcSiteDoors.BuiltOn(p, site.TemplateKey, true) == site)))
                    family.Add(p);
            return family;
        }

        /// <summary>
        /// Once a day: a finished house of the council's that has no owner and stands empty is given to someone
        /// without a house, the way the first of the new houses is given the day they are finished.
        /// Reason: such a house used to be filled only by accident (its door stood in the list of free houses, and
        /// whoever took it was never its owner); now the council gives it, on the record. True when one was given.
        /// </summary>
        public static bool GiveEmpty(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || ts.Projects == null || folk == null)
                return false;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || !IsHouse(pr) || !string.IsNullOrEmpty(pr.OwnerKey))
                    continue;
                // Reason: somebody may live there by the house's name alone - its key is known only once it was shown.
                if (Family(folk, pr).Count > 0 || (!string.IsNullOrEmpty(pr.Name) && folk.Exists(p => Alive(p) && p.HomeName == pr.Name)))
                    continue;
                NpcProfile who = NpcPublicWorks.NewHouseholder(folk);
                if (who == null)
                    return false;
                string was = pr.Name ?? "";
                pr.OwnerKey = who.Key;
                pr.OwnerName = who.Name;
                pr.Name = NpcSiteModel.HomeName(pr);
                NpcProfileStore.AddMemory(who, "The council gave me a home of my own: " + pr.Name + ".");
                NpcFeelings.Feel(who, 25, 0, -5, -10, 0, "I have a home of my own");
                NpcProperty.MoveIn(pr, ts);
                NpcWorldStore.AddEvent(t, "The council of " + t.Town + " gave " + who.Name + " a house that stood empty" +
                                          (was != "" && was != pr.Name ? ", one of " + was : "") + " - it is " + pr.Name + " now.");
                NpcSimStore.MarkDirty();
                NpcProfileStore.MarkDirty();
                return true;
            }
            return false;
        }

        /// <summary>True when this person is recorded on a built house's own door without being of its household.</summary>
        public static bool Stranger(NpcProfile p, Project site, List<NpcProfile> family, TownSim ts)
        {
            if (p == null || site == null || family == null || family.Count == 0)
                return false;
            if (!string.IsNullOrEmpty(site.OwnerKey) && p.Key == site.OwnerKey)
                return false;
            if (NpcResidence.HasLease(ts, p.Key))
                return false;
            return !family.Exists(f => f != p && NpcFamily.IsKin(p, f));
        }

        /// <summary>
        /// Everybody recorded on the own door key of a finished built house is put right: the house's own people
        /// and their kin take the record the family carries (plan key + the house's name); a house nobody else
        /// lives in is theirs the same way; anybody else leaves for kin, a free house, or the street.
        /// Returns how many records changed.
        /// </summary>
        public static int Heal(List<NpcProfile> folk, BuildingDirectory dir, TownSim ts)
        {
            LastKept = LastJoined = LastMoved = LastHomeless = 0;
            if (folk == null || dir == null || ts == null || ts.Projects == null)
                return 0;
            var leaving = new List<NpcProfile>();
            var left = new Dictionary<NpcProfile, string>();
            var families = new Dictionary<int, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || !NpcSiteDoors.IsSiteKey(p.HomeKey) || NpcRomance.IsBonded(p))
                    continue;
                Project site = NpcSiteDoors.Find(ts, p.HomeKey);
                // Reason: a door of no finished house is no home at all - NpcHouseholds' own repair deals with that.
                if (site == null || site.Status != "done" || !IsHouse(site) || site.TemplateKey == 0)
                    continue;
                // Reason: who the house belongs to is read once, before anybody recorded on its door is moved.
                List<NpcProfile> family;
                if (!families.TryGetValue(site.Id, out family))
                {
                    family = Family(folk, site);
                    families[site.Id] = family;
                }
                if (!Stranger(p, site, family, ts))
                {
                    p.HomeKey = site.TemplateKey;
                    p.HomeName = site.Name ?? "";
                    LastKept++;
                    continue;
                }
                NpcProfile head = family.Find(f => f.Key == site.OwnerKey) ?? family[0];
                left[p] = (string.IsNullOrEmpty(site.Name) ? "the house" : site.Name) + ", the home of " + head.Name + "'s family";
                leaving.Add(p);
                NpcHomes.ClearHome(p);
            }
            // Reason: grown people first - a child then follows the parent to the new roof instead of taking a house alone.
            leaving.Sort((a, b) => (a.Occupation == "child" ? 1 : 0).CompareTo(b.Occupation == "child" ? 1 : 0));
            List<int> houses = NpcHomes.AllHouses(dir);
            foreach (NpcProfile p in leaving)
            {
                if (p.Occupation == "child")
                {
                    // Reason: a child without a parent's roof is left to the town's own care for children (SoftKids).
                    NpcProfile parent = NpcHomes.AmongParents(p, folk);
                    if (parent != null && !NpcSiteDoors.IsSiteKey(parent.HomeKey))
                    {
                        p.HomeKey = parent.HomeKey;
                        p.HomeName = parent.HomeName ?? "";
                        p.Home = "";
                        NpcSimStore.Life(p).Home = "";
                        LastJoined++;
                    }
                    else
                        LastHomeless++;
                    continue;
                }
                NpcProfile kin = NpcHomes.AmongKinHosts(p, folk);
                if (kin != null && !NpcSiteDoors.IsSiteKey(kin.HomeKey) && NpcHomes.TryJoinKin(folk, p))
                {
                    NpcProfileStore.AddMemory(p, "I moved out of " + left[p] + ".");
                    LastJoined++;
                    continue;
                }
                int free = NpcHomes.FreeHouse(houses, folk, p);
                if (free != 0)
                {
                    NpcHomes.Take(p, free);
                    NpcProfileStore.AddMemory(p, "I moved out of " + left[p] + ", to another house in town.");
                    LastMoved++;
                }
                else
                {
                    NpcProfileStore.AddMemory(p, "I had to leave " + left[p] + ". I have no house of my own now.");
                    LastHomeless++;
                }
            }
            int changed = LastKept + LastJoined + LastMoved + LastHomeless;
            if (changed > 0)
            {
                NpcProfileStore.MarkDirty();
                Debug.Log("NPC Minds built homes " + ts.Town + ": on a built house's own door " + changed + " - of the household " + LastKept +
                          ", joined kin " + LastJoined + ", moved to a free house " + LastMoved + ", without a house " + LastHomeless);
            }
            return changed;
        }
    }
}
