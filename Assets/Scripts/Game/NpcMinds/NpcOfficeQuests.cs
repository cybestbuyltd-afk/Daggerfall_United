// NPC Minds - the game's own running quests that one standing person is part of: the tasks they gave
// (they are the questor) and the tasks that send the player to them. Read from the quest machine, nothing made up.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;

namespace NpcMinds
{
    public class OfficeQuest
    {
        public Quest Quest;
        public bool Questor;        // this person gave the task
        public string Title = "";
        public string Giver = "";   // who gave it, when it was somebody else
        public string Latest = "";  // the latest entry of the player's quest log for it
        public string Told = "";    // the giver's own words of the game when offering it and when it was taken
        public int HoursLeft = -1;  // least running clock, -1 when none runs
    }

    public static class NpcOfficeQuests
    {
        /// <summary>Every running quest of the game this person has a part in.</summary>
        public static List<OfficeQuest> For(StaticNPC npc)
        {
            var list = new List<OfficeQuest>();
            QuestMachine qm = QuestMachine.Instance;
            if (qm == null || npc == null)
                return list;
            Quest placedFor = null;
            QuestResourceBehaviour qrb = npc.GetComponent<QuestResourceBehaviour>();
            if (qrb != null && qrb.TargetResource != null)
                placedFor = qrb.TargetResource.ParentQuest;
            foreach (ulong uid in qm.GetAllActiveQuests())
            {
                Quest q = qm.GetQuest(uid);
                if (q == null || q.QuestComplete)
                    continue;
                bool part = q == placedFor, questor = false;
                string giver = "";
                QuestResource[] people = q.GetAllResources(typeof(Person));
                if (people != null)
                    foreach (QuestResource r in people)
                    {
                        Person person = r as Person;
                        if (person == null)
                            continue;
                        bool same = qm.IsNPCDataEqual(person.QuestorData, npc.Data) ||
                                    (person.IsIndividualNPC && npc.Data.factionID != 0 && person.FactionData.id == npc.Data.factionID);
                        if (same)
                        {
                            part = true;
                            questor |= person.IsQuestor;
                        }
                        else if (person.IsQuestor && !string.IsNullOrEmpty(person.DisplayName))
                            giver = person.DisplayName;
                    }
                if (!part)
                    continue;
                var held = new OfficeQuest { Quest = q, Questor = questor, Giver = questor ? "" : giver };
                held.Title = string.IsNullOrEmpty(q.DisplayName) ? "a task" : q.DisplayName;
                held.Latest = LatestLog(q);
                // Reason: the log is written a moment after the task is taken; what the giver said in offering it is known at once.
                if (questor)
                    held.Told = Told(q);
                held.HoursLeft = HoursLeft(q);
                list.Add(held);
            }
            return list;
        }

        /// <summary>True when a running quest of the person the player is talking with says this word (its offer or its log).</summary>
        public static bool Backs(NpcProfile p, string word)
        {
            Office o = NpcOffice.Live(p);
            if (o == null || string.IsNullOrEmpty(word))
                return false;
            foreach (OfficeQuest q in For(o.Npc))
                if ((q.Told + " " + q.Latest + " " + q.Title).ToLowerInvariant().Contains(word))
                    return true;
            return false;
        }

        /// <summary>The game's own words of the task this person gave, clipped for a prompt line.</summary>
        public static string ToldOf(StaticNPC npc)
        {
            var sb = new StringBuilder();
            foreach (OfficeQuest q in For(npc))
            {
                if (!q.Questor)
                    continue;
                string text = q.Told.Length > 0 ? q.Told : q.Latest;
                if (text.Length == 0)
                    continue;
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(text);
            }
            return NpcProfileStore.Clip(sb.ToString(), 420);
        }

        public static bool IsQuestor(StaticNPC npc)
        {
            foreach (OfficeQuest q in For(npc))
                if (q.Questor)
                    return true;
            return false;
        }

        public static bool Involves(StaticNPC npc)
        {
            return For(npc).Count > 0;
        }

        /// <summary>True when the sentence is the game's own wording of a task this person gave, so a name check must not cut it.</summary>
        public static bool Quotes(NpcProfile p, string sentence)
        {
            Office o = NpcOffice.Live(p);
            if (o == null || o.Npc == null || string.IsNullOrEmpty(sentence))
                return false;
            string told = ToldOf(o.Npc);
            if (told.Length == 0)
                return false;
            string bit = sentence.Trim();
            if (bit.Length > 48)
                bit = bit.Substring(0, 48);
            return bit.Length >= 12 && told.IndexOf(bit, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string LatestLog(Quest q)
        {
            string last = "";
            try
            {
                Quest.LogEntry[] log = q.GetLogMessages();
                if (log != null)
                    foreach (Quest.LogEntry l in log)
                    {
                        string text = NpcJournalQuests.Text(q.GetMessage(l.messageID));
                        if (text.Length > 0)
                            last = text;
                    }
            }
            catch (System.Exception)
            {
                // Reason: a quest text that will not expand costs the line, not the talk.
            }
            return NpcProfileStore.Clip(last, 420);
        }

        public static string Told(Quest q)
        {
            try
            {
                string offer = NpcJournalQuests.Text(q.GetMessage((int)QuestMachine.QuestMessages.QuestorOffer));
                string taken = NpcJournalQuests.Text(q.GetMessage((int)QuestMachine.QuestMessages.AcceptQuest));
                return NpcProfileStore.Clip((offer + " " + taken).Trim(), 700);
            }
            catch (System.Exception)
            {
                return "";
            }
        }

        static int HoursLeft(Quest q)
        {
            int least = int.MaxValue;
            QuestResource[] clocks = q.GetAllResources(typeof(Clock));
            if (clocks != null)
                foreach (QuestResource r in clocks)
                {
                    Clock c = r as Clock;
                    if (c != null && c.Enabled && !c.Finished && c.RemainingTimeInSeconds < least)
                        least = c.RemainingTimeInSeconds;
                }
            return least == int.MaxValue ? -1 : least / 3600;
        }

        /// <summary>The lines of the prompt about those quests. Returns true when the person gave one that still runs.</summary>
        public static bool Describe(StringBuilder sb, StaticNPC npc)
        {
            bool gave = false;
            foreach (OfficeQuest h in For(npc))
            {
                gave |= h.Questor;
                sb.Append(h.Questor ? "- A task YOU gave the stranger is still running: \"" : "- You have a part in a task the stranger carries: \"")
                  .Append(h.Title).Append('"');
                if (h.Giver.Length > 0)
                    sb.Append(" (given by ").Append(h.Giver).Append(')');
                if (h.Told.Length > 0)
                    sb.Append(". Your own words when you gave it: \"").Append(h.Told).Append("\" - that is all you know of it; add no place, proof or pay it does not name");
                if (h.Latest.Length > 0)
                    sb.Append(". Their own quest log says: \"").Append(h.Latest).Append('"');
                if (h.HoursLeft >= 0)
                    sb.Append(". Time left: ").Append(h.HoursLeft >= 48 ? (h.HoursLeft / 24) + " days" : h.HoursLeft + " hours");
                sb.Append(".\n");
            }
            return gave;
        }
    }
}
