// NPC Minds - persuade, intimidate, bribe. When the player's line tries one of these, the player's real skills
// (Etiquette with the well-born, Streetwise with common folk, Personality, Strength, gold) decide the outcome,
// and the AI is told the result so it plays it out. The skills used are trained as in vanilla.
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcSkillCheck
    {
        static readonly Regex Bribe = new Regex(@"\b(bribe|i('ll| will)? (give|pay|offer) you|take (this|these)|for your trouble|make it worth your while|(gold|coins?|septims?) (for|if) you)\b", RegexOptions.IgnoreCase);
        static readonly Regex Amount = new Regex(@"(\d+)\s*(gold|coins?|septims?|drakes?)?", RegexOptions.IgnoreCase);
        static readonly Regex Silence = new Regex(@"\b(quiet|silence|silent|secret|forget what you saw|keep (it|this) to yourself|invest\w*|share|business|partner|buy|sell|room|meal|heal\w*)\b", RegexOptions.IgnoreCase);
        // Reason: "go to the Dwarf and Huntsman and tell the innkeeper I'm late - I'll pay you 5 gold" rolled a bribe; the NPC was
        // told to refuse "a bribe", called the wage one and the errand was lost. Gold for an honest errand is its wage.
        static readonly Regex Wage = new Regex(@"\b(carry|deliver|tell|bring|fetch|go to|run to|take (this|it|a message|word)|pass (on|along)|send word)\b", RegexOptions.IgnoreCase);
        // Reason: "lend me 5 gold? I'll pay you back tomorrow" rolled a bribe of 5 gold; the NPC refused "too little" for a loan.
        internal static readonly Regex Loan = new Regex(@"\b(lend|loan|borrow|pay (you|it) back|repay)\b", RegexOptions.IgnoreCase);
        static readonly Regex Persuade = new Regex(@"\b(convince|trust me|believe me|i swear|you have my word|be reasonable|listen to me|hear me out|for the good of|i insist|i beg you|it'?s important|it is important|please,? tell me)\b", RegexOptions.IgnoreCase);
        static readonly Regex Intimidate = new Regex(@"\b(or else|you will regret|you'll regret|i will hurt|i'll hurt|don't make me|you'd better|you better|last warning|i will make you)\b", RegexOptions.IgnoreCase);

        static readonly string[] HighBorn = { "courtier", "banker", "priest", "scholar", "jeweller", "guild member" };

        /// <summary>A note for the AI about a persuade/intimidate/bribe attempt in this line, or "".</summary>
        public static string Roll(NpcProfile p, string playerLine)
        {
            // Reason: a bribe or win from a line whose reply never arrived must not be charged or counted on this one.
            Reset();
            if (string.IsNullOrEmpty(playerLine) || GameManager.Instance.PlayerEntity == null)
                return "";
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            // Reason: hush money, investing and buying are paid by their own actions; rolling a bribe too would charge twice.
            // #region agent log
            if (Bribe.IsMatch(playerLine) && Amount.IsMatch(playerLine))
                NpcHandover.Dbg("H78", "bribe or wage", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"wage\":" + NpcHandover.B(Wage.IsMatch(playerLine)) + ",\"silence\":" + NpcHandover.B(Silence.IsMatch(playerLine)) + ",\"loan\":" + NpcHandover.B(Loan.IsMatch(playerLine)) + "}");
            // #endregion
            if (Bribe.IsMatch(playerLine) && Amount.IsMatch(playerLine) && !Silence.IsMatch(playerLine) && !Wage.IsMatch(playerLine) && !Loan.IsMatch(playerLine))
                return TryBribe(p, pe, Amount.Match(playerLine));
            if (Intimidate.IsMatch(playerLine))
                return TryIntimidate(p, pe);
            if (Persuade.IsMatch(playerLine))
                return TryPersuade(p, pe, KindPersuade);
            return "";
        }

        const int TriesPerDay = 3;
        static readonly System.Collections.Generic.Dictionary<string, int> failedToday = new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>
        /// True when the player already failed to sway this person too often today. Reason: without a limit, saying
        /// "trust me" again and again rolled until it won - every refusal could be talked away.
        /// </summary>
        static bool WornOut(NpcProfile p)
        {
            int n;
            return failedToday.TryGetValue(p.Key + "|" + NpcProfileStore.CurrentDay(), out n) && n >= TriesPerDay;
        }

        static void Failed(NpcProfile p)
        {
            if (failedToday.Count > 200)
                failedToday.Clear();
            string k = p.Key + "|" + NpcProfileStore.CurrentDay();
            int n;
            failedToday.TryGetValue(k, out n);
            failedToday[k] = n + 1;
        }

        const string WornOutNote = "\n(SKILL CHECK - the stranger has pressed you again and again today and you are tired of it: if they try to sway you, you will not be swayed today, whatever they say. ";

        // Reason: the roll is made before the reply from a word guess, so the AI is told the outcome only as "if they truly
        // try this"; its skill training, fear, failed tries and won-over state count only once the reply's meaning agrees.
        const string KindPersuade = "persuade", KindIntimidate = "intimidate", KindBribe = "bribe", KindPlead = "plead";
        static string stagedKey, stagedKind;
        static bool stagedOk;
        static DFCareer.Skills stagedSkill;
        static int stagedValue;
        static short stagedTally;

        static void Stage(NpcProfile p, string kind, DFCareer.Skills skill, int value, bool ok, short tally)
        {
            stagedKey = p.Key;
            stagedKind = kind;
            stagedOk = ok;
            stagedSkill = skill;
            stagedValue = value;
            stagedTally = tally;
        }

        static string TryPersuade(NpcProfile p, PlayerEntity pe, string kind)
        {
            rolledKey = p.Key;
            if (WornOut(p))
                return WornOutNote + NpcBrain.GameTag + ")";
            DFCareer.Skills skill = Speech(p);
            int value = pe.Skills.GetLiveSkillValue(skill);
            int roll = value / 2 + pe.Stats.LivePersonality / 2 + p.Disposition / 4 + UnityEngine.Random.Range(-25, 26);
            bool ok = roll >= 50;
            rolledKey = p.Key;
            if (ok) WonKey = Convinced = p.Key;
            Stage(p, kind, skill, value, ok, (short)(ok ? 2 : 1));
            return ok
                ? "\n(SKILL CHECK - if the stranger is truly trying to talk you round, their words are convincing (" + Name(skill) + "): you are persuaded and agree, unless it goes truly against your nature. " + NpcBrain.GameTag + ")"
                : "\n(SKILL CHECK - if the stranger is truly trying to talk you round, their words fail to convince you (" + Name(skill) + "): you are not swayed this time. " + NpcBrain.GameTag + ")";
        }

        static string TryIntimidate(NpcProfile p, PlayerEntity pe)
        {
            rolledKey = p.Key;
            if (WornOut(p))
                return WornOutNote + NpcBrain.GameTag + ")";
            int value = pe.Skills.GetLiveSkillValue(DFCareer.Skills.Streetwise);
            int roll = pe.Stats.LiveStrength / 2 + pe.Level * 2 + value / 4 + UnityEngine.Random.Range(-20, 21);
            bool ok = roll >= 40 + p.Skill / 2;
            if (ok)
                WonKey = Convinced = p.Key;
            Stage(p, KindIntimidate, DFCareer.Skills.Streetwise, value, ok, 1);
            return ok
                ? "\n(SKILL CHECK - if the stranger is truly trying to frighten you into something, they frighten you: you give in to what they demand, but you will remember this. " + NpcBrain.GameTag + ")"
                : "\n(SKILL CHECK - if the stranger is truly trying to frighten you, you are not afraid of them: you stand your ground, mock them, or threaten to call the guards. " + NpcBrain.GameTag + ")";
        }

        static string TryBribe(NpcProfile p, PlayerEntity pe, Match m)
        {
            int amount;
            if (!int.TryParse(m.Groups[1].Value, out amount) || amount <= 0)
                amount = 20 + pe.Level * 5;
            rolledKey = p.Key;
            if (pe.GoldPieces < amount)
                return "\n(If the stranger offers you " + amount + " gold, you can see they do not have that much. " + NpcBrain.GameTag + ")";
            int value = pe.Skills.GetLiveSkillValue(DFCareer.Skills.Streetwise);
            bool greedy = p.Personality.Contains("greedy") || p.Occupation == "thief" || p.Gold < 30;
            bool honest = p.Personality.Contains("honest") || p.Personality.Contains("pious") || p.Occupation == "priest";
            int roll = value / 3 + amount * 100 / Mathf.Max(40, p.Gold + 40) + (greedy ? 25 : 0) - (honest ? 30 : 0) + UnityEngine.Random.Range(-15, 16);
            bool ok = roll >= 40;
            Stage(p, KindBribe, DFCareer.Skills.Streetwise, value, ok, 1);
            if (!ok)
                return "\n(SKILL CHECK - if the stranger is truly offering you " + amount + " gold as a bribe, you refuse it" + (honest ? " and are offended they tried." : ": it is not enough.") + " " + NpcBrain.GameTag + ")";
            // Reason: the gold moves only when the reply arrives; a failed call must not take the player's gold.
            bribeKey = p.Key;
            WonKey = Convinced = p.Key;
            bribeAmount = amount;
            // #region agent log
            NpcHandover.Dbg("H12", "bribe staged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"amount\":" + amount + "}");
            // #endregion
            return "\n(SKILL CHECK - if the stranger is truly offering you " + amount + " gold as a bribe, you take it: do what they paid for, unless it is monstrous. " + NpcBrain.GameTag + ")";
        }

        /// <summary>The NPC the player just won over (convinced, frightened or bribed); read once by NpcPlanTalk.</summary>
        public static string WonKey;
        static string bribeKey;
        static int bribeAmount;

        /// <summary>Who was won over by this line's roll; unlike WonKey it is not consumed, it lasts until the next line.</summary>
        public static string Convinced;
        static string rolledKey;

        /// <summary>A persuade roll for a line that pleads for someone, unless this line already rolled one.</summary>
        public static string Plead(NpcProfile p)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (p == null || pe == null || rolledKey == p.Key)
                return "";
            return TryPersuade(p, pe, KindPlead);
        }

        static readonly Regex Agree = new Regex(@"\b(yes|deal|agreed?|fine|ok(ay)?|alright|here you go|take it|i'?ll pay|i will pay)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// Gold the player really agreed to pay: a number in their own line, or the price the NPC named in the last lines
        /// when this line agrees to it. 0 = no consent. Reason: the AI's number alone must never move the player's gold.
        /// </summary>
        public static int AgreedGold(NpcProfile p, string playerLine, int asked)
        {
            // Reason: "no, not for 50" names a number but is a refusal; the AI's answer says which it is.
            bool refused = NpcMeaning.Or(NpcMeaning.No(), false);
            bool agrees = NpcMeaning.Judged ? NpcMeaning.Now.Answer == "yes" || NpcMeaning.Now.Player == NpcMeaning.Pay : Agree.IsMatch(playerLine ?? "");
            // #region agent log
            NpcHandover.Dbg("H49", "agreed gold", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"refused\":" + NpcHandover.B(refused) +
                ",\"agrees\":" + NpcHandover.B(agrees) + ",\"asked\":" + asked + "}");
            // #endregion
            if (refused)
                return 0;
            int n;
            Match m = Amount.Match(playerLine ?? "");
            if (m.Success && int.TryParse(m.Groups[1].Value, out n) && n > 0)
                return n;
            if (asked <= 0 || p == null || !agrees)
                return 0;
            for (int i = p.Chat.Count - 1; i >= 0 && i >= p.Chat.Count - 4; i--)
                if (Regex.IsMatch(p.Chat[i], @"\b" + asked + @"\b"))
                    return asked;
            return 0;
        }

        public static void Reset()
        {
            WonKey = null;
            Convinced = null;
            rolledKey = null;
            bribeKey = null;
            bribeAmount = 0;
            stagedKey = null;
            stagedKind = null;
        }

        /// <summary>
        /// The roll made while the prompt was built becomes real only when the reply arrives, and (when the AI judged the
        /// line) only if the player really tried that: skill training, fear, failed tries, the won-over state and the bribe.
        /// </summary>
        public static void Settle(NpcProfile p, bool fromAi)
        {
            if (p == null || stagedKey != p.Key)
                return;
            string kind = stagedKind;
            stagedKey = null;
            // Reason: a plea is triggered by NpcPersuade naming a real person, not by these word lists, so it is not re-judged.
            string meant = NpcMeaning.Now.Player;
            bool real = !NpcMeaning.Judged || kind == KindPlead || meant == kind ||
                        (kind == KindIntimidate && meant == NpcMeaning.Threat);
            // #region agent log
            NpcHandover.Dbg("H49", "skill check settle", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(kind) +
                ",\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(meant) + ",\"ok\":" + NpcHandover.B(stagedOk) +
                ",\"real\":" + NpcHandover.B(real) + "}");
            // #endregion
            if (!real)
            {
                if (Convinced == p.Key)
                    Convinced = null;
                bribeKey = null;
                return;
            }
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player != null)
                player.TallySkill(stagedSkill, stagedTally);
            Show(kind == KindBribe ? "Bribe" : kind == KindIntimidate ? "Intimidate" : "Persuade", stagedSkill, stagedValue, stagedOk);
            if (!stagedOk && kind != KindBribe)
                Failed(p);
            else if (kind == KindIntimidate)
                p.Fear = Mathf.Min(100, p.Fear + 30);
            if (bribeKey != p.Key)
                return;
            int amount = bribeAmount;
            bribeKey = null;
            // #region agent log
            NpcHandover.Dbg("H12", fromAi ? "bribe settled" : "bribe dropped (no AI reply)", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"amount\":" + amount + "}");
            // #endregion
            if (!fromAi)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe.GoldPieces < amount)
                return;
            pe.GoldPieces -= amount;
            p.Gold += amount;
            NpcProfileStore.AddMemory(p, "The stranger paid me " + amount + " gold to look the other way.");
        }

        static DFCareer.Skills Speech(NpcProfile p)
        {
            foreach (string job in HighBorn)
                if (p.Occupation == job) return DFCareer.Skills.Etiquette;
            return p.BuildingType == "Palace" ? DFCareer.Skills.Etiquette : DFCareer.Skills.Streetwise;
        }

        static void Show(string what, DFCareer.Skills skill, int value, bool ok)
        {
            NpcHud.Say(what + " (" + Name(skill) + " " + value + "): " + (ok ? "success" : "failed"), 3f);
        }

        static string Name(DFCareer.Skills skill)
        {
            return DaggerfallWorkshop.DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
        }
    }
}
