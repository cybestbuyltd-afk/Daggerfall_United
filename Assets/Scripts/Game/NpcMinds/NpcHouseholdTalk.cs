// NPC Minds - prompt lines for the household: the home, who lives there, how they are related, where each one is now.
// Reason: the talk AI only got a spouse name and parent/child roles, so people could not name who they live with,
// where their spouse was, or that a stranger lodges with them. Everything here comes from the simulation.
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcHouseholdTalk
    {
        const int MaxShown = 6;

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Town))
                return;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            if (p.HomeKey == 0)
            {
                if (p.Home == NpcHomes.Homeless)
                    sb.Append("\nYou have no home of your own in town right now.");
                return;
            }
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            string mine = NpcHouseholds.HomeId(p, ts);
            string home = string.IsNullOrEmpty(p.HomeName) ? "your house" : p.HomeName;
            var mates = folk.FindAll(o => o != p && o.Status != "dead" && o.Status != "exiled" &&
                                          o.HomeKey == p.HomeKey && NpcHouseholds.HomeId(o, ts) == mine);
            sb.Append("\nYour home: ").Append(home).Append('.');
            if (mates.Count == 0)
                sb.Append(" You live there alone.");
            else
            {
                sb.Append(" Living there with you (the real household - name no others): ");
                for (int i = 0; i < mates.Count && i < MaxShown; i++)
                {
                    NpcProfile o = mates[i];
                    sb.Append(i > 0 ? "; " : "").Append(o.Name).Append(" (").Append(Tie(p, o, ts)).Append(", ").Append(Where(o)).Append(')');
                }
                sb.Append('.');
            }
            NpcProfile spouse = string.IsNullOrEmpty(p.Spouse) ? null : folk.Find(o => o.Name == p.Spouse && o != p);
            if (spouse != null && !mates.Contains(spouse))
                sb.Append(" Your spouse ").Append(spouse.Name).Append(" lives at ")
                  .Append(string.IsNullOrEmpty(spouse.HomeName) ? "another house" : spouse.HomeName).Append(" and is ")
                  .Append(Where(spouse)).Append('.');
            sb.Append('\n');
        }

        static string Tie(NpcProfile p, NpcProfile o, TownSim ts)
        {
            if (p.Spouse == o.Name || o.Spouse == p.Name)
                return "your spouse";
            if (NpcFamily.IsChildOf(o, p))
                return "your child" + (o.Age >= 0 ? ", " + o.Age : "");
            if (NpcFamily.IsChildOf(p, o))
                return "your parent";
            if (NpcFamily.IsKin(p, o))
                return "family";
            string lease = LeaseTie(ts, p, o);
            if (lease.Length > 0)
                return lease;
            if (!string.IsNullOrEmpty(o.Spouse) && KinOfSpouse(p, o))
                return "family by marriage";
            return "a lodger, not family";
        }

        static bool KinOfSpouse(NpcProfile p, NpcProfile o)
        {
            NpcProfile s = string.IsNullOrEmpty(p.Spouse) ? null : NpcProfileStore.FindByName(p.Region, p.Town, p.Spouse);
            return s != null && NpcFamily.IsKin(s, o);
        }

        static string LeaseTie(TownSim ts, NpcProfile p, NpcProfile o)
        {
            if (ts == null || ts.Leases == null)
                return "";
            foreach (string row in ts.Leases)
            {
                string[] f = row != null ? row.Split('|') : null;
                if (f == null || f.Length < 2)
                    continue;
                if (f[0] == p.Key && f[1] == o.Key)
                    return "rents a room from you";
                if (f[0] == o.Key && f[1] == p.Key)
                    return "your landlord";
            }
            return "";
        }

        /// <summary>Where this person really is right now, from their status and schedule slot.</summary>
        public static string Where(NpcProfile o)
        {
            if (o.Status == "away")
                return "away from town";
            if (o.Status == "injured")
                return "injured and resting";
            if (o.Status == "visiting")
                return "visiting another town";
            if (o.Status == "jailed")
                return "in jail";
            if (o.Status != "home")
                return o.Status;
            LifeState l = NpcSimStore.Life(o);
            string place = string.IsNullOrEmpty(l.Place) ? "" : " (" + l.Place + ")";
            switch (l.Activity)
            {
                case "asleep": return "asleep at home";
                case "home": return "at home";
                case "work": return "at work" + place;
                case "tavern": return "at the tavern" + place;
                case "temple": return "at the temple" + place;
                case "festival": return "at the festival";
            }
            return string.IsNullOrEmpty(l.Doing) ? "out in town" : l.Doing;
        }
    }
}
