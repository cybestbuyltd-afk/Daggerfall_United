// NPC Minds - threats and vile insults. People stop chatting and refuse to talk for a while;
// a threat on their life makes them flee and call the watch, or fight back if they are brave.
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcThreats
    {
        public const int VileInsult = 2, Threat = 3;
        const int ThreatRefuseMinutes = 720, InsultRefuseMinutes = 180, InsultsBeforeLeaving = 2;
        const int GuardCooldownMinutes = 60, HideDays = 1, BraveSkill = 50;

        static readonly string[] BraveJobs = { "guard", "adventurer", "smith", "hunter", "miner", "labourer" };
        static readonly string[] BraveTraits = { "gruff", "proud", "boastful", "brave", "fierce", "hot-tempered", "stubborn" };

        // Reason: a safety net when the model underrates an obvious threat ("i will kill you", "I'll cut your throat").
        static readonly System.Text.RegularExpressions.Regex ThreatWords = new System.Text.RegularExpressions.Regex(
            @"\b(i|i'll|ill|i will|i'm|im|i shall)\b(?:(?!\b(they|he|she|someone|somebody|people|guards?|men|bandits|others)\b)[^.?!]){0,25}" +
            @"\b(kill|murder|slay|gut|stab|behead|strangle|hang)\s+(you|ye|thee|your\s+(wife|husband|family|children|child|son|daughter|kin))\b" +
            @"|\b(i'll|i will|i'm going to)\s+(cut|slit)\s+your\s+throat\b|\byou(\s+are|'re)\s+(a\s+)?dead\s+(man|woman)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex Negated = new System.Text.RegularExpressions.Regex(
            @"\b(won'?t|will\s+not|wouldn'?t|would\s+never|never|not\s+going\s+to|not\s+here\s+to|don'?t\s+want\s+to|do\s+not\s+want\s+to|no\s+need\s+to|mean\s+no)\b[^.?!]{0,20}?\b(kill|murder|slay|hurt|harm|stab|attack|beat|burn)\b(\s+(you|anyone|anybody|your\s+\w+))?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // The player's own intent to harm ("I will hurt you", "we will burn your house")
        static readonly System.Text.RegularExpressions.Regex OwnHarm = new System.Text.RegularExpressions.Regex(
            @"\b(i|i'll|i will|i'm|im|i am|i shall|we|we'll|we will)\b(?:(?!\b(they|he|she|someone|somebody|people|guards?|men|bandits|others)\b)[^.?!]){0,20}" +
            @"\b(kill|murder|slay|hurt|gut|stab|beat|burn|strangle|end you)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Danger from someone else, or plain concern ("be careful, they may kill you if they see us")
        static readonly System.Text.RegularExpressions.Regex Warning = new System.Text.RegularExpressions.Regex(
            @"\b(they|he|she|someone|somebody|people|guards?|bandits|thieves|assassins|enemies|men|others|the\s+\w+)\b[^.?!]{0,25}\b(kill|murder|hurt|attack|hunt|come for|find|see)\b" +
            @"|\b(careful|beware|watch out|warn|warning|danger|dangerous|protect|stay safe|keep safe|hide)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Reason: "or else I'll have you arrested" is pressure through the law, not a threat on their life. The AI
        // sometimes rates it as one, and a brave NPC then attacks.
        static readonly System.Text.RegularExpressions.Regex LawThreat = new System.Text.RegularExpressions.Regex(
            @"\b(arrest(ed)?|jail(ed)?|prison|imprison(ed)?|the\s+(watch|guards?)|report\s+you|turn\s+you\s+in|lock(ed)?\s+(you\s+)?up)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Violence the player proposes against others ("we fight the two thieves", "help me kill those bandits")
        static readonly System.Text.RegularExpressions.Regex AimedElsewhere = new System.Text.RegularExpressions.Regex(
            @"\b(fight|attack|kill|slay|hunt|beat|ambush|deal\s+with|drive\s+(off|out)|face|stop|catch|arrest)\s+(the|those|these|that|this|them|some|a|an|two|three|four|five|\d+|bandits?|thieves|thief|skeletons?|rats?|wolves|undead|orcs?|goblins?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Harm aimed at the listener or their kin
        static readonly System.Text.RegularExpressions.Regex AtYou = new System.Text.RegularExpressions.Regex(
            @"\b(kill|murder|slay|hurt|harm|gut|stab|beat|burn|fight|attack|strangle|rob|end)\s+(you|ye|thee|your|yours)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Raises the reply's hostility to a threat when the player's own words clearly are one, and undoes a
        /// misread one: a warning about danger from others is concern, not a threat.
        /// </summary>
        public static void CheckWords(NpcReply r, string playerLine, int disposition = -100)
        {
            NpcTalkSense.StraightenWork(r);
            NpcTalkSense.NoticeRudeness(r, playerLine);
            if (string.IsNullOrEmpty(playerLine))
            {
                NpcTalkSense.ShowRudeness(r, playerLine);
                return;
            }
            // Reason: "I won't kill you" / "I'm not here to hurt anyone" is a reassurance, not a threat.
            string said = playerLine;
            playerLine = Negated.Replace(playerLine, " ");
            // Reason: when the AI judged the line a threat, its word stands and the word-list undo rules below do not apply.
            bool judgedThreat = NpcMeaning.Judged && NpcMeaning.Now.Player == NpcMeaning.Threat;
            bool threat = NpcMeaning.Judged ? judgedThreat : ThreatWords.IsMatch(playerLine);
            // #region agent log
            NpcHandover.Dbg("H49", "threat words", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                ",\"threat\":" + NpcHandover.B(threat) + ",\"hostility\":" + r.Hostility + "}");
            // #endregion
            if (!judgedThreat && said != playerLine && r.Hostility >= Threat && !ThreatWords.IsMatch(playerLine) && !OwnHarm.IsMatch(playerLine))
            {
                r.Hostility = 0;
                if (NpcReactions.IsHostile(r.Action) || r.Action == "slap")
                    r.Action = "none";
                r.EndConversation = false;
                return;
            }
            // Reason: "bring two watchmen and the four of us fight the two thieves" was rated a threat by the model and the
            // brave herbalist attacked the player - a fight she was asked to join, not one aimed at her. The meaning judge
            // made the same mistake ("threat") and a guard fighting for the player killed her, so its word does not stand here.
            // A later run rated the same line a vile insult (2), which would walk her away after two such requests.
            if ((r.Hostility >= VileInsult || threat) && AimedElsewhere.IsMatch(playerLine) && !AtYou.IsMatch(playerLine) && !ThreatWords.IsMatch(playerLine))
            {
                // #region agent log
                NpcHandover.Dbg("H143", "threat aimed elsewhere dropped", "{\"line\":" + NpcHandover.Q(NpcProfileStore.Clip(said, 120)) + ",\"action\":" + NpcHandover.Q(r.Action) + "}");
                // #endregion
                r.Hostility = 0;
                if (NpcReactions.IsHostile(r.Action) || r.Action == "slap")
                    r.Action = "none";
                r.EndConversation = false;
                return;
            }
            if (threat && !(judgedThreat && !OwnHarm.IsMatch(playerLine) && LawThreat.IsMatch(playerLine)))
            {
                r.Hostility = Threat;
                return;
            }
            if (!judgedThreat && (r.Hostility >= Threat || NpcReactions.IsHostile(r.Action)) && !OwnHarm.IsMatch(playerLine) && Warning.IsMatch(playerLine))
            {
                r.Hostility = 0;
                // Reason: "bandits robbed a merchant, will you warn the watch?" got "I will tell the next patrol" as call_guards,
                // and this reset dropped it - above the guards opinion it is the town's alarm (NpcAlarm), never aimed at the player.
                r.TownAlarm = r.Action == NpcReactions.CallGuards && disposition > NpcReactions.GuardsOpinion;
                if ((NpcReactions.IsHostile(r.Action) && !r.TownAlarm) || r.Action == "slap")
                    r.Action = "none";
                r.EndConversation = false;
                r.DispositionChange = Mathf.Max(0, r.DispositionChange);
                return;
            }
            if (r.Hostility >= Threat && !OwnHarm.IsMatch(playerLine) && LawThreat.IsMatch(playerLine))
            {
                r.Hostility = VileInsult;
                if (NpcReactions.IsHostile(r.Action))
                    r.Action = "none";
            }
            NpcTalkSense.ShowRudeness(r, said);
        }

        /// <summary>True when the player's own words threaten the listener's life ("I'll gut you"), reassurances excluded.</summary>
        public static bool ThreatensLife(string playerLine)
        {
            return !string.IsNullOrEmpty(playerLine) && ThreatWords.IsMatch(Negated.Replace(playerLine, " "));
        }

        /// <summary>Opinion change for the reply. Reason: a threat must hurt far more than the normal +-10 step.</summary>
        public static int OpinionChange(NpcReply r)
        {
            if (r.Hostility >= Threat)
                return Mathf.Clamp(r.DispositionChange, -35, -25);
            if (r.Hostility == VileInsult)
                return Mathf.Clamp(r.DispositionChange, -15, -8);
            if (r.Hostility == 1)
                return Mathf.Clamp(r.DispositionChange, -10, -4);
            return NpcSelfCorrect.Dispute(Mathf.Clamp(r.DispositionChange, -10, 10)); // Reason: who said what is no insult.
        }

        /// <summary>
        /// Handles a threat or repeated abuse: ends the talk, makes the NPC refuse to speak for a while and
        /// plans a reaction. Returns the line for the talk window, or null when the reply is handled normally.
        /// </summary>
        public static string React(NpcProfile p, NpcReply r)
        {
            NpcSession session = NpcSession.Current;
            bool inSession = session != null && session.Profile == p;
            if (r.Hostility >= VileInsult && inSession)
                session.Insults++;

            if (r.Hostility >= Threat)
            {
                r.EndConversation = true;
                RefuseFor(p, ThreatRefuseMinutes);
                NpcProfileStore.AddMemory(p, "The stranger threatened my life. I will not speak with them.");
                NpcTreatment.Note(p, NpcTreatment.Threat, -25, "threatened your life");
                string line = NpcReactions.Plan(p, ForcedReaction(p, r.Action), true);
                return line.Length > 0 ? line : "(" + p.Name + " backs away from you and will not say another word.)";
            }
            if (r.Hostility == VileInsult && inSession && session.Insults >= InsultsBeforeLeaving)
            {
                r.EndConversation = true;
                RefuseFor(p, InsultRefuseMinutes);
                NpcProfileStore.AddMemory(p, "The stranger kept insulting me, so I walked away.");
                NpcTreatment.Note(p, NpcTreatment.Insult, -10, "insulted you until you walked away");
                string line = NpcReactions.IsHostile(r.Action) ? NpcReactions.Plan(p, r.Action) : "";
                return line.Length > 0 ? line : "(" + p.Name + " has heard enough and turns away from you.)";
            }
            return null;
        }

        /// <summary>True while the watch was called in this town less than an hour ago.</summary>
        public static bool GuardsBusy(TownState town)
        {
            return town.LastGuardsMinute >= 0 && NpcProfileStore.CurrentMinute() - town.LastGuardsMinute < GuardCooldownMinutes;
        }

        /// <summary>The threatened NPC runs off and hides until tomorrow, screaming for the watch.</summary>
        public static void StartFlee(NpcProfile p, TownState town, NpcTarget target)
        {
            // Reason: quest and service NPCs must stay reachable, so they stand their ground.
            if (!p.Protected)
            {
                Vector3 pos;
                NpcReactions.HideTarget(target, out pos);
                p.Status = "hiding";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + HideDays;
            }
            // Reason: the words match what the body does - one who stays put is told as standing their ground, not as fleeing.
            NpcProfileStore.AddMemory(p, p.Protected ? "The stranger threatened to kill me. I was shaken, but I stood my ground."
                                                     : "The stranger threatened to kill me, so I ran and hid.");
            NpcWorldStore.AddEvent(town, p.Name + (p.Protected ? " was threatened by the stranger and called for help." : " fled in terror after the stranger threatened them."));
            NpcWorldStore.AddGossip(town, "The stranger threatened to kill " + p.Name + "!", -8);
            if (NpcMindsConfig.Settings.AllowHostility && !GuardsBusy(town))
            {
                NpcHud.Say(p.Name + (p.Protected ? " backs away, shouting for the watch!" : " runs away screaming for the watch!"));
                NpcReactions.SummonWatch(p, town);
            }
            else
            {
                NpcHud.Say(p.Name + (p.Protected ? " backs away from you, white with fear." : " runs away from you in terror!"));
            }
        }

        /// <summary>The protected call the watch, the brave fight back, the rest run away.</summary>
        internal static string ForcedReaction(NpcProfile p, string aiAction)
        {
            if (p.Protected)
                return NpcReactions.CallGuards;
            if (aiAction == NpcReactions.Defender || aiAction == NpcReactions.DriveOut)
                return aiAction;
            // Reason: brave is not a fixed thing - one who is already frightened, unwell or once burnt runs (NpcNerve).
            return IsBrave(p) && NpcNerve.Holds(p) && SocietySim.CanAct(p) ? NpcReactions.Fight : NpcReactions.Flee;
        }

        public static bool IsBrave(NpcProfile p)
        {
            if (p == null)
                return false;
            if (p.Skill >= BraveSkill)
                return true;
            foreach (string job in BraveJobs)
            {
                if (p.Occupation == job)
                    return true;
            }
            string traits = (p.Personality ?? "").ToLowerInvariant();
            foreach (string t in BraveTraits)
            {
                if (traits.Contains(t))
                    return true;
            }
            // Reason: T3.06 - numbered courage from life events counts, not only personality words.
            LifeState life = NpcSimStore.Life(p);
            return life != null && life.Courage >= 60;
        }

        static void RefuseFor(NpcProfile p, int minutes)
        {
            p.RefuseUntil = Mathf.Max(p.RefuseUntil, NpcProfileStore.CurrentMinute() + minutes);
        }
    }
}
