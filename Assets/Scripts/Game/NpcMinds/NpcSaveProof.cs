// NPC Minds - proof that the NPC world follows the game save (used by the unattended "-npcproof" test runs).
// Mark() changes all four stores the way play does and writes them to disk like the background saver; Report() says
// which marks are still there. A mark made before a save must survive loading it; one made after must be gone.
using System;
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcSaveProof
    {
        const string Key = "proof|save|person";
        const string Region = "Proof", Town = "Proofton";

        /// <summary>One talk-like change in each store, tagged, then all four written to disk.</summary>
        public static void Mark(string tag)
        {
            NpcProfile p = NpcProfileStore.FindByKey(Key);
            if (p == null)
                p = NpcProfileStore.PutNew(new NpcProfile
                {
                    Key = Key, Name = "Proof Person", Race = "Breton", Gender = "female", Role = "townsperson",
                    Town = Town, Region = Region, Bio = "", Personality = "quiet and observant", Goal = "", Secret = ""
                });
            p.TimesMet++;
            p.LastMetDay = NpcProfileStore.CurrentDay();
            p.LastMetMinute = NpcProfileStore.CurrentMinute();
            p.Disposition -= 25;
            p.Anger = 80;
            p.AngerWhy = "insult " + tag;
            NpcMemory.Note(p, "The stranger insulted me, mark " + tag + ".", "self", 100, "", Town);
            NpcProfileStore.AddChat(p, "Player", "insult mark " + tag);
            NpcProfileStore.MarkDirty();

            NpcWorldStore.AddDeed("proof mark " + tag);
            NpcWorldStore.World.News.Add(Region + "|" + Town + "|proof mark " + tag);

            TownSim ts = NpcSimStore.Town(Region, Town);
            ts.History.Add(NpcWorldStore.Today() + "|deed|proof mark " + tag + "|");
            ts.Purse = Math.Max(0, ts.Purse) + 100;
            NpcSimStore.MarkDirty();

            NpcHabits.State.Habits.Add(new ActionTemplate { Id = "proof-" + tag, OwnerKey = Key, Region = Region, Town = Town,
                                                            Situation = "proof mark " + tag });
            NpcHabits.MarkDirty();

            // Reason: the background saver writes dirty stores within three minutes; the test must not wait for it.
            NpcProfileStore.SnapshotPath();
            NpcWorldStore.SnapshotPath();
            NpcSimStore.SnapshotPath();
            NpcHabits.SnapshotPath();
        }

        /// <summary>Which of the given marks ("A,B,C") each store still holds, on one line.</summary>
        public static string Report(string tags)
        {
            string[] all = (tags ?? "").Split(',');
            NpcProfile p = NpcProfileStore.FindByKey(Key);
            TownSim ts = NpcSimStore.State.Towns.Find(x => x.Region == Region && x.Town == Town);
            var sb = new StringBuilder();
            sb.Append("world='").Append(NpcProfileStore.WorldId ?? "").Append("' folk=").Append(NpcProfileStore.All().Count);
            sb.Append(" memory=").Append(Have(all, p != null ? p.Memories : null));
            sb.Append(" talk=").Append(Have(all, p != null ? p.Chat : null));
            sb.Append(" met=").Append(p != null ? p.TimesMet : 0);
            sb.Append(" opinion=").Append(p != null ? p.Disposition : 0);
            sb.Append(" anger=").Append(p != null ? p.Anger : 0);
            sb.Append(" deeds=").Append(Have(all, NpcWorldStore.World.Deeds));
            sb.Append(" news=").Append(Have(all, NpcWorldStore.World.News));
            sb.Append(" town=").Append(Have(all, ts != null ? ts.History : null));
            sb.Append(" purse=").Append(ts != null ? ts.Purse : 0);
            var habits = new List<string>();
            foreach (ActionTemplate h in NpcHabits.State.Habits)
                if (h.OwnerKey == Key)
                    habits.Add(h.Situation);
            sb.Append(" habits=").Append(Have(all, habits));
            return sb.ToString();
        }

        /// <summary>True when every store holds exactly the marks in "want" (e.g. "A") out of "tags".</summary>
        public static bool Holds(string tags, string want)
        {
            string r = Report(tags);
            foreach (string store in new[] { "memory", "talk", "deeds", "news", "town", "habits" })
                if (r.IndexOf(" " + store + "=" + (want.Length > 0 ? want : "-") + " ", StringComparison.Ordinal) < 0 &&
                    !r.EndsWith(" " + store + "=" + (want.Length > 0 ? want : "-"), StringComparison.Ordinal))
                    return false;
            return true;
        }

        /// <summary>What this game's NPC world holds, on one line - to compare one game with another.</summary>
        public static string Summary()
        {
            WorldState w = NpcWorldStore.World;
            int met = 0, memories = 0, talk = 0, journal = 0;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.TimesMet > 0) met++;
                memories += p.Memories.Count;
                talk += p.Chat.Count;
            }
            foreach (TownState t in w.Towns)
                journal += t.Journal.Count;
            SimState s = NpcSimStore.State;
            return "world='" + (NpcProfileStore.WorldId ?? "") + "' files='" + NpcProfileStore.StoreName() + "' day=" + NpcDays.Today +
                   " folk=" + NpcProfileStore.All().Count + " met=" + met + " memories=" + memories + " talk=" + talk +
                   " towns=" + w.Towns.Count + " journal=" + journal + " log=" + w.StoryLog.Count + " deeds=" + w.Deeds.Count +
                   " chapters=" + w.Book.Count + " news=" + w.News.Count + " failed=" + w.QuestsFailed +
                   " simTowns=" + s.Towns.Count + " simPeople=" + s.People.Count + " habits=" + NpcHabits.State.Habits.Count;
        }

        /// <summary>"" when this game has only just begun: day 1, nobody met, nothing remembered, nothing from before today.</summary>
        public static string NotFresh()
        {
            WorldState w = NpcWorldStore.World;
            int today = NpcProfileStore.CurrentDay();
            var why = new List<string>();
            if (NpcDays.Today != 1) why.Add("it is day " + NpcDays.Today);
            if (string.IsNullOrEmpty(NpcProfileStore.WorldId)) why.Add("the world has no id");
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.TimesMet > 0 || p.Memories.Count > 0 || p.Chat.Count > 0 || (p.LastMetDay >= 0 && p.LastMetDay < today))
                {
                    why.Add(p.Name + " is known from before");
                    break;
                }
            foreach (LogEntry e in NpcStoryLog.OfKind(null))
                if (e.Day != today)
                {
                    why.Add("the story log holds day " + e.Day);
                    break;
                }
            foreach (TownState t in w.Towns)
                foreach (string line in t.Journal)
                    if (NpcTownJournal.Day(line) != today && !why.Contains("a town journal holds another day"))
                        why.Add("a town journal holds another day");
            if (w.Book.Count > 0) why.Add(w.Book.Count + " chapters");
            if (w.Deeds.Count > 0) why.Add("deeds: " + w.Deeds[0]);
            if (w.QuestsFailed > 0 || w.QuestsDone > 0 || w.KillCount > 0) why.Add("a record of quests or kills");
            if (w.Plans.Count > 0 || w.Sagas.Count > 0 || w.Leads.Count > 0 || w.Nemeses.Count > 0) why.Add("plans, stories, leads or enemies");
            if (NpcHabits.State.Habits.Count > 0) why.Add("habits");
            return string.Join("; ", why.ToArray());
        }

        /// <summary>The four store files of this game, for a test to remove its own world afterwards.</summary>
        public static string[] Files()
        {
            return new[] { NpcProfileStore.FilePath, NpcWorldStore.FilePath, NpcSimStore.FilePath, NpcHabits.FilePath };
        }

        static string Have(string[] tags, List<string> lines)
        {
            string found = "";
            foreach (string tag in tags)
            {
                if (tag.Length == 0 || lines == null)
                    continue;
                if (lines.Exists(x => x != null && x.IndexOf("mark " + tag, StringComparison.Ordinal) >= 0))
                    found += tag;
            }
            return found.Length > 0 ? found : "-";
        }
    }
}
