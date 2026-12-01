// NPC Minds - arranging to meet later: "see you at the Red Fox tonight" marks the place on the map, and the NPC is
// really there at that hour. Stand them up and they remember it. Also catches the AI agreeing in words
// ("follow me", "I'll meet you there") without choosing the matching action.
using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcDates
    {
        public const string MeetTavern = "meet_tavern", MeetHome = "meet_home", MeetPlace = "meet_place";
        const int EarlyMinutes = 60, WaitMinutes = 180, ContextLines = 6;

        static readonly Regex GoNow = new Regex(
            @"\b(follow me|let'?s go|let us go|come with me|come along|lead the way|shall we go|we should go|i'?ll (take|walk|lead) you (there|to))\b",
            RegexOptions.IgnoreCase);
        // Reason: "I shall be there when the sun sets" / "Meet me at the Temple" are real meetings, not only tavern dates.
        static readonly Regex Later = new Regex(
            @"\b(meet (you|me)|see you (at|there|tonight|this evening|later|tomorrow)|i('ll|\s+will|\s+shall)\s+be(\s+there|\s+at|\s+waiting)|wait for you|come by (later|tonight))\b",
            RegexOptions.IgnoreCase);
        static readonly Regex TavernWords = new Regex(@"\b(tavern|inn|dinner|supper|drink|ale|mead|wine|eat|meal)\b", RegexOptions.IgnoreCase);
        static readonly Regex HomeWords = new Regex(@"\b(your (house|home|place)|my (house|home|place)|at home)\b", RegexOptions.IgnoreCase);
        static readonly Regex WalkWords = new Regex(@"\b(walk|stroll|wander)\b", RegexOptions.IgnoreCase);
        static readonly Regex Clock = new Regex(@"\b(\d{1,2})\s*(am|pm|o'?clock)\b", RegexOptions.IgnoreCase);
        static readonly string[] HourWords = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        static readonly Regex SpokenHour = new Regex(
            @"\b(?:at|by|around|about|hour of|until|till|before)\s+(one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|1[0-2]|[1-9])\b(?!\s*(?:thieves|men|people|of|days|hours|gold|coins))" +
            @"|\b(one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)\s+it is\b", RegexOptions.IgnoreCase);

        public static void Rules(StringBuilder sb)
        {
            sb.Append(", \"meet_tavern\" (agree to meet the player at a tavern LATER, e.g. for dinner tonight; set \"meet_hour\" 0-23 and name the tavern)")
              .Append(", \"meet_home\" (invite the player to your home LATER; set \"meet_hour\" 0-23)");
        }

        /// <summary>Prompt line while a meeting is arranged or happening.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            WorldState w = NpcWorldStore.World;
            if (w.DateKey != p.Key)
                return;
            if (w.DateMet)
                sb.Append("You are at ").Append(w.DatePlace).Append(" with the player, as you agreed. You are glad they came: ")
                  .Append("enjoy the evening like a real person - food, drink, small talk, how your day went (action \"meal\" to share dinner).\n");
            else
                sb.Append("You agreed to meet the player at ").Append(w.DatePlace).Append(" around ").Append(HourText(w.DateAtMinute))
                  .Append(". Keep that plan unless they change it.\n");
        }

        /// <summary>Sets up the meeting. Returns the line for the talk window, or empty if it cannot happen.</summary>
        static readonly System.Text.RegularExpressions.Regex No = new System.Text.RegularExpressions.Regex(
            @"^\W*(no|nope|nah|not\s+(now|tonight|today)|maybe\s+later|never)\b|\bi\s+(can'?t|cannot|won'?t|will\s+not)\b|\bnot\s+interested\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex Conditional = new System.Text.RegularExpressions.Regex(
            @"\b(if\s+you(['’]re|\s+are)\s+(free|willing|up\s+for\s+it|game)|if\s+you(\s+like|\s+want|\s+wish|['’]d\s+like|\s+would\s+like)|how\s+about|what\s+do\s+you\s+say)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// The NPC is still proposing the meeting, not agreeing to one. Reason: "Let's say tonight at the Dwarf and Huntsman,
        /// if you're free." was booked as agreed before the player had answered it.
        /// </summary>
        public static bool StillAsking(string say)
        {
            string s = (say ?? "").TrimEnd();
            bool asking = s.EndsWith("?") || Conditional.IsMatch(s);
            // #region agent log
            NpcHandover.Dbg("H76", "date still asked", "{\"asking\":" + NpcHandover.B(asking) + ",\"say\":" + NpcHandover.Q(s) + "}");
            // #endregion
            return asking;
        }

        /// <summary>The player said no to the meeting - or, when the AI judged the line, nobody agreed to one.</summary>
        public static bool Declined(string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine))
                return false;
            if (!NpcMeaning.Judged)
                return No.IsMatch(playerLine);
            // Reason: "yes im" / "ok see you there" came with empty answer+chat meaning and blocked Arrange entirely.
            bool agreed = Agreed() || (Yes.IsMatch(playerLine) && NpcMeaning.Now.Answer != "no") || Later.IsMatch(playerLine);
            // #region agent log
            NpcHandover.Dbg("H49", "date agreed", "{\"judged\":true,\"meant\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                ",\"answer\":" + NpcHandover.Q(NpcMeaning.Now.Answer) + ",\"deal\":" + NpcHandover.Q(NpcMeaning.Now.Deal) + ",\"agreed\":" + NpcHandover.B(agreed) + "}");
            // #endregion
            return !agreed;
        }

        /// <summary>The AI judged that the player asks for a date, says yes to one, or both agreed on a deed now; never after a no.</summary>
        static bool Agreed()
        {
            NpcMeaning m = NpcMeaning.Now;
            return m.Answer != "no" && (m.Player == NpcMeaning.Date || m.Answer == "yes" || m.Deal.Length > 0);
        }

        public static string Arrange(NpcProfile p, string action, int hour, string hint)
        {
            // Reason: the one walking with the player may set a date for later too.
            bool free = p.Status == "home" || (p.Status == "with_player" && NpcWorldStore.World.OutingKey == p.Key);
            if (p.Protected || p.Occupation == "child" || !free)
                return "";
            // Reason: dinner/home dates need romance; a meet at the temple for a deal does not.
            bool romance = action == MeetHome || action == MeetTavern;
            if (romance && (!NpcMindsConfig.Settings.AllowRomance ||
                (p.Disposition < (action == MeetHome ? NpcPartnerBody.HomeOpinion : NpcPartnerBody.OutingOpinion) && !NpcRomance.IsBonded(p))))
                return "";
            int building;
            string place;
            if (action == MeetHome)
            {
                if (!NpcRomance.EnsureHome(p))
                    return "";
                // Reason: by the home key a meeting at a built house was set - and marked on the map under that
                // house's name - at the house its plan came from.
                building = NpcSiteDoors.HomeDoor(p);
                place = p.HomeName;
            }
            else if (action == MeetPlace)
            {
                building = NpcTownGuide.FindPlace(hint, out place);
                if (building == 0)
                    return "";
            }
            else
            {
                building = NpcRomance.FindTavern(hint, out place);
                if (building == 0)
                    return "";
            }

            WorldState w = NpcWorldStore.World;
            string calledOff = "";
            NpcProfile earlier = string.IsNullOrEmpty(w.DateKey) || w.DateKey == p.Key ? null : NpcProfileStore.FindByKey(w.DateKey);
            if (earlier != null && !w.DateMet)
            {
                NpcProfileStore.AddMemory(earlier, "The stranger called off our meeting at " + w.DatePlace + " to meet someone else.");
                calledOff = " Your meeting with " + earlier.Name + " at " + w.DatePlace + " is off.";
            }
            int at = MeetMinute(hour);
            // Reason: "noon tomorrow" said at nine in the morning was set for noon today.
            if (at / 1440 == NpcProfileStore.CurrentDay() && (hint ?? "").IndexOf("tomorrow", StringComparison.OrdinalIgnoreCase) >= 0)
                at += 1440;
            // Reason: houses are barred from dusk to dawn, so a home visit is set while the door is open.
            if (action == MeetHome && (at % 1440 < 6 * 60 || at % 1440 >= 18 * 60))
            {
                int dusk = (at / 1440) * 1440 + 17 * 60;
                at = at % 1440 >= 18 * 60 && dusk >= NpcProfileStore.CurrentMinute() ? dusk : ((at + 360) / 1440) * 1440 + 8 * 60;
            }
            w.DateKey = p.Key;
            w.DateDest = action;
            w.DatePlace = place;
            w.DateBuilding = building;
            w.DateAtMinute = at;
            w.DateMet = false;
            string when = HourText(w.DateAtMinute);
            NpcProfileStore.AddMemory(p, "I agreed to meet the stranger at " + place + " around " + when + ".");
            if (GameManager.Instance.PlayerEntity != null)
            {
                NpcNotes.Add("Meeting", p.Name + ", " + p.Town, "Meet " + p.Name + " at " + place + " around " + when + ".");
                // Reason: "marked on your map" must DiscoverBuilding - notes alone never drew a marker.
                GameManager.Instance.PlayerGPS.DiscoverBuilding(building, place);
                NpcWaypoint.Set(building, place);
            }
            NpcWorldStore.MarkDirty();
            return "(You agreed to meet " + p.Name + " at " + place + " around " + when + " - it is marked on your map." + calledOff + ")";
        }

        /// <summary>The NPC waiting inside this building for the arranged meeting, if it is time.</summary>
        public static NpcProfile WaitingAt(int building, string town)
        {
            WorldState w = NpcWorldStore.World;
            if (string.IsNullOrEmpty(w.DateKey) || building == 0 || building != w.DateBuilding)
                return null;
            int now = NpcProfileStore.CurrentMinute();
            // #region agent log
            if (!w.DateMet) { NpcProfile dp = NpcProfileStore.FindByKey(w.DateKey); NpcHandover.Dbg("H87", "date check inside", "{\"now\":" + now + ",\"at\":" + w.DateAtMinute + ",\"town\":" + NpcHandover.Q(town) + ",\"pTown\":" + NpcHandover.Q(dp != null ? dp.Town : "") + ",\"status\":" + NpcHandover.Q(dp != null ? dp.Status : "") + "}"); }
            // #endregion
            if (now < w.DateAtMinute - EarlyMinutes || now > w.DateAtMinute + WaitMinutes)
                return null;
            NpcProfile p = NpcProfileStore.FindByKey(w.DateKey);
            if (p == null || p.Town != town || p.Status != "home")
                return null;
            if (!w.DateMet)
            {
                w.DateMet = true;
                NpcFeelings.Feel(p, 20, -10, 0, -10, 0, "the stranger came to meet me as we agreed");
                p.Disposition = Mathf.Min(100, p.Disposition + 4);
                NpcProfileStore.AddMemory(p, "The stranger kept our meeting at " + w.DatePlace + ".");
                NpcHud.Say(p.Name + " is here waiting for you.");
                NpcProfileStore.MarkDirty();
                NpcWorldStore.MarkDirty();
            }
            // Reason: a house NPC already stands in their own home as the game's own NPC; a second body would double them.
            return w.DateDest == MeetHome && IsHouseNpcAt(p, building) ? null : p;
        }

        /// <summary>Called every couple of seconds: ends the meeting, or remembers being stood up.</summary>
        public static void Check()
        {
            WorldState w = NpcWorldStore.World;
            if (string.IsNullOrEmpty(w.DateKey) || NpcProfileStore.CurrentMinute() <= w.DateAtMinute + WaitMinutes)
                return;
            NpcProfile p = NpcProfileStore.FindByKey(w.DateKey);
            if (p != null && !w.DateMet && p.Status == "home")
            {
                p.Disposition = Mathf.Max(-100, p.Disposition - 6);
                NpcFeelings.Feel(p, 0, 15, 0, 20, 0, "the stranger never came to our meeting");
                NpcProfileStore.AddMemory(p, "I waited at " + w.DatePlace + " but the stranger never came.");
                NpcProfileStore.MarkDirty();
            }
            Clear();
            NpcWorldStore.MarkDirty();
        }

        public static void Clear()
        {
            WorldState w = NpcWorldStore.World;
            w.DateKey = "";
            w.DateDest = "";
            w.DatePlace = "";
            w.DateBuilding = 0;
            w.DateAtMinute = -1;
            w.DateMet = false;
        }

        /// <summary>
        /// When the NPC agreed in words but picked no action, picks the action their words mean.
        /// Reason: small models often say "follow me" and forget the action, so nothing happened in game.
        /// </summary>
        static readonly System.Text.RegularExpressions.Regex Stays = new System.Text.RegularExpressions.Regex(
            @"\b(i['\u2019]?ll|i\s+will|i\s+shall)\s+(wait|stay|be(\s+waiting)?)\s+(for\s+you\s+)?(right\s+)?here\b|\b(wait(ing)?|stay(ing)?)\s+(for\s+you\s+)?(right\s+)?here\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex Eats = new System.Text.RegularExpressions.Regex(
            @"\b(eat|food|meal|supper|dinner|drink|ale|mead|wine|stew|bread)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static void InferAction(NpcProfile p, NpcReply r)
        {
            // Reason: at the kept meeting "let's share some food and drink" came as trade and opened her goods, not a meal.
            WorldState w = NpcWorldStore.World;
            bool shops = NpcMeaning.Judged && (NpcMeaning.Now.Player == NpcMeaning.Buy || NpcMeaning.Now.Player == NpcMeaning.Sell);
            // Reason: "I'll join ye at the tavern, let's have a meal" said inside that tavern came as go_tavern and was dropped.
            // Reason: "let me get us stew and ale" answered with "Aye, that sounds good" came as none - she agreed, so they eat.
            int n = p.Chat.Count;
            string asked = n >= 2 && p.Chat[n - 2].StartsWith("Player:") ? p.Chat[n - 2] : "";
            bool food = Eats.IsMatch(r.Say ?? "") || (Eats.IsMatch(asked) && Yes.IsMatch(r.Say ?? ""));
            if (w.DateKey == p.Key && w.DateMet && !shops && r.Hostility <= 0 && food &&
                NpcPartnerBody.CurrentBuilding() == w.DateBuilding &&
                (string.IsNullOrEmpty(r.Action) || r.Action == "none" || r.Action == "trade" || r.Action == NpcPartnerBody.GoTavern))
            {
                // #region agent log
                NpcHandover.Dbg("H89", "meal at the meeting", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"was\":" + NpcHandover.Q(r.Action) + "}");
                // #endregion
                r.Action = "meal";
                return;
            }
            // Reason: "perhaps at the Toad and Goat at noon" said at ten came as go_tavern and they set off at once.
            if (r.Action == NpcPartnerBody.GoTavern || r.Action == NpcPartnerBody.GoHome)
            {
                int said = HourIn(r.Say);
                bool notNow = said >= 0 && said != DaggerfallWorkshop.DaggerfallUnity.Instance.WorldTime.Now.Hour;
                // Reason: sitting in the inn she said "shall we head to the tavern now?" and the game answered with a refusal.
                if (!notNow && r.Action == NpcPartnerBody.GoTavern && GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern)
                {
                    r.Action = "none";
                    string said0 = p.Name + ": " + NpcProfileStore.Clip(r.Say ?? "", 300);
                    r.Say = DropTavernTrip(r.Say);
                    if (p.Chat.Count > 0 && p.Chat[p.Chat.Count - 1] == said0)
                        p.Chat[p.Chat.Count - 1] = p.Name + ": " + NpcProfileStore.Clip(r.Say ?? "", 300);
                    // #region agent log
                    NpcHandover.Dbg("H90", "tavern trip while inside one", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"say\":" + NpcHandover.Q(r.Say) + "}");
                    // #endregion
                    return;
                }
                // #region agent log
                NpcHandover.Dbg("H67", "go now or later", "{\"action\":" + NpcHandover.Q(r.Action) + ",\"said\":" + said + ",\"later\":" + NpcHandover.B(notNow) + "}");
                // #endregion
                if (notNow)
                {
                    r.Action = r.Action == NpcPartnerBody.GoHome ? MeetHome : MeetTavern;
                    r.MeetHour = said;
                }
                return;
            }
            if (!(string.IsNullOrEmpty(r.Action) || r.Action == "none") || r.EndConversation || r.Hostility > 0 || string.IsNullOrEmpty(r.Say))
                return;
            // Reason: "I'll wait for you here" stays put - not "come along"; meeting somewhere later is still a date.
            if (Stays.IsMatch(r.Say))
            {
                if (NpcWorldStore.World.OutingKey == p.Key)
                    r.Action = NpcPartnerBody.Stay;
                return;
            }
            bool now = GoNow.IsMatch(r.Say), later = Later.IsMatch(r.Say);
            if (!now && !later)
                return;
            string lastPlayer = LastPlayerLine(p);
            // Reason: the NPC's words only pick now or later; whether anyone agreed to go is the AI's judged meaning.
            // Reason: "yes im" / "ok see you there" was judged chat with empty answer while the NPC said "meet me at sunset".
            if (NpcMeaning.Judged)
            {
                bool agreed = Agreed() || (later && Yes.IsMatch(lastPlayer) && NpcMeaning.Now.Answer != "no");
                // #region agent log
                NpcHandover.Dbg("H49", "date infer", "{\"judged\":true,\"meant\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                    ",\"answer\":" + NpcHandover.Q(NpcMeaning.Now.Answer) + ",\"now\":" + NpcHandover.B(now) + ",\"later\":" + NpcHandover.B(later) +
                    ",\"agreed\":" + NpcHandover.B(agreed) + ",\"player\":" + NpcHandover.Q(lastPlayer) + "}");
                // #endregion
                if (!agreed)
                    return;
            }
            else if (later && !Yes.IsMatch(lastPlayer) && !Later.IsMatch(lastPlayer))
                return;
            var context = new StringBuilder(r.Say);
            for (int i = Mathf.Max(0, p.Chat.Count - ContextLines); i < p.Chat.Count; i++)
                context.Append(' ').Append(p.Chat[i]);
            string text = context.ToString();
            bool tavern = TavernWords.IsMatch(text), home = HomeWords.IsMatch(text);
            string placeName;
            int named = NpcTownGuide.FindPlace(text, out placeName);
            if (later && (tavern || home))
            {
                r.Action = home && !tavern ? MeetHome : MeetTavern;
                if (r.MeetHour < 0)
                    r.MeetHour = HourIn(text);
            }
            else if (later && named != 0)
            {
                // Reason: "Meet me at the Temple of Kynareth at sunset" is a real appointment, not a romance date.
                r.Action = MeetPlace;
                if (r.MeetHour < 0)
                    r.MeetHour = HourIn(text);
            }
            else if (now)
                r.Action = tavern ? NpcPartnerBody.GoTavern : home ? NpcPartnerBody.GoHome : NpcPartnerBody.GoWalk;
            else if (WalkWords.IsMatch(text))
                r.Action = NpcPartnerBody.GoWalk;
        }

        static string LastPlayerLine(NpcProfile p)
        {
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith("Player:"))
                    return p.Chat[i].Length > 8 ? p.Chat[i].Substring(8).Trim() : "";
            return "";
        }

        static readonly Regex Yes = new Regex(@"^\W*(yes|yeah|sure|ok(ay)?|please|aye|alright|of\s+course|gladly|why\s+not)\b", RegexOptions.IgnoreCase);

        /// <summary>A meal (and its price) happens only when the player asks for food or says yes to the NPC's earlier offer of it.</summary>
        // Reason: she said "perhaps I'll share a tale and a drink" to a compliment and the player was charged for two meals.
        public static bool MealAgreed(NpcProfile p, NpcReply r, string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine) || (NpcMeaning.Judged && NpcMeaning.Now.Answer == "no"))
                return false;
            bool asks = Eats.IsMatch(playerLine), yes = NpcMeaning.Judged ? NpcMeaning.Now.Answer == "yes" : Yes.IsMatch(playerLine);
            string me = p.Name + ": ", now = me + NpcProfileStore.Clip(r.Say ?? "", 300);
            bool offered = false;
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith(me) && p.Chat[i] != now) { offered = Eats.IsMatch(p.Chat[i]); break; }
            // #region agent log
            NpcHandover.Dbg("H91", "meal agreed?", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"asks\":" + NpcHandover.B(asks) + ",\"yes\":" + NpcHandover.B(yes) + ",\"offered\":" + NpcHandover.B(offered) + "}");
            // #endregion
            return asks || (yes && offered);
        }

        static readonly Regex TavernTrip = new Regex(@"\b(go|head|come|walk|off|let'?s)\b[^.!?]*\b(tavern|inn)\b", RegexOptions.IgnoreCase);

        /// <summary>Drops sentences proposing a trip to a tavern; keeps the reply as is if nothing else would be left.</summary>
        static string DropTavernTrip(string say)
        {
            if (string.IsNullOrEmpty(say))
                return say;
            var kept = new System.Collections.Generic.List<string>();
            foreach (string s in Regex.Split(say.Trim(), @"(?<=[.!?])\s+"))
                if (s.Trim().Length > 0 && !TavernTrip.IsMatch(s))
                    kept.Add(s.Trim());
            return kept.Count == 0 ? say : string.Join(" ", kept.ToArray());
        }

        /// <summary>Recent talk (what the NPC just said plus the last lines) to find the place they named.</summary>
        public static string Hint(NpcProfile p, NpcReply r)
        {
            var sb = new StringBuilder(r.Say ?? "");
            for (int i = Mathf.Max(0, p.Chat.Count - ContextLines); i < p.Chat.Count; i++)
                sb.Append(' ').Append(p.Chat[i]);
            return sb.ToString();
        }

        /// <summary>The hour of the meeting: the one the NPC said out loud wins over a missing or midnight meet_hour.</summary>
        public static int SaidHour(NpcReply r)
        {
            // Reason: "I'll mark the Toad and Goat for noon" came with meet_hour 0 and the map said 00:00.
            int said = r.MeetHour <= 0 ? HourIn(r.Say) : -1;
            // #region agent log
            NpcHandover.Dbg("H66", "meet hour", "{\"ai\":" + r.MeetHour + ",\"said\":" + said + "}");
            // #endregion
            return said >= 0 ? said : r.MeetHour;
        }

        public static int HourIn(string text)
        {
            if (string.IsNullOrEmpty(text))
                return -1;
            Match m = Regex.Match(text, @"\b([01]?\d|2[0-3]):([0-5]\d)\b");
            if (m.Success)
                return int.Parse(m.Groups[1].Value);
            m = Clock.Match(text);
            if (m.Success)
            {
                int h = int.Parse(m.Groups[1].Value);
                if (m.Groups[2].Value.ToLowerInvariant() == "pm" && h < 12)
                    h += 12;
                return Mathf.Clamp(h, 0, 23);
            }
            string t = text.ToLowerInvariant();
            // Reason: people say "by five" or "at the hour of five"; with no "morning" that means the afternoon or evening.
            m = SpokenHour.Match(t);
            if (m.Success)
            {
                string w = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                int h = Array.IndexOf(HourWords, w) + 1;
                if (h <= 0) h = int.Parse(w);
                if (h >= 1 && h <= 7 && !t.Contains("morning") && !t.Contains("dawn")) h += 12;
                return Mathf.Clamp(h % 24, 0, 23);
            }
            if (t.Contains("noon") || t.Contains("lunch")) return 12;
            if (t.Contains("morning") || t.Contains("breakfast")) return 9;
            if (t.Contains("sunset") || t.Contains("dusk")) return 18;
            if (t.Contains("tonight") || t.Contains("evening") || t.Contains("dinner") || t.Contains("supper")) return 19;
            return -1;
        }

        /// <summary>Game minute of the next time it is this hour (today, or tomorrow if it has passed).</summary>
        public static int MeetMinute(int hour)
        {
            int now = NpcProfileStore.CurrentMinute();
            int nowHour = NpcRoutine.Hour();
            if (hour < 0 || hour > 23)
                hour = nowHour < 17 ? 19 : Mathf.Min(23, nowHour + 1);
            int at = (now / 1440) * 1440 + hour * 60;
            if (at < now - 30)
                at += 1440;
            return at;
        }

        public static string HourText(int minute)
        {
            int day = minute / 1440 - NpcProfileStore.CurrentDay();
            int hour = (minute % 1440) / 60;
            string clock = hour.ToString("00") + ":00";
            return day <= 0 ? clock + " today" : day == 1 ? clock + " tomorrow" : clock;
        }

        static bool IsHouseNpcAt(NpcProfile p, int building)
        {
            string[] parts = p.Key.Split('|');
            int key;
            return parts.Length == 4 && int.TryParse(parts[2], out key) && key == building;
        }
    }
}
