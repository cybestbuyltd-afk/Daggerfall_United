// NPC Minds - leads that come out of the living world (Living World: Life Quest).
// The pack turns what the world did into quest leads. Here the town's own people carry them: when a company
// comes back beaten from a guild contract, each survivor knows first-hand what holds that dungeon. It is their
// own news; told to the player it becomes a real lead (NpcOwnNews -> NpcLeads), and the creatures are really
// in that dungeon. A burgled neighbour's plea for the thief is the other thread (NpcNightCrime -> NpcNeeds).
using System.Collections.Generic;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcWorldLeads
    {
        const string Mark = "you were there with ";

        /// <summary>A company came back beaten: the survivors now know what holds the place. Returns how many carry the lead.</summary>
        public static int Beaten(string company, string guild, string place, List<NpcProfile> who, int day)
        {
            NpcWorldPlaces.Place d = NpcWorldPlaces.ByName(place);
            if (d == null || who == null)
                return 0;
            MobileTypes type; string label; int count;
            NpcLeads.FoesFor(d.Kind, out type, out label, out count);
            int n = 0;
            foreach (NpcProfile p in who)
            {
                if (p == null || p.Status == "dead")
                    continue;
                p.OwnNewsKind = "foes";
                p.OwnNewsPlace = d.Name;
                p.OwnNewsType = (int)type;
                p.OwnNewsCount = count;
                p.OwnNewsTold = false;
                p.OwnNewsDay = day;
                p.OwnNews = Mark + company + " when " + label + " beat you back at " + d.Name + " (" + d.Kind + ", " + NpcWorldPlaces.Far(d.Distance) + " " + d.Way +
                            "). The contract of the " + guild + " there was not kept, and " + label + " still hold the place.";
                n++;
            }
            if (n > 0)
                NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H311", "world lead", "{\"company\":" + NpcHandover.Q(company) + ",\"place\":" + NpcHandover.Q(d.Name) + ",\"foes\":" + NpcHandover.Q(label) + ",\"carriers\":" + n + "}");
            // #endregion
            return n;
        }

        /// <summary>Whether this person's own news is such a lead.</summary>
        public static bool Carries(NpcProfile p)
        {
            return p != null && !string.IsNullOrEmpty(p.OwnNews) && p.OwnNews.StartsWith(Mark);
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            TownSim ts = NpcSimStore.Town(region, town);
            if (folk == null || ts == null)
                return "no town";
            string carriers = "", pleas = "";
            int open = 0;
            foreach (NpcProfile p in folk)
            {
                if (Carries(p))
                    carriers += (carriers.Length > 0 ? "; " : "") + p.Name + " -> " + p.OwnNewsPlace + (p.OwnNewsTold ? " (told)" : "");
                if (NpcNeeds.Has(p) && p.NeedKind == "bounty" && (p.NeedText ?? "").StartsWith("A thief took"))
                    pleas += (pleas.Length > 0 ? "; " : "") + p.Name;
            }
            foreach (string l in NpcWorldStore.World.Leads)
                if (l.StartsWith(region + "|") && l.EndsWith("|open"))
                    open++;
            string out_ = "";
            foreach (Company c in ts.Companies)
                if (c.Place.Length > 0)
                {
                    NpcWorldPlaces.Place d = NpcWorldPlaces.ByName(c.Place);
                    out_ += (out_.Length > 0 ? "; " : "") + c.Name + " at " + c.Place + (d != null ? " (" + d.Kind + ", a real place)" : " (not found on the map)");
                }
            return "ok=True companies out: " + (out_.Length > 0 ? out_ : "none") + " | carry a lead from a lost contract: " + (carriers.Length > 0 ? carriers : "nobody") +
                   " | pleas after a burglary: " + (pleas.Length > 0 ? pleas : "none") + " | open leads the player was told in " + region + ": " + open;
        }
    }
}