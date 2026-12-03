// NPC Minds - two facts the game already knows and the talk must not invent: who is standing in this building
// and what service each one gives, and which guilds the player belongs to, at what rank, with what reputation.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Questing;

namespace NpcMinds
{
    public static class NpcOfficeFacts
    {
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Room(sb);
            Standing(sb, p);
        }

        /// <summary>Beside the player's words, where a long block was ignored.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return "";
            string l = playerLine.ToLowerInvariant();
            var sb = new StringBuilder();
            bool where = l.Contains("where") || l.Contains("find") || l.Contains("house");
            if (where)
            {
                string here = Present(null);
                if (here.Length > 0)
                    sb.Append("The people in this room with you, and the service each one gives: ").Append(here)
                      .Append(". They are HERE. Never send the stranger to a house or another building for any of them. ");
            }
            Office o = NpcOffice.Live(p);
            if (o != null && o.Officer && o.Service == GuildServices.Training && (l.Contains("train") || l.Contains("teach")))
            {
                bool open = o.Guild == null || o.Guild.CanAccessService(o.Service);
                sb.Append(open
                    ? "You DO train them. The game opens its training page and names the price. Never say you are not good enough, not a trainer, or unable. "
                    : "Your training is not open to them as they stand; the game itself tells them so. Say that, and do not invent another reason. ");
            }
            if (l.Contains("guild") || l.Contains("join") || l.Contains("member") || l.Contains("rank"))
                sb.Append(Membership(p, false));
            if (sb.Length == 0)
                return "";
            return "\n(The truth the game knows: " + sb + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// The words must agree with the page about to open, and a person standing here is not sent to a house.
        /// Reason: the trainer said she could not teach and then the training page opened; a hall-mate sent the smith to House2 (user, Dec 2).
        /// </summary>
        public static void Agree(NpcProfile p, NpcReply r, Office o, string playerLine)
        {
            if (r == null || string.IsNullOrEmpty(r.Say))
                return;
            Here(r, playerLine);
            if (o != null && r.Office == "service" && (o.Guild == null || o.Guild.CanAccessService(o.Service)))
            {
                var kept = new List<string>();
                foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
                {
                    if (s.Trim().Length == 0)
                        continue;
                    if (!Denies(o.Service, s))
                        kept.Add(s.Trim());
                }
                if (kept.Count > 0)
                    r.Say = string.Join(" ", kept.ToArray());
                else
                    r.Say = "Yes. " + NpcOffice.Duty(o.Service).Replace("you ", "I ") + ", and the page names the price.";
            }
            OnTask(r, o, playerLine);
        }

