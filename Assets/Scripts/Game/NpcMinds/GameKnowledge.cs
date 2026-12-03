// NPC Minds - what an NPC can know about the game world right now: date, weather, the player's
// active quests (from the journal only, main quest flagged as untouchable) and nearby dungeons
using System.Collections.Generic;
using System.Text;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class GameKnowledge
    {
        /// <summary>The date, the hour and the season - what everybody knows, indoors or out.</summary>
        public static string Clock()
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            return "Today is " + now.DateString() + ", " + now.MinTimeString() + " (" + (now.IsNight ? "night" : "day") + ", " + now.SeasonName + ").";
        }

        /// <summary>The moment as seen out of doors: the clock and the weather overhead.</summary>
        public static string Moment()
        {
            var sb = new StringBuilder();
            sb.Append(Clock());
            WeatherManager weather = GameManager.Instance.WeatherManager;
            if (weather != null)
            {
                if (weather.IsStorming) sb.Append(" A storm rages.");
                else if (weather.IsSnowing) sb.Append(" It is snowing.");
                else if (weather.IsRaining) sb.Append(" It is raining.");
                else if (weather.IsOvercast) sb.Append(" The sky is grey.");
            }
            return sb.ToString();
        }

        /// <summary>The player's active quests as written in their journal. Main quest marked so the AI never changes it.</summary>
        public static List<string> ActiveQuests(int max)
        {
            var result = new List<string>();
            ulong[] uids = QuestMachine.Instance.GetAllActiveQuests();
            if (uids == null)
                return result;
            foreach (ulong uid in uids)
            {
                if (result.Count >= max)
                    break;
                Quest q = QuestMachine.Instance.GetQuest(uid);
                if (q == null || q.QuestComplete)
                    continue;
                string title = string.IsNullOrEmpty(q.DisplayName) ? q.QuestName : q.DisplayName;
                bool main = !string.IsNullOrEmpty(q.QuestName) && q.QuestName.StartsWith("S0000");
                string log = LatestLog(q);
                result.Add((main ? "[MAIN QUEST - do not change or spoil it] " : "") + title +
                           (string.IsNullOrEmpty(log) ? "" : ": " + log));
            }
            return result;
        }

        static string LatestLog(Quest q)
        {
            try
            {
                Quest.LogEntry[] entries = q.GetLogMessages();
                if (entries == null || entries.Length == 0)
                    return "";
                Message msg = q.GetMessage(entries[entries.Length - 1].messageID);
                if (msg == null)
                    return "";
                var sb = new StringBuilder();
                foreach (TextFile.Token token in msg.GetTextTokens())
                {
                    if (!string.IsNullOrEmpty(token.text))
                        sb.Append(token.text).Append(' ');
                }
                return NpcProfileStore.Clip(sb.ToString().Replace("\n", " "), 220);
            }
            catch (System.Exception)
            {
                return "";
            }
        }
    }
}
