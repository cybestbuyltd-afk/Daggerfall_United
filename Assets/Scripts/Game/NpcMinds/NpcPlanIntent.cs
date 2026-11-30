// NPC Minds - what the AI understood the player asks of it. Word matching misses typos and odd phrasing
// ("brink them", "head over there w/o me"); the AI reads meaning, so its "intent" is turned into plain words the
// plan shaping already understands. Without an intent (offline, small models) the player's own words still work.
using System.Text;

namespace NpcMinds
{
    public class PlanIntent
    {
        public bool Agreed;          // the NPC accepts what is asked
        public bool Alone;           // the player wants them to go WITHOUT the player
        public string Place = "";    // where they go
        public int Bring;            // people they bring back, 0-3
        public string MeetPlace = "";
        public int MeetHour = -1;
        public string After = "";    // name of someone whose task with the player must finish first
    }

    public static class NpcPlanIntent
    {
        /// <summary>The player's words plus what the AI understood they mean.</summary>
        public static string Heard(NpcReply r, string playerLine)
        {
            PlanIntent i = r.Intent;
            if (i == null)
                return playerLine ?? "";
            var sb = new StringBuilder(playerLine ?? "");
            if (i.Alone)
                sb.Append(". Go yourself, alone");
            if (i.Bring > 0)
                sb.Append(", bring them");
            if (i.After.Length > 0)
                sb.Append(". Once ").Append(i.After).Append(" is done");
            return sb.ToString();
        }

        /// <summary>The NPC's words plus what the AI says it agreed to.</summary>
        public static string Said(NpcReply r)
        {
            PlanIntent i = r.Intent;
            string say = r.Say ?? "";
            if (i == null || !i.Agreed)
                return say;
            var sb = new StringBuilder(say);
            if (i.Place.Length > 0)
                sb.Append(" I will go to ").Append(i.Place).Append(i.Alone ? " alone." : ".");
            if (i.MeetPlace.Length > 0)
            {
                sb.Append(" We meet at ").Append(i.MeetPlace);
                if (i.MeetHour >= 0)
                    sb.Append(" at ").Append(i.MeetHour.ToString("00")).Append(":00");
                sb.Append('.');
            }
            return sb.ToString();
        }

        /// <summary>Words for the queue: the plan waits for the one named in "after".</summary>
        public static string AfterHint(NpcReply r)
        {
            return r.Intent != null && r.Intent.After.Length > 0 ? " once " + r.Intent.After + " is done" : "";
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append("intent: fill ONLY when the player asks you to go, fetch, gather, meet or do something; read what they MEAN, even with typos. ")
              .Append("agreed = you accept; alone = they want you to go WITHOUT them; place = exact name from your places list where you go; ")
              .Append("bring = how many people you bring back (0-3); meet_place + meet_hour (0-23, -1 unknown) = where and when you meet them after; ")
              .Append("after = the name of someone whose task with the player must be finished first, else empty.\n")
              .Append("A task YOU think up for the player is only an offer: ask if they will do it and wait for their yes - never say it has begun.\n");
        }
    }
}
