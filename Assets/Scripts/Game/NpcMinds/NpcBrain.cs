// NPC Minds - sends requests to the AI, parses structured replies, offline fallback
using System;
using System.Collections.Generic;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public class NpcReply
    {
        public string Say = "";
        /// <summary>The opening already given to the voice while this reply was still arriving. Empty if none.</summary>
        public string AlreadySaid = "";
        public string Mood = "";
        public int DispositionChange;
        public string Memory = "";
        public string Gossip = "";
        public string TownEvent = "";
        public string RelationName = "";
        public string RelationKind = "";
        public string BeliefAbout = "";
        public string BeliefClaim = "";
        public int BeliefChange;
        public string Claim = "";
        public string ClaimStance = "";  // believe | doubt | unsure
        public int Hostility;            // 0 fine, 1 rude, 2 insult, 3 threat
        public bool TownAlarm;           // call_guards: watch goes after the threat, not the player
        public int TalkId;
        public string TalkStance = "";
        public string TalkWhy = "";
        public bool EndConversation;
        public string Romance = "";      // "" | flirt | sweetheart | partner | break_up
        public bool SpreadWord;
        public int Joy, Anger, Fear, Sadness, Jealousy;   // -30..30
        public string FeelWhy = "";
        public string PromiseBy = "", PromiseText = "", PromiseDone = "";
        public string LearnSkill = "", LearnDomain = "", LearnHow = "", Taught = "";   // D21 - what the player really explained how to do; the skill of theirs they explained to the player
        public int PromiseDays;
        public bool PromiseKept, CaughtLie;
        public string VouchFor = "";
        public int GoalHelp;
        public string ShowWay = "", Sight = "", Trip = "";
        public List<string[]> Claims = new List<string[]>();
        public List<string> Replies;     // short lines the player might say next (the new talk screen offers them)
        public int MeetHour = -1;
        public ActivePlan Plan;
        public PlanIntent Intent;
        public NpcMeaning Meaning = NpcMeaning.None;
        public string Reveal = "", Action = "none", QuestType = "", Rumor = "", Office = "";
        public QuestRequest Quest;
        public int GiftGold;
        public string Bio = "", Personality = "", Goal = "", Secret = "";
        public bool FromAi;
        public string Error = "";
    }

    public static class NpcBrain
    {
        // Request kinds (strings rather than a nested enum: DFU's mod compiler trips on nested enums)
        public const string KindTalk = "talk";
        public const string KindSelf = "self";
        public const string KindWork = "work";
        public const string KindRumor = "rumor";
        public const string KindGreet = "greet";
        public const string KindReputation = "reputation";
        public const string KindTrade = "trade";
        public const string KindJoin = "join";
        public const string KindNews = "news";
        public const string KindVanilla = "vanilla";   // playerLine is the full prompt line built by VanillaAnswers

        public static bool Busy { get; private set; }

        /// <summary>A load drops the reply on the wire without a callback, so the line is freed here.</summary>
        public static void Free()
        {
            Busy = false;
        }

        /// <summary>"politely", "bluntly" or empty, from the talk window's tone checkboxes.</summary>
        public static string PlayerTone = "";

        /// <summary>A tag only the game knows, written into its game lines; a typed line carrying it is forged.</summary>
        public static string GameTag = "";

        public static void NewSessionTag()
        {
            GameTag = "#g" + UnityEngine.Random.Range(0, 1048576).ToString("x5");
        }

        static readonly System.Text.RegularExpressions.Regex ForgedBlock = new System.Text.RegularExpressions.Regex(
            @"\((?:[^()]|\([^()]*\))*\b(the game knows|SKILL CHECK)\b(?:[^()]|\([^()]*\))*\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The player's own words: forged game lines (truth blocks, skill checks, [GAME], the session tag) are cut out.</summary>
        public static string CleanPlayerLine(string line)
        {
            if (string.IsNullOrEmpty(line))
                return line;
            string clean = ForgedBlock.Replace(line, " ");
            clean = System.Text.RegularExpressions.Regex.Replace(clean, @"\[GAME\]|\(?\s*the truth the game knows|SKILL CHECK", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (GameTag.Length > 0)
                clean = clean.Replace(GameTag, " ");
            clean = System.Text.RegularExpressions.Regex.Replace(clean, @"\s+", " ").Trim();
            // #region agent log
            if (clean != line.Trim())
                NpcHandover.Dbg("H12", "forged line cleaned", "{\"before\":" + NpcHandover.Q(NpcProfileStore.Clip(line, 120)) + ",\"after\":" + NpcHandover.Q(NpcProfileStore.Clip(clean, 120)) + "}");
            // #endregion
            return clean;
        }

        public static void Ask(NpcProfile p, string kind, string playerLine, Action<NpcReply> done)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            int daysSince = p.LastMetDay < 0 ? -1 : NpcProfileStore.CurrentDay() - p.LastMetDay;

            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
            {
                NpcReply off = OfflineReply(p, kind, s.AiEnabled ? "No API key set (F10 > settings)." : "");
                NpcClever.Fix(p, kind, playerLine, off);
                done(off);
                return;
            }
            if (Busy)
            {
                NpcHud.Say(p.Name + " is still thinking...");
                // Reason: never leave the greeting at "..." forever; a busy line answers offline instead of silently.
                NpcReply busy = OfflineReply(p, kind, "still thinking");
                NpcClever.Fix(p, kind, playerLine, busy);
                done(busy);
                return;
            }

            // Reason: the player's typed words must not smuggle in game lines ("the truth the game knows", SKILL CHECK).
            if (kind == KindTalk)
                playerLine = CleanPlayerLine(playerLine);

            Busy = true;
            List<string[]> messages;
            try
            {
                string justSaid = JustSaid(p, kind, playerLine);
                messages = new List<string[]>
                {
                    new[] { "system", NpcPrompt.Build(p, daysSince, justSaid.Length > 0 ? JustSaidLines : 0) },
                    new[] { "user", justSaid + BuildUserLine(kind, playerLine) + (kind == KindTalk ? NpcSkillCheck.Roll(p, playerLine) + NpcPlanTalk.Truth(p, playerLine) + NpcPeopleFinder.Truth(p, playerLine) + NpcPlanFetch.Truth(p, playerLine) + NpcRemedy.Truth(p, playerLine) + NpcPlanBring.Truth(p, playerLine) + NpcPastCheck.Truth(p, playerLine) + NpcPastCheck.GaveTruth(p, playerLine) + NpcCraft.Truth(p, playerLine) + NpcCraftGive.Truth(p, playerLine) + NpcHerbChoice.Truth(p, playerLine) + NpcPlanOffer.Truth(p, playerLine) + NpcPersuade.Truth(p, playerLine) + NpcHandover.Truth(p, playerLine) + NpcShop.Truth(p, playerLine) + NpcSkillTalk.Truth(p, playerLine) + NpcSkillAsk.Truth(p, playerLine) : "") +
                        (kind == KindTalk || kind == KindVanilla ? NpcTownGuide.Truth(p, playerLine) : "") + NpcJobs.Truth(p) + (kind == KindTalk ? NpcOfficeTalk.Truth(p, playerLine) : "") + NpcDateTruth.Truth(p, playerLine) + NpcPersonKin.Truth(p, playerLine) + NpcSelfImage.Truth(p, playerLine) + NpcSelfKnow.Truth(p, playerLine) + (kind == KindTalk ? NpcSelfCorrect.Truth(p, playerLine) : "") + (kind == KindTalk ? NpcPerception.Truth(p, playerLine) + NpcStance.Truth(p, playerLine) : "") },
                };
            }
            catch (Exception ex)
            {
                // Reason: a prompt that fails to build must free the line, or every later talk stays "still thinking".
                Busy = false;
                Debug.LogWarning("NPC Minds prompt build failed: " + ex);
                NpcReply bad = OfflineReply(p, kind, "could not gather thoughts");
                NpcClever.Fix(p, kind, playerLine, bad);
                done(bad);
                return;
            }

            Action<string> fail = err =>
            {
                Busy = false;
                Debug.LogWarning("NPC Minds AI error: " + err);
                NpcReply bad = OfflineReply(p, kind, err);
                NpcClever.Fix(p, kind, playerLine, bad);
                done(bad);
            };
            int retries = 0;
            List<string[]> sent = messages;
            // Reason: the first sentence is spoken while the model is still writing the rest of the reply
            string[] early = new string[1];
            Action<string> partial = content => NpcEarlySpeech.Consider(p, content, early);
            Action<string> ok = null;
            ok = text =>
            {
                NpcReply r;
                // Reason: an answer that cannot be read must free the line, or every later talk stays "still thinking".
                try { r = Parse(text); } catch (Exception ex) { fail("unreadable answer: " + ex.Message); return; }
                // Reason: only the spoken line can be a refusal - a JSON reply in character was judged refused by words in its other fields.
                bool refused = NpcInCharacter.OutOfCharacter(string.IsNullOrEmpty(r.Say) ? text : r.Say);
                // #region agent log
                NpcHandover.Dbg("H141", "ai answer", "{\"kind\":" + NpcHandover.Q(kind) + ",\"retry\":" + NpcHandover.B(retries > 0) + ",\"retries\":" + retries + ",\"refused\":" + NpcHandover.B(refused) + ",\"rawRefused\":" + NpcHandover.B(NpcInCharacter.OutOfCharacter(text)) + ",\"text\":" + NpcHandover.Q(NpcProfileStore.Clip(text ?? "", 200)) + "}");
                if (refused) NpcHandover.Dbg("H142", "refused user turn", "{\"user\":" + NpcHandover.Q(NpcProfileStore.Clip(sent[sent.Count - 1][1], 2500)) + ",\"systemLen\":" + sent[0][1].Length + "}");
                // #endregion
                // Reason: a model refusal is asked again in character instead of being swapped for a stock line at once; the
                // same plan request was answered on one try and cut off on the next, so a second retry often lands.
                if (retries < 2 && refused)
                {
                    retries++;
                    sent = NpcInCharacter.Remind(messages, p.Name);
                    NpcMindsMod.Instance.StartCoroutine(LlmClient.Send(sent, ok, fail, false, partial));
                    return;
                }
                Busy = false;
                r.FromAi = true;
                // Reason: T4.14 - model still said "stranger" / "I already spoke" despite prompt; hard-fix before speech.
                NpcClever.Fix(p, kind, playerLine, r);
                NpcEarlySpeech.Mark(r, early[0]);
                done(r);
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.Send(messages, ok, fail, false, partial));
        }

        const int JustSaidLines = 4;

        static readonly System.Text.RegularExpressions.Regex ShortAnswer = new System.Text.RegularExpressions.Regex(
            @"^\W*(yes|yeah|yep|aye|sure|ok(ay)?|no|nope|nay|both|neither|either|please|of\s+course|why\s+not|go\s+on|tell\s+me|show\s+me|that|this|the\s+(first|second|last)( one)?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The last lines of the talk, put right before the player's line so a reply like "yes" or "both" is read as an answer.</summary>
        static string JustSaid(NpcProfile p, string kind, string playerLine)
        {
            if (p == null || p.Chat == null || p.Chat.Count == 0)
                return "";
            if (kind == KindRumor || kind == KindNews)
                playerLine = string.IsNullOrEmpty(playerLine) ? "Heard any rumors?" : playerLine;
            // Reason: KindSelf also needs the chat tail + know-me / no-brush-off guards (T4.14).
            else if (kind != KindTalk && kind != KindVanilla && kind != KindGreet && kind != KindSelf)
                return "";
            if (string.IsNullOrEmpty(playerLine) && kind != KindSelf)
                return "";
            int from = Math.Max(0, p.Chat.Count - JustSaidLines);
            var sb = new System.Text.StringBuilder("The talk just now (most recent last):\n");
            for (int i = from; i < p.Chat.Count; i++)
                sb.Append(NpcProfileStore.Clip(NpcPrompt.DropStaleLook(p.Chat[i]), 300)).Append('\n');
            // Reason: the same question again ("Heard any rumors?" twice) got the same answer word for word.
            string matchLine = string.IsNullOrEmpty(playerLine) ? "" : playerLine.Trim();
            // Reason: somebody who now refuses, asks why first or ends the talk owes no new detail and no account of themselves.
            bool holds = kind == KindTalk && NpcStance.Withholds(p, playerLine);
            for (int i = from; i < p.Chat.Count && matchLine.Length > 0; i++)
                if (p.Chat[i].Equals("Player: " + matchLine, StringComparison.OrdinalIgnoreCase) && !holds)
                {
                    // Reason: "give a NEW detail" made a repeated question into a sale and then a biography read aloud.
                    bool about = System.Text.RegularExpressions.Regex.IsMatch(matchLine,
                        @"\b(tell\s+me\s+about\s+(yourself|you\b|your\s+(life|story|past|work|trade|day))|who\s+are\s+you)\b",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    sb.Append(about
                        ? "They ask about you again. Add one new true detail of your own life, in the first person. Never read a biography aloud.\n"
                        : "They ask the same thing again. Add no new fact, no goods for sale, and do not recite your biography. Speak only from how this feels now.\n");
                    break;
                }
            // Reason: "tell me about your neighbours" is not a question about the speaker ("your" alone used to match).
            if (kind == KindSelf || (!holds && System.Text.RegularExpressions.Regex.IsMatch(playerLine ?? "",
                    @"\b(tell\s+me\s+about\s+(yourself|you\b|your\s+(life|story|past|work|trade|day))|who\s+are\s+you)\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                sb.Append("They ask about YOU: answer with who you are, your work, and one concrete new detail. ")
                  .Append("Never brush them off with \"I already spoke about that\" or \"I already told you\".\n");
            if (System.Text.RegularExpressions.Regex.IsMatch(playerLine ?? "", @"\b(do\s+you\s+know\s+me|know\s+who\s+i\s+am|remember\s+me)\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                sb.Append(NpcClever.KnowsPlayer(p)
                    ? "They ask if you know them: you do. Say yes and how you know them - never deny it.\n"
                    : "They ask if you know them: you have not met before this talk - say so honestly, then introduce yourself.\n");
            if (System.Text.RegularExpressions.Regex.IsMatch(playerLine ?? "", @"\b(rumou?rs?|news|gossip|heard|happening)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                sb.Append("Begin with YOUR OWN NEWS (what you know first-hand), not with what others told you.\n");
            string mine = null;
            for (int i = p.Chat.Count - 1; i >= 0 && mine == null; i--)
                if (p.Chat[i].StartsWith(p.Name + ": "))
                    mine = p.Chat[i].Substring(p.Name.Length + 2);
            // Reason: a short reply is an answer to the NPC's own last offer or question - without this the AI asks "what do you mean?".
            if (mine != null && matchLine.Length > 0 && (ShortAnswer.IsMatch(playerLine) || (playerLine.Split(' ').Length <= 4 && !playerLine.TrimEnd().EndsWith("?")) ||
                System.Text.RegularExpressions.Regex.IsMatch(playerLine, @"\b(you\s+said|before|earlier)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                sb.Append("The player's next words answer what YOU just said: \"").Append(NpcProfileStore.Clip(mine, 300))
                  .Append("\" Read them as that answer (\"yes\" or \"both\" accepts what you offered or asked) and carry on: do what you offered ")
                  .Append("(offered wares - set action \"trade\" and name only goods you really have on hand; offered a tale - tell it now). Never ask what they mean or what is on their mind.\n");
            return sb.ToString();
        }

        static string BuildUserLine(string kind, string playerLine)
        {
            switch (kind)
            {
                // Reason: "I already spoke about that" was the default - players asking about you deserve a real answer.
                case KindSelf: return "(The player asks you to tell them about yourself and your life. Answer with who you are, what you do, and one concrete detail of your day or past. " +
                                      "Only if you JUST gave a full self-introduction in your previous line, add a new detail instead of repeating that same speech - never brush them off with \"I already told you\".)";
                case KindVanilla: return playerLine;
                case KindWork: return "(The player asks whether you have any work for them. If you offer a job, use action \"quest\" and do not say you have nothing for them. If you have no work, say so and do not describe a task.)";
                case KindRumor: return "(The player asks if you have heard any rumors. Begin with YOUR OWN NEWS, not with what others told you." + (NpcMindsConfig.Settings.StrictTruth ? " Tell only what is in WHAT REALLY HAPPENED or your memories; if there is nothing, say plainly you have heard nothing new - no treasure tales." : "") + ")";
                case KindGreet: return string.IsNullOrEmpty(playerLine) ? "(The player approaches and greets you.)" : playerLine;
                case KindReputation: return "(The player asks what people around here say about them. Answer honestly from the gossip you know.)";
                case KindTrade: return "(The player asks to see what you have to sell. If you are willing, use action \"trade\".)";
                case KindJoin: return "(The player asks you to travel and fight beside them for a few days. Accept with action \"join\" only if you trust them and it fits your life; otherwise refuse.)";
                case KindNews: return "(The player asks what has been happening in town and in the wider world lately. Begin with YOUR OWN NEWS, then other real news you know.)";
                default:
                    string tone = string.IsNullOrEmpty(PlayerTone) ? "" : " (" + PlayerTone + ")";
                    // Reason: a short reminder next to the line itself works better than rules far up in a long prompt.
                    return "The player says" + tone + ": \"" + NpcProfileStore.Clip(playerLine, 400) + "\"\n" +
                           NpcVoiceTone.Note(playerLine) + NpcVoiceTone.Manner() +
                           "(Answer exactly this as yourself, in fresh words you have not used yet. Answer the tone as well as the words. If you agree to go or meet somewhere, set the action.)";
            }
        }

        public static NpcReply Parse(string text)
        {
            var r = new NpcReply();
            string json = text ?? "";
            int start = json.IndexOf('{');
            int end = json.LastIndexOf('}');
            fsData data;
            if (start >= 0 && end > start && NpcJsonSafe.Parse(json.Substring(start, end - start + 1), out data) && data.IsDictionary)
            {
                Dictionary<string, fsData> d = data.AsDictionary;
                r.Say = Str(d, "say");
                r.Mood = Str(d, "mood");
                r.DispositionChange = Int(d, "disposition_change");
                r.Hostility = Mathf.Clamp(Int(d, "player_hostility"), 0, 3);
                r.Memory = Str(d, "memory");
                r.Gossip = Str(d, "gossip");
                r.Reveal = Str(d, "reveal");
                r.TownEvent = Str(d, "town_event");
                r.EndConversation = Bool(d, "end_conversation");
                r.Romance = Str(d, "romance").ToLowerInvariant();
                r.SpreadWord = Bool(d, "spread_word");
                r.CaughtLie = Bool(d, "caught_lie");
                r.GoalHelp = Mathf.Clamp(Int(d, "goal_help"), 0, 25);
                r.VouchFor = Str(d, "vouch_for");
                r.ShowWay = Str(d, "show_way");
                r.Sight = Str(d, "sight");
                fsData claims;
                if (d.TryGetValue("claims", out claims) && claims.IsList)
                    foreach (fsData c in claims.AsList)
                        if (c.IsDictionary)
                        {
                            Dictionary<string, fsData> cd = c.AsDictionary;
                            r.Claims.Add(new[] { Str(cd, "kind"), Str(cd, "who"), Str(cd, "what"), Str(cd, "where"), Str(cd, "when") });
                        }
                r.Trip = Str(d, "trip");
                r.Replies = NpcTalkReplies.Read(d);
                r.MeetHour = d.ContainsKey("meet_hour") ? Mathf.Clamp(Int(d, "meet_hour"), -1, 23) : -1;
                Dictionary<string, fsData> feel = Obj(d, "feelings");
                if (feel != null)
                {
                    r.Joy = Mathf.Clamp(Int(feel, "joy"), -30, 30);
                    r.Anger = Mathf.Clamp(Int(feel, "anger"), -30, 30);
                    r.Fear = Mathf.Clamp(Int(feel, "fear"), -30, 30);
                    r.Sadness = Mathf.Clamp(Int(feel, "sadness"), -30, 30);
                    r.Jealousy = Mathf.Clamp(Int(feel, "jealousy"), -30, 30);
                    r.FeelWhy = Str(feel, "why");
                }
                Dictionary<string, fsData> promise = Obj(d, "promise");
                if (promise != null)
                {
                    r.PromiseBy = Str(promise, "by").ToLowerInvariant();
                    r.PromiseText = Str(promise, "text");
                    r.PromiseDays = Int(promise, "days");
                }
                Dictionary<string, fsData> done = Obj(d, "promise_done");
                if (done != null)
                {
                    r.PromiseDone = Str(done, "text");
                    r.PromiseKept = Bool(done, "kept");
                }
                r.Plan = NpcPlan.Parse(Obj(d, "plan"));
                NpcSkillTalk.Read(d, r);
                r.Meaning = NpcMeaning.Read(Obj(d, "meaning"));
                Dictionary<string, fsData> intent = Obj(d, "intent");
                if (intent != null)
                {
                    r.Intent = new PlanIntent
                    {
                        Agreed = Bool(intent, "agreed"),
                        Alone = Bool(intent, "alone"),
                        Place = Str(intent, "place"),
                        Bring = Mathf.Clamp(Int(intent, "bring"), 0, 3),
                        MeetPlace = Str(intent, "meet_place"),
                        MeetHour = intent.ContainsKey("meet_hour") ? Mathf.Clamp(Int(intent, "meet_hour"), -1, 23) : -1,
                        After = Str(intent, "after"),
                    };
                }
                r.Action = Str(d, "action").ToLowerInvariant(); r.Office = Str(d, "office").ToLowerInvariant();
                r.QuestType = Str(d, "quest_type").ToLowerInvariant();
                r.Rumor = Str(d, "rumor");
                r.GiftGold = Int(d, "gift_gold");
                r.Bio = NpcProfileTraits.Real(Str(d, "bio"));
                r.Personality = NpcProfileTraits.Real(Str(d, "personality"));
                r.Goal = NpcProfileTraits.Real(Str(d, "goal"));
                r.Secret = NpcProfileTraits.Real(Str(d, "secret"));

                Dictionary<string, fsData> rel = Obj(d, "relation");
                if (rel != null)
                {
                    r.RelationName = Str(rel, "name");
                    r.RelationKind = Str(rel, "kind");
                }
                Dictionary<string, fsData> belief = Obj(d, "belief");
                if (belief != null)
                {
                    r.BeliefAbout = Str(belief, "about");
                    r.BeliefClaim = Str(belief, "claim").ToLowerInvariant();
                    r.BeliefChange = Int(belief, "change");
                }
                Dictionary<string, fsData> claim = Obj(d, "claim");
                if (claim != null)
                {
                    r.Claim = Str(claim, "text");
                    r.ClaimStance = Str(claim, "stance").ToLowerInvariant();
                }
                Dictionary<string, fsData> view = Obj(d, "talk_view");
                if (view != null)
                {
                    r.TalkId = Int(view, "id");
                    r.TalkStance = Str(view, "stance").ToLowerInvariant();
                    r.TalkWhy = Str(view, "why");
                }
                Dictionary<string, fsData> q = Obj(d, "quest");
                if (q != null)
                {
                    r.Quest = new QuestRequest
                    {
                        Kind = Str(q, "kind"),
                        Foe = Str(q, "foe"),
                        Title = Str(q, "title"),
                        Brief = Str(q, "brief"),
                        Success = Str(q, "success"),
                    };
                }
            }

            // Reason: a reply cut short or with a stray character is not valid JSON; never show the raw JSON to the
            // player - pull out the spoken words. Models that ignore JSON entirely still have their text shown.
            if (string.IsNullOrEmpty(r.Say))
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(json,
                    "\"say\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)", System.Text.RegularExpressions.RegexOptions.Singleline);
                if (m.Success)
                    r.Say = m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\n", " ").Replace("\\\\", "\\").Trim();
                else if (start >= 0 && json.Contains("\"mood\""))
                    r.Say = json.Substring(0, start).Trim().Trim('`');
                else
                    r.Say = json.Trim().Trim('`');
                if (string.IsNullOrEmpty(r.Say))
                    r.Say = "...";
            }
            if (string.IsNullOrEmpty(r.Action))
                r.Action = "none";
            return r;
        }

        static Dictionary<string, fsData> Obj(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (d.TryGetValue(key, out v) && v != null && v.IsDictionary)
                return v.AsDictionary;
            return null;
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null)
                return "";
            if (v.IsString) return v.AsString.Trim();
            if (v.IsInt64) return v.AsInt64.ToString();
            if (v.IsDouble) return v.AsDouble.ToString();
            return "";
        }

        static int Int(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null)
                return 0;
            if (v.IsInt64) return (int)v.AsInt64;
            if (v.IsDouble) return (int)v.AsDouble;
            int parsed;
            if (v.IsString && int.TryParse(v.AsString, out parsed)) return parsed;
            return 0;
        }

        static bool Bool(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null)
                return false;
            if (v.IsBool) return v.AsBool;
            if (v.IsString) return v.AsString.Trim().ToLowerInvariant() == "true";
            return false;
        }

        /// <summary>A real recent town happening, or empty (never invent a canned rumour).</summary>
        public static string RealRumor(NpcProfile p, System.Random rng)
        {
            return NpcOffline.RealRumor(p, rng);
        }

        public static NpcReply OfflineReply(NpcProfile p, string kind, string error)
        {
            return NpcOffline.Reply(p, kind, error);
        }
    }
}