        /// <summary>
        /// A running task is answered in the game's own words, and a sentence that denies giving it is dropped.
        /// Reason: asked what the task was, he said only "kill it"; on the report he said he had handed nothing (user, Dec 2).
        /// </summary>
        static void OnTask(NpcReply r, Office o, string playerLine)
        {
            if (o == null || o.Npc == null || string.IsNullOrEmpty(playerLine) || !NpcOfficeQuests.IsQuestor(o.Npc))
                return;
            string told = NpcOfficeQuests.ToldOf(o.Npc);
            string l = playerLine.ToLowerInvariant();
            // Reason: "give me a contract" opens the book; "what is the task you gave me" must be answered from it.
            bool request = l.Contains("give me") || l.Contains("i want") || l.Contains("i need") || l.Contains("ready for");
            bool aboutIt = l.Contains("task") || l.Contains("quest") || l.Contains("contract") || l.Contains("gave") || l.Contains("remind");
            bool asking = !NpcOfficeTalk.Reports(playerLine) && !request && aboutIt &&
                          (l.Contains("what") || l.Contains("again") || l.Contains("exactly") || l.Contains("remind"));
            if (asking && told.Length > 0)
            {
                r.Say = "The task I gave you still stands. " + told;
                r.Office = "";
                return;
            }
            if (string.IsNullOrEmpty(r.Say) || told.Length == 0)
                return;
            var kept = new List<string>();
            foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
            {
                string low = s.ToLowerInvariant();
                bool denies = low.Contains("haven't handed") || low.Contains("have not handed") || low.Contains("not handed") ||
                              low.Contains("didn't give") || low.Contains("did not give") || low.Contains("haven't given") ||
                              low.Contains("have not given") || low.Contains("nothing yet") || low.Contains("no task");
                if (!denies && s.Trim().Length > 0)
                    kept.Add(s.Trim());
            }
            if (kept.Count == 0)
                r.Say = "I gave you that task. The house's book will say whether it is done.";
            else if (kept.Count < System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+").Length)
                r.Say = string.Join(" ", kept.ToArray());
        }

        static void Here(NpcReply r, string playerLine)
        {
            string here = Present(null).ToLowerInvariant();
            if (here.Length == 0)
                return;
            bool askedHere = NamesSomeoneHere(playerLine ?? "");
            var kept = new List<string>();
            foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
            {
                string low = s.ToLowerInvariant();
                bool place = low.Contains("house") || low.Contains("over there") || low.Contains("down the") ||
                             low.Contains("another building") || low.Contains("not far");
                bool sendsOff = place && (NamesSomeoneHere(low) || askedHere);
                if (!sendsOff && s.Trim().Length > 0)
                    kept.Add(s.Trim());
            }
            if (kept.Count == 0)
                r.Say = "They are in this room with us. " + Present(null) + ".";
            else
                r.Say = string.Join(" ", kept.ToArray());
        }

        static bool NamesSomeoneHere(string low)
        {
            foreach (StaticNPC n in Object.FindObjectsOfType<StaticNPC>())
            {
                if (n == null || !n.gameObject.activeInHierarchy || string.IsNullOrEmpty(n.DisplayName))
                    continue;
                if (low.Contains(n.DisplayName.ToLowerInvariant()))
                    return true;
            }
            return false;
        }

        static bool Denies(GuildServices service, string sentence)
        {
            string l = sentence.ToLowerInvariant();
            if (l.Contains("not good enough") || l.Contains("not quite") || l.Contains("unable") || l.Contains("i can't") || l.Contains("i cannot") ||
                l.Contains("i am not") || l.Contains("i'm not") || l.Contains("not a trainer") || l.Contains("not the one"))
                return true;
            if (service == GuildServices.Training && (l.Contains("train") || l.Contains("teach")) && (l.Contains("not") || l.Contains("can't") || l.Contains("cannot")))
                return true;
            if (service == GuildServices.Repair && l.Contains("repair") && (l.Contains("not") || l.Contains("can't") || l.Contains("cannot")))
                return true;
            return false;
        }

        static void Room(StringBuilder sb)
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding)
                return;
            string place = pee.BuildingDiscoveryData.displayName;
            if (string.IsNullOrEmpty(place))
                place = pee.BuildingType.ToString();
            string who = Present(NpcSession.Current != null && NpcSession.Current.Target != null ? NpcSession.Current.Target.Static : null);
            if (who.Length == 0)
                return;
            sb.Append("\nIN THIS BUILDING with you (").Append(place).Append("), as the game places them. Each one is HERE, not in a house and not down the street: ")
              .Append(who).Append(". When asked where one of them is, say they are in this room and name the service they give. Never invent a house, a House2 or another building for them.\n");
        }

        static string Present(StaticNPC self)
        {
            var sb = new StringBuilder();
            foreach (StaticNPC n in Object.FindObjectsOfType<StaticNPC>())
            {
                if (n == null || n == self || !n.gameObject.activeInHierarchy || string.IsNullOrEmpty(n.DisplayName))
                    continue;
                Office c = NpcOffice.Of(n);
                if (sb.Length > 0)
                    sb.Append("; ");
                sb.Append(n.DisplayName).Append(" - ").Append(c != null && c.Title.Length > 0 ? c.Title : "no service of this house");
            }
            return sb.ToString();
        }

        static void Standing(StringBuilder sb, NpcProfile p)
        {
            string text = Membership(p, true);
            if (text.Length > 0)
                sb.Append(text).Append('\n');
        }

        /// <summary>The player's guilds, read from the guild manager the game itself uses.</summary>
        static string Membership(NpcProfile p, bool full)
        {
            GuildManager gm = GameManager.Instance.GuildManager;
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (gm == null || player == null)
                return "";
            List<IGuild> joined = gm.GetMemberships();
            if (joined == null || joined.Count == 0)
                return "The stranger belongs to no guild. Do not say they are a member of one.";
            var sb = new StringBuilder("The stranger's guilds, as the game records them: ");
            bool any = false;
            foreach (IGuild g in joined)
            {
                if (g == null || !g.IsMember())
                    continue;
                string name = "";
                string title = "member";
                int rep = 0;
                try
                {
                    name = g.GetGuildName();
                    title = g.GetTitle();
                    rep = g.GetReputation(player);
                }
                catch (System.Exception)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(name))
                    continue;
                if (any)
                    sb.Append("; ");
                any = true;
                sb.Append(name).Append(", rank \"").Append(title).Append("\" (rank ").Append(g.Rank).Append("), reputation ").Append(rep);
                if (full && OfThatHouse(p, name))
                {
                    int done, failed;
                    Quests(g, out done, out failed);
                    sb.Append(". You are of this house, so you know their standing: ").Append(done).Append(" task(s) finished for it, ")
                      .Append(failed).Append(" failed");
                }
            }
            if (!any)
                return "The stranger belongs to no guild. Do not say they are a member of one.";
            return sb.Append(". This is known; never say they have not joined a house they are a member of.").ToString();
        }

        static bool OfThatHouse(NpcProfile p, string guildName)
        {
            if (p == null || string.IsNullOrEmpty(guildName))
                return false;
            if (!string.IsNullOrEmpty(p.Guild) && p.Guild.IndexOf(guildName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(p.Office) && p.Office.IndexOf(guildName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            Office o = NpcOffice.Live(p);
            return o != null && o.House == guildName;
        }

        static void Quests(IGuild g, out int done, out int failed)
        {
            done = failed = 0;
            QuestMachine qm = QuestMachine.Instance;
            if (qm == null)
                return;
            int faction = 0;
            try { faction = g.GetFactionId(); }
            catch (System.Exception) { return; }
            if (faction == 0)
                return;
            foreach (ulong id in qm.GetAllQuests())
            {
                Quest q = qm.GetQuest(id);
                if (q == null || !q.QuestComplete || q.FactionId != faction)
                    continue;
                if (q.QuestSuccess)
                    done++;
                else
                    failed++;
            }
        }

        /// <summary>Check help: the room and the player's guilds, as the prompt would carry them.</summary>
        public static string Test()
        {
            var sb = new StringBuilder();
            Room(sb);
            Standing(sb, null);
            return sb.ToString().Replace("\n", " | ");
        }
    }
}
