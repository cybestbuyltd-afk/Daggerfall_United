// NPC Minds - what an office holder is told about their post, and the reply field that makes the game do its
// own work: "office":"service" opens the game's real page (the guild's quest offer to accept or refuse, training,
// repair, the bank, a room at the inn...), "office":"join" is the game's own joining of a guild.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcOfficeTalk
    {
        const float ReadTime = 2.2f;    // seconds the player has to read the answer before the game's page opens

        public static string Skeleton(NpcProfile p)
        {
            return NpcOffice.Live(p) != null ? ",\"office\":\"\"" : "";
        }

        /// <summary>True when this person's paid work is the game's own, so they make up no job of their own.</summary>
        public static bool OwnWork(NpcProfile p)
        {
            Office o = NpcOffice.Live(p);
            return o != null && (o.Officer || o.Witch || o.HasWork || o.QuestPerson);
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Office o = NpcOffice.Live(p);
            if (o == null)
            {
                // Reason: away from the talk (plans, town news) the record still says what they are.
                if (p != null && !string.IsNullOrEmpty(p.Office))
                    sb.Append("Your office in this town: ").Append(p.Office).Append(".\n");
                NpcOfficeFacts.Describe(sb, p);
                return;
            }
            NpcOffice.Stamp(p, o.Title);
            sb.Append("\nYOUR OFFICE - facts of the game itself. They are true; everything you say must agree with them:\n");
            if (o.Great.Length > 0)
                sb.Append("- You are ").Append(o.Great).Append(" in person, one of the great of the Iliac Bay")
                  .Append(o.Court.Length > 0 ? " (" + o.Court + ")" : "").Append(". Everyone knows who you are. Speak as that person, with that rank and its duties - never as a common townsperson.\n");
            if (o.Officer)
                Officer(sb, o);
            if (o.Merchant == "bank")
                sb.Append("- You are the banker of this bank: you keep accounts, give loans and letters of credit, and sell houses and ships.\n");
            else if (o.Merchant == "smith")
                sb.Append("- You are the smith of this shop: besides selling, you repair arms and armour for a fee.\n");
            else if (o.Merchant == "inn")
                sb.Append("- You are the innkeeper of this house: you let rooms by the day and serve food and drink.\n");
            if (o.Witch)
                sb.Append("- You are a witch of ").Append(o.House).Append(": the coven gives tasks to outsiders and can summon a Daedra prince for a great fee.\n");
            bool gave = NpcOfficeQuests.Describe(sb, o.Npc);
            if (o.HasWork)
                sb.Append("- You have one paid task for a capable stranger. The game holds what it is - you learn it only when you offer it, so do not describe it before.\n");
            Functions(sb, o, gave);
            NpcOfficeFacts.Describe(sb, p);
        }

        static void Officer(StringBuilder sb, Office o)
        {
            sb.Append("- You are the ").Append(NpcOffice.Post(o.Service)).Append(" of ").Append(o.House).Append(", at your post in its hall: ")
              .Append(NpcOffice.Duty(o.Service)).Append(". That one thing is your work here; for anything else you send people to the right officer.\n");
            string others = Colleagues(o);
            if (others.Length > 0)
                sb.Append("- The other officers in this hall: ").Append(others).Append(".\n");
            bool member = o.Guild != null && o.Guild.IsMember();
            if (member)
            {
                sb.Append("- The stranger IS a member of ").Append(o.House).Append(" already, of the rank \"").Append(Rank(o.Guild)).Append("\" (rank ")
                  .Append(o.Guild.Rank).Append(" counted from 0). You know it and you say it. Never ask them to join, to prove themselves, to show their skill or to see someone else about the house: if they joined through you, say so.\n");
            }
            else
            {
                int fit = Qualifies(o);
                sb.Append("- The stranger is NOT a member of ").Append(o.House).Append(". YOU take them in yourself when they ask: never send them to another officer, to the hall (they are in it) or to prove themselves. There is no test, errand or fee: the house only weighs their skills and their name")
                  .Append(fit > 0 ? ", and by that measure they qualify today.\n" : fit == 0 ? ", and by that measure they do NOT qualify yet.\n" : ".\n");
            }
            if (o.Guild != null && !o.Guild.CanAccessService(o.Service))
                sb.Append("- Your service is not open to them as they stand (").Append(member ? "their rank is too low" : "it is for members")
                  .Append("); if they ask, the game tells them so.\n");
            if (o.Service == GuildServices.Quests)
                sb.Append("- The tasks you give are the house's own contracts, kept in the house's book. You do NOT know the next one until you open the book for the stranger, ")
                  .Append("so never name, describe or make up a task, a place, a foe, a deadline or a pay yourself, and never set a task of your own.\n");
            else
                sb.Append("- You give no tasks or contracts and set no tests of worth: the house's work is handed out by its quest giver alone.\n");
        }

        static void Functions(StringBuilder sb, Office o, bool gave)
        {
            var can = new List<string>();
            bool member = o.Guild != null && o.Guild.IsMember();
            if (gave)
                can.Add("\"service\" when the stranger reports back on the task you gave: the game itself judges whether it is done and pays or does not - you do not know the outcome before, so do not praise, pay or scold in advance");
            else if (o.Officer && o.Service == GuildServices.Quests)
                can.Add("\"service\" ONLY when the stranger asks you, in this very message, to give them work (a task, a contract, a quest) and you are willing: the game opens the house's real offer, which they accept or refuse there; say only that you will see what the house has for them. A question about you, your post or the house is answered in words, with the field left out");
            else if (o.Officer)
                can.Add("\"service\" when the stranger asks for your service and you are willing: the game opens its own page for it (" + NpcOffice.Duty(o.Service).Replace("you ", "") + ")");
            else if (o.Merchant == "bank")
                can.Add("\"service\" when the stranger wants to use the bank: the game opens the bank's counter");
            else if (o.Merchant == "smith")
                can.Add("\"service\" when the stranger wants something repaired: the game opens the repair bench");
            else if (o.Merchant == "inn")
                can.Add("\"service\" when the stranger wants a room: the game asks for how many days and names the price");
            else if (o.Witch)
            {
                can.Add("\"service\" when the stranger asks the coven for a task: the game opens the coven's real offer");
                can.Add("\"summon\" when the stranger asks for a Daedra to be summoned: the game does the summoning and names the fee");
            }
            else if (o.HasWork)
                can.Add("\"service\" when the stranger asks for work and you are willing: the game opens your real offer, which they accept or refuse there");
            else if (o.QuestPerson)
                can.Add("\"service\" when the stranger comes to you about that task: the game then plays your part in it, whatever it is");
            if (o.Officer && !member && Joinable(o.Group))
                can.Add("\"join\" when the stranger asks to join " + o.House + ": the game weighs them and, if they qualify, asks them to confirm - you never decide it and never refuse it yourself");
            if (can.Count == 0)
                return;
            sb.Append("- What you can really do - set the reply field \"office\" and the game does it at once: ");
            sb.Append(string.Join("; ", can.ToArray())).Append(". Without that field nothing happens, so never say it is done, agreed or given unless you set it. ")
              .Append("Leave it out in small talk.\n");
        }

        public static void Rules(StringBuilder sb, NpcProfile p)
        {
            if (NpcOffice.Live(p) != null)
                sb.Append("office: one of the words listed under YOUR OFFICE, only when the stranger asks for exactly that in this message; else leave it out.\n");
        }

        /// <summary>The short reminder set beside the player's words, where it is heard best.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            Office o = NpcOffice.Live(p);
            if (o == null)
                return NpcOfficeFacts.Truth(p, playerLine);
            if (!o.Officer && !o.HasWork && !o.QuestPerson)
                return "";
            var sb = new StringBuilder("\n(The truth the game knows: ");
            if (o.Officer)
            {
                bool member = o.Guild != null && o.Guild.IsMember();
                sb.Append("you are the ").Append(NpcOffice.Post(o.Service)).Append(" of ").Append(o.House).Append("; the stranger ")
                  .Append(member ? "IS a member (" + Rank(o.Guild) + ")" : "is NOT a member").Append(". ");
                // Reason: asked for a contract, the trainer set a test of worth - tasks are not his to give or to gate.
                if (o.Service != GuildServices.Quests)
                {
                    string giver = QuestGiver(o);
                    sb.Append("You give no tasks or contracts and set no tests; for work they go to ")
                      .Append(giver.Length > 0 ? giver + ", the house's quest giver" : "the house's quest giver").Append(". ");
                }
            }
            bool gave = NpcOfficeQuests.IsQuestor(o.Npc);
            if (gave)
            {
                string told = NpcOfficeQuests.ToldOf(o.Npc);
                sb.Append("They carry a task from you. Its own words, which you know and must use (the foe, the place, the time; add nothing, and never reduce it to \"a wild animal\" or \"a home\" when a name is given): \"")
                  .Append(told.Length > 0 ? told : "the task is on their quest log").Append("\". ");
                sb.Append("If this message reports it done or asks for the pay, set \"office\":\"service\" and say only that you will see to it. A line about membership is not a report and not a request for work. ");
            }
            else if ((o.Officer && o.Service == GuildServices.Quests) || o.HasWork)
                sb.Append("If - and only if - this message asks you to give them work, set \"office\":\"service\": the game then shows the real task; you make none up and name no details. ");
            if (o.Officer && !(o.Guild != null && o.Guild.IsMember()) && Joinable(o.Group))
                sb.Append("If this message asks to join, set \"office\":\"join\" and say that you yourself put their name to the house. No test, and nobody else to see. ");
            else if (o.Officer && o.Guild != null && o.Guild.IsMember() && AboutMembership(playerLine))
                sb.Append("They are speaking about membership: they ARE a member. Agree, and never send them to join, to prove themselves or to someone else. ");
            string more = NpcOfficeFacts.Truth(p, playerLine);
            if (more.Length > 0)
                sb.Append(more.Replace("\n(The truth the game knows: ", "").Replace(NpcBrain.GameTag + ")", ""));
            return sb.Append(NpcBrain.GameTag).Append(')').ToString();
        }

        /// <summary>
        /// Before the reply is acted on: an officer who answered with NPC Minds' own made-up job gets the game's real one instead.
        /// Reason: "I have a task for you" from a guild's quest giver must be the guild's contract (user report).
        /// </summary>
        public static void Settle(NpcProfile p, NpcReply r, string playerLine)
        {
            if (r == null)
                return;
            Office o = NpcOffice.Live(p);
            if (o != null && p != null && p.Disposition >= -30)
            {
                // Reason: a desk service of the game is not the officer's whim - asked plainly for it, the page opens even when
                // the answer forgot the field or tried to end the talk (the trainer agreed and the page stayed shut).
                string asked = Wanted(o, playerLine);
                if (!string.IsNullOrEmpty(asked))
                    r.Office = asked;
                // Reason: "I am already a member" opened a contract (user, Dec 2). Membership talk is never a request for work.
                if (r.Office == "service" && AboutMembership(playerLine) && !NamesWork(playerLine))
                    r.Office = "";
            }
            // Reason: after the page is chosen, so a trainer who said "I cannot teach" is corrected before the training page opens.
            NpcOfficeFacts.Agree(p, r, o, playerLine);
            if (o == null)
                return;
            Straighten(p, r, o);
            if (r.Action != "quest" || !OwnWork(p))
                return;
            r.Action = "none";
            bool gives = (o.Officer && o.Service == GuildServices.Quests) || o.Witch || o.HasWork;
            if (gives && string.IsNullOrEmpty(r.Office))
                r.Office = "service";
        }

        /// <summary>Does what the reply asked for with the game's own windows. True when the talk has to end for it.</summary>
        public static bool Run(NpcSession s, NpcReply r, string playerLine, IUserInterfaceManager ui, IUserInterfaceWindow behind)
        {
            if (s == null || r == null || string.IsNullOrEmpty(r.Office))
                return false;
            string verb = r.Office.Trim().ToLowerInvariant();
            Office o = NpcOffice.Live(s.Profile);
            // Reason: one page of the game at a time - a second one opened over an unanswered offer left that offer hanging.
            if (o == null || ui.TopWindow != behind || (verb != "service" && verb != "join" && verb != "summon"))
                return false;
            bool givesWork = !NpcOfficeQuests.Involves(o.Npc) && ((o.Officer && o.Service == GuildServices.Quests) || o.Witch || o.HasWork);
            if (verb == "service" && AboutMembership(playerLine) && !NamesWork(playerLine))
            {
                Debug.Log("NPC Minds office: " + s.Profile.Name + " -> service held back, the player spoke of membership");
                return false;
            }
            if (verb == "service" && givesWork && !AsksForWork(playerLine))
            {
                // Reason: asked "what is your work here?", the quest giver opened a contract - a question is not a request.
                Debug.Log("NPC Minds office: " + s.Profile.Name + " -> service held back, the player did not ask for work");
                return false;
            }
            float at = Time.realtimeSinceStartup + ReadTime;
            Debug.Log("NPC Minds office: " + s.Profile.Name + " (" + o.Title + ") -> " + verb);
            if (verb == "join")
            {
                if (!o.Officer || (o.Guild != null && o.Guild.IsMember()) || !Joinable(o.Group))
                    return false;
                ui.PushWindow(new NpcOfficeWindow(ui, o, behind, s.Profile, "join", at));
                return false;
            }
            if (verb == "summon")
            {
                if (o.Witch)
                    ui.PushWindow(new NpcCovenWindow(ui, o.Npc, behind, s.Profile, "summon", at));
                return false;
            }
            // Reason: a report on a running task (and a quest person's part) is the quest's own doing, and the
            // quest machine only moves once the talk is closed - so the click is given and the talk ends.
            if (NpcOfficeQuests.Involves(o.Npc) && !(o.Officer && o.Service != GuildServices.Quests))
            {
                // Reason: asked "what was the task again?", the giver settled the task and the talk shut - a question is not a report.
                if (NpcOfficeQuests.IsQuestor(o.Npc) && !Reports(playerLine))
                {
                    Debug.Log("NPC Minds office: " + s.Profile.Name + " -> service held back, the player did not report on the task");
                    return false;
                }
                NpcOfficeDoor.Click(o.Npc);
                return true;
            }
            if (o.Officer)
                ui.PushWindow(new NpcOfficeWindow(ui, o, behind, s.Profile, "service", at));
            else if (o.Witch)
                ui.PushWindow(new NpcCovenWindow(ui, o.Npc, behind, s.Profile, "service", at));
            else if (o.HasWork)
                NpcOfficeDoor.OfferWork(ui, o.Npc, behind, s.Profile);
            else if (o.Merchant == "inn")
                ui.PushWindow(new NpcInnWindow(ui, o.Npc, behind, s.Profile, at));
            else if (o.Merchant == "bank")
                ui.PushWindow(UIWindowFactory.GetInstance(UIWindowType.Banking, ui, behind as DaggerfallBaseWindow));
            else if (o.Merchant == "smith")
                ui.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.Trade, new object[] { ui, behind as DaggerfallBaseWindow, DaggerfallTradeWindow.WindowModes.Repair, null }));
            return false;
        }

        static readonly string[] WorkWords = { "work", "task", "job", "contract", "quest", "assignment", "mission", "errand", "duty", "duties", "employ", "hire", "anything for me", "something for me", "need done", "needs doing", "yes", "aye", "agreed", "i accept", "do it", "go on", "show me", "open the book" };

        /// <summary>True when the line is about joining or being a member, not about a task.</summary>
        public static bool AboutMembership(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = line.ToLowerInvariant();
            return l.Contains("join") || l.Contains("member") || l.Contains("approv") || l.Contains("prove");
        }

        static bool NamesWork(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = line.ToLowerInvariant();
            foreach (string w in WorkNouns)
                if (l.Contains(w))
                    return true;
            return false;
        }

        /// <summary>
        /// A member, or someone being taken in this very reply, is not told to prove themselves or to see someone else.
        /// Reason: Bedore took the player in and in the same breath sent them off to be approved (user, Dec 2).
        /// </summary>
        static void Straighten(NpcProfile p, NpcReply r, Office o)
        {
            bool member = o.Guild != null && o.Guild.IsMember();
            if ((!member && r.Office != "join") || string.IsNullOrEmpty(r.Say))
                return;
            var kept = new List<string>();
            foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
            {
                string low = s.ToLowerInvariant();
                bool away = low.Contains("prove") || low.Contains("a test") || low.Contains("the test") || low.Contains("to test") ||
                            low.Contains("someone else") || low.Contains("another officer") || low.Contains("another person") ||
                            low.Contains("guild hall") || low.Contains("swing") || low.Contains("approval") || low.Contains("show your") ||
                            low.Contains("show them") || low.Contains("nod you");
                if (!away && s.Trim().Length > 0)
                    kept.Add(s.Trim());
            }
            if (kept.Count > 0)
            {
                r.Say = string.Join(" ", kept.ToArray());
                return;
            }
            r.Say = member
                ? "You are a member of " + o.House + " already. There is no test and no one else to see."
                : "I will put your name to " + o.House + " myself. There is no test, and no one else to see.";
        }

        static readonly string[] AboutThem = { "your work", "your own work", "your job", "your duty", "your duties", "your task", "what do you do", "who are you" };

        /// <summary>True when the player's words ask to be given work (or agree to it), not merely ask about the person.</summary>
        public static bool AsksForWork(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = " " + line.ToLowerInvariant() + " ";
            bool asks = false;
            foreach (string w in WorkWords)
                if (l.Contains(w))
                {
                    asks = true;
                    break;
                }
            if (!asks)
                return false;
            foreach (string a in AboutThem)
                if (l.Contains(a))
                {
                    // Reason: "what is your work here?" names work but asks for none - unless they also ask for some.
                    string rest = l.Replace(a, " ");
                    foreach (string w in WorkWords)
                        if (rest.Contains(w))
                            return true;
                    return false;
                }
            return true;
        }

        static readonly string[] AskWords = { "give me", "do you have", "have you", "any ", "i want", "i need", "looking for", "ready for", "i'll take", "i will take" };
        static readonly string[] WorkNouns = { "contract", "quest", "task", "job", "work" };

        /// <summary>The office word a plain request of the player calls for, or "" when the words ask for none.</summary>
        static string Wanted(Office o, string line)
        {
            if (string.IsNullOrEmpty(line) || !o.Officer)
                return "";
            string l = " " + line.ToLowerInvariant() + " ";
            bool member = o.Guild != null && o.Guild.IsMember();
            if (!member && Joinable(o.Group) && l.Contains("join") && !l.Contains("join me") && !l.Contains("join us"))
                return "join";
            if (o.Service == GuildServices.Training)
                return l.Contains(" train") || l.Contains("teach me") || l.Contains("lesson") ? "service" : "";
            if (o.Service == GuildServices.Repair)
                return l.Contains("repair") || l.Contains(" mend") || l.Contains("fix my") ? "service" : "";
            if (o.Service != GuildServices.Quests || NpcOfficeQuests.Involves(o.Npc) || !AsksForWork(line))
                return "";
            bool noun = false, ask = false;
            foreach (string w in WorkNouns)
                noun |= l.Contains(w);
            foreach (string w in AskWords)
                ask |= l.Contains(w);
            return noun && ask ? "service" : "";
        }

        static readonly string[] ReportWords = { "report", "done", "finished", "completed", "complete", "killed", "slain", "dead", "cleared", "i am back", "i'm back", "returned", "reward", "pay", "paid", "succe", "failed", "brought", "deliver", "here is", "here are", "found" };

        /// <summary>True when the player's words report on a task or ask for its pay.</summary>
        public static bool Reports(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = line.ToLowerInvariant();
            foreach (string w in ReportWords)
                if (l.Contains(w))
                    return true;
            return false;
        }

        static bool Joinable(FactionFile.GuildGroups g)
        {
            // Reason: the Thieves Guild and the Dark Brotherhood take people in by their own quests, never at a desk.
            return g != FactionFile.GuildGroups.GeneralPopulace && g != FactionFile.GuildGroups.DarkBrotherHood && g != FactionFile.GuildGroups.None;
        }

        static string Rank(IGuild g)
        {
            try { return g.GetTitle(); }
            catch (System.Exception) { return "member"; }
        }

        /// <summary>1 qualifies, 0 does not, -1 not known.</summary>
        static int Qualifies(Office o)
        {
            try
            {
                if (!Joinable(o.Group))
                    return -1;
                IGuild g = GameManager.Instance.GuildManager.JoinGuild(o.Group, o.BuildingFaction);
                return g == null ? -1 : g.IsEligibleToJoin(GameManager.Instance.PlayerEntity) ? 1 : 0;
            }
            catch (System.Exception)
            {
                return -1;
            }
        }

        static string QuestGiver(Office o)
        {
            foreach (StaticNPC other in Object.FindObjectsOfType<StaticNPC>())
            {
                if (other == null || other == o.Npc || !other.gameObject.activeInHierarchy || !Services.HasGuildService(other.Data.factionID))
                    continue;
                if (Services.GetService((GuildNpcServices)other.Data.factionID) == GuildServices.Quests)
                    return other.DisplayName;
            }
            return "";
        }

        static string Colleagues(Office o)
        {
            var sb = new StringBuilder();
            foreach (StaticNPC other in Object.FindObjectsOfType<StaticNPC>())
            {
                if (other == null || other == o.Npc || !other.gameObject.activeInHierarchy || !Services.HasGuildService(other.Data.factionID))
                    continue;
                Office c = NpcOffice.Of(other);
                if (c == null || !c.Officer)
                    continue;
                if (sb.Length > 0)
                    sb.Append("; ");
                sb.Append(other.DisplayName).Append(" - ").Append(NpcOffice.Post(c.Service));
            }
            return sb.ToString();
        }

        /// <summary>Check help: the office block of one standing person as the prompt would carry it.</summary>
        public static string TestBlock(StaticNPC npc)
        {
            Office o = NpcOffice.Of(npc);
            if (o == null)
                return "no office";
            var sb = new StringBuilder();
            if (o.Officer)
                Officer(sb, o);
            bool gave = NpcOfficeQuests.Describe(sb, npc);
            Functions(sb, o, gave);
            return o.Title + " :: " + sb.ToString().Replace("\n", " | ");
        }
    }
}
