// NPC Minds - the journal's People chapter: one entry per person the player has met, read from their saved profile.
// The first page says who they are and how they stand with the player; the pages after it hold everything else the
// records keep about them - how they tell the story, promises, every conversation the story log still has, the
// last words said, what they remember (only what the player may know), the town's record of them, their family
// and ties, their past as they told it, and the quests, plans and council matters that name them.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJournalPeople
    {
        const int ChatShown = 14, RecordShown = 60;

        public static void AddPeople(List<JEntry> all)
        {
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.TimesMet <= 0 || string.IsNullOrEmpty(p.Name) || p.Key.Contains("|past"))
                    continue;
                // Reason: the player's own citizen record (council seat, house) is not someone they met.
                if (NpcPlayerCouncil.IsPlayerKey(p.Key))
                    continue;
                bool gone = p.Status == "dead" || p.Status == "exiled";
                var e = new JEntry { Id = "person:" + p.Key, Cat = JCat.People, PersonKey = p.Key, Title = p.Name, Open = !gone };
                e.Location = p.Town + (string.IsNullOrEmpty(p.Region) ? "" : ", " + p.Region);
                e.Town = p.Town ?? "";
                string job = !string.IsNullOrEmpty(p.Occupation) ? p.Occupation : p.Role;
                e.Summary = NpcJournalText.Cap(job) + (string.IsNullOrEmpty(p.Town) ? "" : " of " + p.Town) + " - " + NpcJournalWorld.Feeling(p.Disposition);
                e.Description = string.IsNullOrEmpty(p.Bio) ? "You know little about them yet." : p.Bio;
                e.Source = "You met them " + p.TimesMet + (p.TimesMet == 1 ? " time" : " times");
                e.Confirm = "Known in person";
                e.EventDay = p.LastMetDay;
                e.Fact("Known as", p.Name + (string.IsNullOrEmpty(p.Race) ? "" : ", " + p.Race) + (string.IsNullOrEmpty(p.Gender) ? "" : ", " + p.Gender) + (p.Age > 0 ? ", " + p.Age + " years old" : ""));
                e.Fact("Work", NpcJournalText.Cap(job) + (p.HasShop && !string.IsNullOrEmpty(p.ShopName) ? " at " + p.ShopName : ""));
                e.Fact("Lives", string.IsNullOrEmpty(p.HomeName) ? "" : p.HomeName);
                e.Fact("Towards you", NpcJournalText.Cap(NpcJournalWorld.Feeling(p.Disposition)) + " (" + p.Disposition + " on a scale of -100 to 100)");
                e.Fact("Mood", p.Mood);
                e.Fact("Bond", p.Bond == "partner" ? "Your partner" : p.Bond == "sweetheart" ? "Your sweetheart" : "");
                e.Fact("Married to", p.Spouse);
                e.Fact("Where now", Where(p));
                e.Fact("Met", p.TimesMet + (p.TimesMet == 1 ? " time" : " times"));
                if (p.QuestsGiven > 0)
                    e.Fact("Work given to you", p.QuestsGiven + (p.QuestsGiven == 1 ? " job" : " jobs"));
                ActivePlan plan = NpcPlan.Of(p.Key);
                if (plan != null)
                    e.Fact("Plan with you", NpcJournalText.Cap(plan.Goal));
                e.Status = gone ? JStatus.Info : JStatus.Active;
                e.StatusText = p.Status == "dead" ? "Dead" : p.Status == "exiled" ? "Exiled" : Where(p) == "In town" ? "Known" : NpcJournalText.Cap(p.Status);
                NpcJournalData.Link("person", p.Name, e.Id);
                NpcProfile who = p;
                e.More = x => Fill(x, who);
                all.Add(e);
            }
        }

        static string Where(NpcProfile p)
        {
            switch (p.Status)
            {
                case "home": return "In town";
                case "away": return "Away" + (string.IsNullOrEmpty(p.AwayPlace) ? "" : " - " + p.AwayPlace);
                case "injured": return "Injured";
                case "jailed": return "In jail";
                case "hiding": return "In hiding";
                case "kidnapped": return "Taken captive";
                case "with_player": return "With you";
                case "dead": return "Dead";
                case "exiled": return "Exiled";
                default: return NpcJournalText.Cap(p.Status);
            }
        }

        /// <summary>Everything else the records hold about a person, gathered when their page is opened.</summary>
        static void Fill(JEntry e, NpcProfile p)
        {
            string first = NpcJournalText.First(p.Name);
            // Reason: their account and their memories are in their own words ("the stranger"), so they are not reworded.
            if (!string.IsNullOrEmpty(p.Story))
                e.Section("How " + first + " tells it", "Their own account of what passed between you, in their words.").Add("", NpcDays.Untagged(p.Story));
            Promises(e, p);
            Talks(e, p, first);
            LastWords(e, p, first);
            Memories(e, p, first);
            TownRecord(e, p);
            // Reason: D21 - what they can really do; the dead keep the skills they had.
            if (NpcEconomy.On)
                NpcSkillShow.Journal(e, p, first);
            Ties(e, p, first);
            Past(e, p, first);
            Shared(e, p);
        }

        static void Promises(JEntry e, NpcProfile p)
        {
            if (p.Promises == null || p.Promises.Count == 0)
                return;
            JSection s = e.Section("Promises", "What was promised between you, and whether it was kept.");
            foreach (NpcPromise pr in p.Promises)
                s.Add(NpcJournalText.WhenShort(pr.Day), (pr.By == "player" ? "You promised: " : "They promised: ") + pr.Text +
                    (pr.Done ? "  -  " + (string.IsNullOrEmpty(pr.Outcome) ? "settled" : pr.Outcome) : pr.DueDay > 0 ? "  -  due " + NpcDays.Spoken(pr.DueDay) : "  -  open"), NpcJournalData.IdOf("day", pr.Day.ToString()));
        }

        static void Talks(JEntry e, NpcProfile p, string first)
        {
            List<LogEntry> talks = NpcJournalDays.TalksWith(p.Name);
            if (talks.Count == 0)
                return;
            JSection s = e.Section("Your conversations", talks.Count + (talks.Count == 1 ? " conversation is" : " conversations are") + " still in the story log, newest first. Each opens its day.");
            for (int i = talks.Count - 1; i >= 0; i--)
            {
                LogEntry t = talks[i];
                string hour = NpcJournalText.Hour(t.Minute);
                // Reason: the line begins "You talked with Name (job)." - on this person's own page only the words matter.
                int dot = t.Text.IndexOf(". ", System.StringComparison.Ordinal);
                string said = dot > 0 && dot + 2 < t.Text.Length ? t.Text.Substring(dot + 2) : "You talked" + (t.Place.Length > 0 ? " in " + t.Place : "") + ".";
                s.Add(NpcDays.Label(t.Day) + (hour.Length > 0 ? ", " + hour : ""), said, NpcJournalData.IdOf("day", t.Day.ToString()));
            }
        }

        static void LastWords(JEntry e, NpcProfile p, string first)
        {
            if (p.Chat == null || p.Chat.Count == 0)
                return;
            // Reason: truth first - their chat also holds talk with neighbours ("Name: Name: words"); that was not said
            // to the player, so it gets a part of its own instead of standing under "between you".
            JSection s = null, folk = null;
            for (int i = Mathf.Max(0, p.Chat.Count - ChatShown); i < p.Chat.Count; i++)
            {
                string c = p.Chat[i] ?? "";
                int colon = c.IndexOf(": ", System.StringComparison.Ordinal);
                if (colon <= 0)
                    continue;
                string who = c.Substring(0, colon), said = c.Substring(colon + 2);
                if (who.StartsWith("("))
                {
                    // "(later): The talk ended; the player came back 3 days later." - only a pause that really was recorded
                    if (said.Contains("came back"))
                        (s ?? (s = e.Section(Between, BetweenNote))).Add("", "\u2014  " + said.Replace("the player", "you").Replace("The talk ended; ", "") + "  \u2014");
                    continue;
                }
                // Reason: talk between townsfolk that they joined is kept as "Name: Name: words" - the name once, as the speaker.
                if (said.StartsWith(who + ": ", System.StringComparison.Ordinal))
                    (folk ?? (folk = e.Section(first + " and the neighbours", "Their latest talk with other townsfolk, word for word - not said to you.")))
                        .Add(NpcJournalText.First(who), said.Substring(who.Length + 2));
                else
                    (s ?? (s = e.Section(Between, BetweenNote))).Add(who == "Player" ? "You" : NpcJournalText.First(who), said);
            }
        }

        const string Between = "The last words between you", BetweenNote = "The end of your latest talks, word for word.";

        static void Memories(JEntry e, NpcProfile p, string first)
        {
            var shown = new List<string>();
            // Reason: T7.08 - private memories (hidden gold, unspoken secrets) stay out of the player journal.
            foreach (string m in p.Memories)
                if (NpcLegible.PlayerFacing(p, m))
                    shown.Add(m);
            if (shown.Count == 0)
                return;
            JSection s = e.Section("What " + first + " remembers", "Of you, and of what the whole town knows. Newest first.");
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                int day;
                string text = NpcJournalText.Dated(shown[i], out day);
                s.Add(day >= 0 ? NpcDays.Label(day) : "", NpcDays.Untagged(text), day >= 0 ? NpcJournalData.IdOf("day", day.ToString()) : "");
            }
            if (p.SecretKnown && !string.IsNullOrEmpty(p.Secret))
                e.Section("Their secret", "You learned it" + (p.SecretOut ? ", and you spread it around town." : "; the town does not know.")).Add("", NpcJournalText.Cap(p.Secret));
        }

        /// <summary>The town-journal events that name them, newest first.</summary>
        static void TownRecord(JEntry e, NpcProfile p)
        {
            List<JEntry> named = NpcJournalData.All.FindAll(x => x.Cat == JCat.Events && x.People.Contains(p.Name));
            if (named.Count == 0)
                return;
            named.Sort((a, b) => Day(b) != Day(a) ? Day(b).CompareTo(Day(a)) : b.Minute.CompareTo(a.Minute));
            int n = Mathf.Min(named.Count, RecordShown);
            JSection s = e.Section("In the town's record", named.Count + (named.Count == 1 ? " event names" : " events name") + " them" +
                (n < named.Count ? "; the newest " + n + " are listed - search their name in Events & Reports for the rest." : ". Each opens the event."));
            for (int i = 0; i < n; i++)
                s.Add(NpcDays.Label(Day(named[i])), named[i].Title, named[i].Id);
        }

        static int Day(JEntry e) { return e.EventDay >= 0 ? e.EventDay : e.Received; }

        static void Ties(JEntry e, NpcProfile p, string first)
        {
            JSection s = e.Section("Family, home and ties");
            if (!string.IsNullOrEmpty(p.Spouse))
                s.Add("Married to", p.Spouse, NpcJournalData.IdOf("person", p.Spouse));
            foreach (string r in p.Relations)
            {
                int colon = r.IndexOf(": ", System.StringComparison.Ordinal);
                if (colon <= 0 || r.StartsWith("spouse"))
                    continue;
                string name = r.Substring(colon + 2);
                s.Add(NpcJournalText.Cap(r.Substring(0, colon)), name, NpcJournalData.IdOf("person", name));
            }
            s.Add("Home", p.HomeName);
            s.Add("Works at", !string.IsNullOrEmpty(p.WorkName) ? p.WorkName : p.WorkPlace);
            NpcProfile boss = string.IsNullOrEmpty(p.EmployerKey) ? null : NpcProfileStore.FindByKey(p.EmployerKey);
            if (boss != null)
                s.Add("Works for", boss.Name, NpcJournalData.IdOf("person", boss.Name));
            s.Add("Belongs to", p.Guild);
            if (!string.IsNullOrEmpty(p.Town))
                s.Add("Town", p.Town + (string.IsNullOrEmpty(p.Region) ? "" : ", " + p.Region), NpcJournalData.IdOf("town", p.Region + "|" + p.Town));
            if (s.Lines.Count == 0)
                e.Sections.Remove(s);
        }

        static void Past(JEntry e, NpcProfile p, string first)
        {
            bool newcomer = !string.IsNullOrEmpty(p.Origin);
            if ((p.Past == null || p.Past.Count == 0) && !newcomer)
                return;
            JSection s = e.Section(first + "'s past", "As they told it to you.");
            if (newcomer)
                s.Add("Came from", p.Origin + (string.IsNullOrEmpty(p.CameFor) ? "" : " - to " + p.CameFor));
            if (p.Past != null)
                foreach (string line in p.Past)
                    s.Add("", NpcJournalText.Clean(line));
        }

        /// <summary>Quests, plans, leads, council matters and finished entries that name them.</summary>
        static void Shared(JEntry e, NpcProfile p)
        {
            List<JEntry> rows = NpcJournalData.All.FindAll(x => x.Cat != JCat.Events && x.Cat != JCat.People && x.Cat != JCat.Days && x.People.Contains(p.Name));
            if (rows.Count == 0)
                return;
            JSection s = e.Section("Matters that name them", "Quests, plans, leads and council matters. Each opens its entry.");
            foreach (JEntry x in rows)
                s.Add(Short(x.Cat), x.Title + "  (" + NpcJournalText.Label(x) + ")", x.Id);
        }

        static string Short(JCat c)
        {
            switch (c)
            {
                case JCat.Quests: return "Quest";
                case JCat.Plans: return "Plan";
                case JCat.Leads: return "Lead";
                case JCat.City: return "Council";
                default: return "History";
            }
        }
    }
}
