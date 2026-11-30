// NPC Minds - quests that grow from what really happened to someone: a dagger lost fleeing a dungeon, a monster
// that nearly killed them, a loved one who never came back, a robbery, rats in the cellar. The need is set by the
// town simulation; the NPC asks the player for help, and the quest's real place is written back into their story.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNeeds
    {
        const int GiveUpDays = 20;
        const int AskOpinion = -10;

        static readonly string[] LostThings =
        {
            "my father's old dagger", "my mother's silver ring", "the family amulet", "my lucky charm",
            "a locket with my wife's portrait", "my grandfather's war medal", "the deed to our land", "my journal",
        };

        public static bool Has(NpcProfile p)
        {
            return p != null && !string.IsNullOrEmpty(p.NeedKind);
        }

        /// <summary>Gives the person a real problem. Keeps an older one that is still open.</summary>
        public static void Set(NpcProfile p, string kind, string foe, string text)
        {
            if (p == null || p.Status == "dead" || p.Occupation == "child" || Has(p))
                return;
            p.NeedKind = kind;
            p.NeedFoe = foe;
            p.NeedText = NpcProfileStore.Clip(text, 200);
            p.NeedDay = NpcWorldStore.Today();
            p.NeedQuest = "";
            NpcProfileStore.AddMemory(p, "I need help: " + p.NeedText);
        }

        /// <summary>After a dungeon trip went badly: something left behind, or a monster still waiting there.</summary>
        public static void FromAdventure(NpcProfile p, string place, bool wounded, System.Random rng)
        {
            string foe = QuestForge.RemoteFoes[rng.Next(QuestForge.RemoteFoes.Length)];
            string beast = foe.Replace('_', ' ').ToLowerInvariant();
            if (!wounded && rng.NextDouble() < 0.5)
            {
                string thing = LostThings[rng.Next(LostThings.Length)];
                // Reason: the quest picks its own real dungeon, so the need never names a different one than the journal.
                Set(p, "retrieve", foe, "I lost " + thing + " running from a " + beast + ". It dragged it back to its lair, and I can't go back for it.");
            }
            else if (wounded)
            {
                Set(p, "bounty", foe, "A " + beast + " nearly killed me out in the wilds. It is still out there in its lair and I want it dead.");
            }
        }

        /// <summary>Someone they loved died out there: they want whatever did it dead.</summary>
        public static void Avenge(NpcProfile dead, List<NpcProfile> folk, string place, System.Random rng)
        {
            string foe = QuestForge.RemoteFoes[rng.Next(QuestForge.RemoteFoes.Length)];
            foreach (NpcProfile o in folk)
            {
                if (o == dead || o.Status == "dead")
                    continue;
                // Reason: F-avenge-close — RelationTo first family/sweet missed later close rows.
                if (!NpcClose.Is(o, dead) && o.Name != dead.Spouse && dead.Name != o.Spouse)
                    continue;
                string who = o.Name == dead.Spouse ? "my " + (dead.Gender == "Male" ? "husband" : "wife") : dead.Name;
                // Reason: the bounty job sends the player to whatever lair the quest picks, so the words never tie the beast to that place.
                Set(o, "bounty", foe, who + " never came back from " + place + ". They say a " + foe.Replace('_', ' ').ToLowerInvariant() +
                                       " did it, and it still prowls the wilds. I want it to pay.");
            }
        }

        /// <summary>A robbery nobody solved: the thief is hiding out somewhere.</summary>
        public static void Robbed(NpcProfile victim, int gold)
        {
            Set(victim, "bounty", "Thief", "A thief took " + gold + " gold from me. I heard they hide out in a ruin beyond town.");
        }

        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile p in folk)
            {
                if (p.Status != "home")
                    continue;
                if (Has(p) && string.IsNullOrEmpty(p.NeedQuest) && day - p.NeedDay > GiveUpDays)
                {
                    NpcWorldStore.Record(t, p.Name + " gave up hope that anyone would help: " + p.NeedText);
                    NpcFeelings.Feel(p, 0, 5, 0, 15, 0, "nobody would help me");
                    Clear(p);
                    continue;
                }
                if (!Has(p) && !p.Protected && p.Occupation != "child" && rng.NextDouble() < 0.01)
                {
                    string foe = rng.NextDouble() < 0.6 ? "Giant_rat" : "Spider";
                    Set(p, "clear_house", foe, (foe == "Giant_rat" ? "Rats" : "Spiders") + " have got into my house. I can't sleep for the scratching.");
                    NpcWorldStore.Record(t, p.Name + " complains that " + (foe == "Giant_rat" ? "rats" : "spiders") + " have overrun their house.");
                }
            }
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!Has(p))
                return;
            // Reason: F-person-kin care needs are spoken via NpcPersonKin.Describe — not dungeon quests.
            if (p.NeedKind == "care" || (p.NeedCause != null && p.NeedCause.StartsWith(NpcPersonKin.CausePrefix)))
                return;
            if (string.IsNullOrEmpty(p.NeedQuest))
                sb.Append("A real problem in your life right now: ").Append(p.NeedText)
                  .Append(" If the player seems able and you trust them even a little, ask them for help with it in your own words ")
                  .Append("(action \"quest\", kind \"").Append(p.NeedKind).Append("\", foe \"").Append(p.NeedFoe)
                  .Append("\"). Do not name the place in the brief: it is marked on their map.\n");
            else if (NpcQuestLocal.IsLocal(p))
            {
                // Reason: a plea a neighbour took up was told as "the player agreed to help" - the player never did.
                NpcProfile helper = NpcQuestLocal.Helper(p);
                sb.Append("A real problem in your life right now: ").Append(p.NeedText).Append(' ')
                  .Append(helper != null ? helper.Name : "Someone in town").Append(" took it up for you and you are waiting to hear how it went. ")
                  .Append("The player has not agreed to anything about it; do not ask them for it.\n");
            }
            else
                sb.Append("The player agreed to help with your problem (").Append(p.NeedText).Append("). You hope they come back with good news.\n");
        }

        /// <summary>Makes the quest about the real problem, whatever the AI filled in.</summary>
        public static void Prepare(NpcProfile p, QuestRequest req)
        {
            if (!Has(p) || !string.IsNullOrEmpty(p.NeedQuest))
                return;
            // Reason: kin care is not a dungeon kind — forging one would invent a false errand.
            if (p.NeedKind == "care" || (p.NeedCause != null && p.NeedCause.StartsWith(NpcPersonKin.CausePrefix)))
                return;
            req.Kind = p.NeedKind;
            req.Foe = p.NeedFoe;
            if (string.IsNullOrEmpty(req.Brief))
                req.Brief = p.NeedText;
        }

        /// <summary>The quest started: the story now names the real place, and the town hears of it.</summary>
        public static void Started(NpcProfile p, string title)
        {
            if (!Has(p) || !string.IsNullOrEmpty(p.NeedQuest))
                return;
            p.NeedQuest = QuestForge.LastQuestName;
            string where = string.IsNullOrEmpty(QuestForge.LastPlace) ? "" : " (" + QuestForge.LastPlace + ")";
            NpcProfileStore.AddMemory(p, "The stranger agreed to help me" + where + ": " + p.NeedText);
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " asked the stranger for help: " + title + where + ".");
        }

        /// <summary>The quest ended; returns true if it was this person's own problem.</summary>
        public static bool Ended(NpcProfile p, string questName, bool success, string title)
        {
            if (!Has(p) || p.NeedQuest != questName)
                return false;
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            if (success)
            {
                NpcFeelings.Feel(p, 40, -20, -15, -25, 0, "the stranger solved my problem: " + p.NeedText);
                NpcWorldStore.AddEvent(t, "The stranger helped " + p.Name + ": " + title + ". " + p.Name + " tells everyone about it.");
            }
            else
            {
                NpcFeelings.Feel(p, 0, 15, 0, 20, 0, "the stranger let me down");
                NpcWorldStore.AddEvent(t, "The stranger failed to help " + p.Name + " (" + title + ").");
            }
            NpcProperty.OnNeedEnded(p, success);
            Clear(p);
            return true;
        }

        static readonly System.Text.RegularExpressions.Regex Vermin = new System.Text.RegularExpressions.Regex(
            @"\b(rats?|spiders?|vermin|pests?|traps?|cellar|webs?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Their own deed about their problem ended. Only vermin at home is something a deed in town can end; a beast or
        /// thief in a far lair is still there however well the steps went. Records the outcome, keeps the need unless solved.
        /// Returns whether the deed reached its goal: <paramref name="success"/> for other deeds, "solved" for a need.
        /// </summary>
        public static bool FromDeed(NpcProfile p, ActivePlan plan, bool success)
        {
            if (!Has(p) || plan == null || plan.Source != "need")
                return success;
            var did = new List<string>();
            foreach (PlanStep s in plan.Steps)
                if (s.Done && !s.Skipped)
                    did.Add(NpcPlan.Describe(s));
            string done = did.Count > 0 ? string.Join(", ", did.ToArray()) : "nothing came of it";
            bool aboutIt = Vermin.IsMatch(plan.Goal + " " + done);
            // Reason: Rodyrick's "slay a nightblade in its lair" closed as done after asking at the guild - the nightblade lived.
            bool solved = success && p.NeedKind == "clear_house" && string.IsNullOrEmpty(p.NeedQuest) && aboutIt;
            string beast = p.NeedFoe.Replace('_', ' ').ToLowerInvariant();
            string why = solved ? "I saw to it myself: " + done
                       : success ? "I did what I could (" + done + "), but that did not end it" + (p.NeedKind == "clear_house" ? "" : " - the " + beast + " is still out there")
                       : "what I tried failed (" + done + ")";
            NpcLedger.Record("need", solved ? "resolved" : "open", p.Key, p.Name, p.Region, p.Town,
                             "need: " + p.NeedText, why + ".", plan.LedgerId);
            NpcProfileStore.AddMemory(p, (solved ? "Solved: " : "Still not solved: ") + p.NeedText + " " + why + ".");
            // #region agent log
            NpcHandover.Dbg("H175", "need deed", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(p.NeedKind) + ",\"success\":" + NpcHandover.B(success) +
                            ",\"about\":" + NpcHandover.B(aboutIt) + ",\"solved\":" + NpcHandover.B(solved) + ",\"why\":" + NpcHandover.Q(why) + "}");
            // #endregion
            if (!solved)
                return false;
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " dealt with the " + (p.NeedFoe == "Spider" ? "spiders" : "rats") + " in their house themselves.");
            Clear(p);
            return true;
        }

        public static bool WantsToAsk(NpcProfile p)
        {
            return Has(p) && string.IsNullOrEmpty(p.NeedQuest) && p.Disposition >= AskOpinion && p.Status == "home";
        }

        public static void Clear(NpcProfile p)
        {
            p.NeedKind = "";
            p.NeedFoe = "";
            p.NeedText = "";
            p.NeedDay = -1;
            p.NeedQuest = "";
            p.NeedCause = "";
        }
    }
}
