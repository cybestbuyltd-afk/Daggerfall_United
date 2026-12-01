// NPC Minds - council talk lines (split from NpcCouncil so that file stays under 500 lines).
using System.Text;

namespace NpcMinds
{
    public static class NpcCouncilTalk
    {
        /// <summary>Prompt line for councillors and for anyone asked about the town's government.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            // Reason: talk truth - even before seats fill, the town really holds elections (T8.04b).
            sb.Append("How ").Append(p.Town).Append(" chooses its council: the townsfolk vote in elections. ")
              .Append("Voters favour honesty, deeds and standing over gold; a term lasts about a year, ")
              .Append("and corruption can force an early election.\n");
            if (ts.ElectedDay >= 0)
                sb.Append("The last council election was ").Append(NpcDays.Spoken(ts.ElectedDay)).Append(".\n");
            if (ts.NextElectionDay >= 0)
                sb.Append("The next council election is due ").Append(NpcDays.Spoken(ts.NextElectionDay)).Append(".\n");
            if (ts.Council.Count == 0)
            {
                sb.Append("No councillors sit yet - the election has not seated anyone.\n");
                return;
            }
            sb.Append("The council of ").Append(p.Town).Append(": ").Append(NpcCouncil.Names(ts))
              .Append(ts.Council.Contains(p.Key) ? " - you sit on it" : "").Append(".\n");
            // Reason: fuller polity - talk can name each councillor's office standing (0-100).
            foreach (string k in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(k);
                if (c == null) continue;
                sb.Append(c.Name).Append("'s standing with the voters: ").Append(NpcOfficial.OfficeRep(c))
                  .Append(" (").Append(NpcOfficial.Conduct(c)).Append(")");
                string plat = NpcPolitics.PlatformOf(c);
                if (plat.Length > 0)
                    sb.Append("; stands for ").Append(plat);
                sb.Append(".\n");
            }
            // Reason: keep-improve-68 - hall hours are real when the town hall stands.
            if (NpcHallSession.HasHall(ts))
                sb.Append("The council sits in ").Append(NpcHallSession.HallName(ts))
                  .Append(" each day from ").Append(NpcHallSession.OpenHour).Append(":00 to ")
                  .Append(NpcHallSession.CloseHour).Append(":00; townsfolk may bring proposals there.\n");
            if (ts.PlayerStandDay >= 0)
                sb.Append("The stranger filed to stand for the next election (")
                  .Append(NpcDays.Spoken(ts.NextElectionDay)).Append(") promising ").Append(ts.PlayerPlatform).Append(".\n");
            if (ts.Council.Exists(NpcPlayerCouncil.IsPlayerKey))
                sb.Append(NpcPlayerCouncil.PlayerName()).Append(" sits on the council of ").Append(p.Town).Append(".\n");
            // Reason: finished works the council really built - talk must not invent halls that are not done.
            string built = NpcPublicWorks.BuiltList(ts);
            if (built.Length > 0)
                sb.Append("Public works the council finished: ").Append(built).Append(".\n");
            CouncilMotion last = ts.Motions.Count > 0 ? ts.Motions[ts.Motions.Count - 1] : null;
            if (last != null)
            {
                string st = last.Status == "open" ? "still to be decided"
                    : last.Status == "saving" ? "setting coin aside (" + last.Saved + " of " + last.Cost + " gold)"
                    : last.Status;
                sb.Append("Latest council matter: ").Append(last.Text).Append(" - ").Append(st).Append(".\n");
            }
        }
    }
}
