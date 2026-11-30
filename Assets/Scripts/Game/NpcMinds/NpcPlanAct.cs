// NPC Minds - any deed as a plan step ("buy the empty house", "burn Dunywyr's barn", "steal his ledger", "mend the
// temple roof"). The doer really goes off to do it (crimes wait for dark), the AI judges what came of it from who
// they are, who it is done to and the hour, and every consequence is applied for real: gold changes hands, people are
// hurt, flee or are jailed, grudges form, the doer owns what they bought, the town talks, and the watch comes for the
// player when they were part of a crime that got found out.
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPlanAct
    {
        public const string Verb = "act";
        const int BuyMinutes = 60, ActMinutes = 120, DarkHour = 22, InjuredDays = 3, JailDays = 3, FleeDays = 4;
        const int MaxGain = 200, MaxLoss = 1000, LegalHit = 10, MaxHire = 15;

        static readonly HashSet<PlanStep> pending = new HashSet<PlanStep>();

        /// <summary>True while the judge's answer for this act is on the way.</summary>
        public static bool Pending(PlanStep s)
        {
            return pending.Contains(s);
        }

        /// <summary>Prompt words for the planner: what an act step is.</summary>
        public static void Rules(StringBuilder sb)
        {
            sb.Append("act (text = the deed in a few words, e.g. \"buy the empty house\", \"burn <name>'s barn\", \"steal the ledger\", ")
              .Append("\"mend the temple roof\"; kind = buy | crime | harm | help | build | other; name = the townsperson it is done to or ")
              .Append("bought from, or empty; count = gold it costs for buy) - anything else a person can really do: the doer goes and does it, ")
              .Append("and what comes of it really changes the town (gold, injuries, jail, grudges, who owns what). ");
        }

        public static string Describe(PlanStep s)
        {
            return s.Text.Length > 0 ? s.Text : "do what was agreed";
        }

        public static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, List<string> notes)
        {
            s.AtMinute = -1;
            if (s.Kind.Length == 0)
                s.Kind = "other";
            NpcProfile target = s.Name.Length > 0 ? NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name) : null;
            if (target != null)
                s.Name = target.Name;
            if (s.Kind == "buy")
                s.Count = Mathf.Max(0, s.Count);
        }

        /// <summary>Runs the act: the doer leaves, the time passes (crimes wait for dark), then what came of it is judged.</summary>
        // #region agent log
        static int dbgHour = -1;
        // #endregion
        public static void Tick(ActivePlan plan, PlanStep s)
        {
            // #region agent log
            int dbgNow = NpcProfileStore.CurrentMinute();
            if (dbgNow / 60 != dbgHour) { dbgHour = dbgNow / 60; NpcHandover.Dbg("H147", "act tick", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"pending\":" + NpcHandover.B(pending.Contains(s)) + ",\"pendingCount\":" + pending.Count + ",\"now\":" + dbgNow + ",\"at\":" + s.AtMinute + ",\"own\":" + NpcHandover.B(plan.Own) + "}"); }
            // #endregion
            if (pending.Contains(s))
                return;
            int now = NpcProfileStore.CurrentMinute();
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (s.AtMinute < 0)
            {
                s.AtMinute = now + (s.Kind == "buy" ? BuyMinutes : ActMinutes);
                if (Sneaky(s) && !Dark(s.AtMinute))
                    s.AtMinute = NextDark(now);
                if (owner != null && !plan.OwnerComes)
                {
                    // Reason: a deed of their own is not time spent with the player - they are simply away until it is done.
                    owner.Status = plan.Own ? "away" : "with_player";
                    owner.StatusUntilDay = plan.Own ? NpcProfileStore.CurrentDay() + 1 : -1;
                    owner.AwayPlace = "off to " + s.Text + (plan.Own ? "" : " for the stranger");
                }
                NpcPlanTrack.Log(plan, plan.OwnerName + " sets off to " + Describe(s) + (Sneaky(s) ? " - after dark" : "") + ".");
                NpcWorldStore.MarkDirty();
                return;
            }
            if (now < s.AtMinute)
                return;
            NpcProfile target = s.Name.Length > 0 ? NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name) : null;
            NpcMindsSettings set = NpcMindsConfig.Settings;
            if (owner == null || !set.AiEnabled || !NpcMindsConfig.HasKey)
            {
                Resolve(plan, s, owner, target, Offline(s, owner, target));
                return;
            }
            pending.Add(s);
            // #region agent log
            NpcHandover.Dbg("H146", "act sent to judge", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"own\":" + NpcHandover.B(plan.Own) + ",\"now\":" + now + ",\"at\":" + s.AtMinute + ",\"busy\":" + NpcHandover.B(NpcBrain.Busy) + "}");
            // #endregion
            var messages = new List<string[]>
            {
                new[] { "system", Prompt(plan, s, owner, target) },
                new[] { "user", "Judge what happened now. Reply with only the JSON object." },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text => { pending.Remove(s); /* #region agent log */ NpcHandover.Dbg("H146", "act judged", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"len\":" + (text ?? "").Length + ",\"parsed\":" + NpcHandover.B(Read(text) != null) + "}"); /* #endregion */ if (Live(plan, s)) Resolve(plan, s, owner, target, Read(text) ?? Offline(s, owner, target)); },
                err => { pending.Remove(s); /* #region agent log */ NpcHandover.Dbg("H146", "act judge error", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + "}"); /* #endregion */ Debug.LogWarning("NPC Minds act: " + err); if (Live(plan, s)) Resolve(plan, s, owner, target, Offline(s, owner, target)); }));
        }

        /// <summary>True when the deed the judge answered for still runs (a load already drops the answer itself).</summary>
        static bool Live(ActivePlan plan, PlanStep s)
        {
            // Reason: an answer for a deed already closed or dropped would pay gold, jail people and write memories
            // for a deed that has ended.
            bool live = !s.Done && (plan.Own ? NpcHabits.State.OwnDeeds.Contains(plan) : NpcPlan.All.Contains(plan));
            // #region agent log
            if (!live)
                NpcHandover.Dbg("H168", "verdict ignored", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"deed\":" + NpcHandover.Q(s.Text) + ",\"own\":" + NpcHandover.B(plan.Own) + ",\"done\":" + NpcHandover.B(s.Done) + "}");
            // #endregion
            return live;
        }

        class Result
        {
            public bool Success, Caught, StrangerBlamed;
            public string Story = "", TargetStatus = "", DoerStatus = "", Owns = "", Shop = "", News = "", Feeling = "";
            public int DoerGold, TargetGold;
        }

        static string Prompt(ActivePlan plan, PlanStep s, NpcProfile owner, NpcProfile target)
        {
            var sb = new StringBuilder();
            sb.Append("You judge what really happens when a person in an Elder Scrolls II: Daggerfall town (").Append(plan.Town)
              .Append(", 3E 405) does something. Be fair and believable: skill, money, the hour and the city watch matter; crimes can fail or be found out; ")
              .Append("nobody dies - at worst someone is hurt.\n");
            sb.Append("Doer: ").Append(owner.Name).Append(", ").Append(owner.Occupation).Append(", skill ").Append(owner.Skill).Append("/100, ")
              .Append(owner.Gold).Append(" gold, ").Append(owner.Personality).Append(".\n");
            sb.Append("The deed: ").Append(Describe(s)).Append(" (kind ").Append(s.Kind).Append(s.Count > 0 ? ", costs " + s.Count + " gold" : "").Append(").\n");
            if (plan.Own)
                sb.Append("Why: ").Append(plan.Goal).Append(". It was their own idea (").Append(NpcProfileStore.Clip(plan.Situation, 100)).Append("); the stranger had no part in it - stranger_blamed is false.\n");
            else
                sb.Append("Why: ").Append(plan.Goal).Append(". The stranger (the player) asked for it").Append(plan.OwnerComes ? " and was there with them" : " but was not there").Append(".\n");
            if (target != null)
                sb.Append("Done to: ").Append(target.Name).Append(", ").Append(target.Occupation).Append(", ").Append(target.Gold).Append(" gold, ")
                  .Append(target.Personality).Append(target.HasShop ? ", runs " + target.ShopName : "").Append(", now ").Append(target.Status).Append(".\n");
            else
                // Reason: with no one named the judge made up "the noble" and how he took it - an invented person's deed.
                sb.Append("No townsperson is named for this deed: invent no named people and say nothing a particular person thought or did; ")
                  .Append("tell only what the doer did and what anyone could see.\n");
            sb.Append("Hour: ").Append(NpcRoutine.Hour()).Append(":00 (").Append(Dark(NpcProfileStore.CurrentMinute()) ? "dark" : "daylight").Append("). The town has a city watch.\n");
            sb.Append("Reply JSON: {\"success\":true,\"caught\":false,\"stranger_blamed\":false,")
              .Append("\"story\":\"2-3 sentences: what really happened, concrete\",")
              .Append("\"doer_gold\":0 (gold the doer gains + or spends -; honest paid work for no one named earns at most ").Append(MaxHire)
              .Append(", paid by the town's customers),\"target_gold\":0 (gold the target gains + or loses -),")
              .Append("\"target_status\":\"\" (injured | fled | dead, or empty),\"target_feeling\":\"\" (angry | afraid | grateful | grieving, or empty),")
              .Append("\"doer_status\":\"\" (injured | jailed, or empty),\"owns\":\"what the doer now owns, or empty\",")
              .Append("\"shop\":\"name of the shop the doer now runs, or empty\",\"news\":\"one line the town tells, or empty\"}");
            return sb.ToString();
        }

        static Result Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !fsJsonParser.Parse(text.Substring(a, b - a + 1), out data).Succeeded || !data.IsDictionary)
                return null;
            Dictionary<string, fsData> d = data.AsDictionary;
            var r = new Result
            {
                Success = Bool(d, "success"), Caught = Bool(d, "caught"), StrangerBlamed = Bool(d, "stranger_blamed"),
                Story = Str(d, "story"), TargetStatus = Str(d, "target_status").ToLowerInvariant(), Feeling = Str(d, "target_feeling").ToLowerInvariant(),
                DoerStatus = Str(d, "doer_status").ToLowerInvariant(), Owns = Str(d, "owns"), Shop = Str(d, "shop"), News = Str(d, "news"),
                DoerGold = Int(d, "doer_gold"), TargetGold = Int(d, "target_gold"),
            };
            return r.Story.Length > 0 ? r : null;
        }

        /// <summary>Without AI: skill decides, crimes may be seen (less so at night), buying needs the gold.</summary>
        static Result Offline(PlanStep s, NpcProfile owner, NpcProfile target)
        {
            var rng = new System.Random();
            int skill = owner != null ? owner.Skill : 30;
            string who = owner != null ? owner.Name : "They";
            string what = Describe(s);
            var r = new Result();
            if (s.Kind == "buy")
            {
                int cost = s.Count > 0 ? s.Count : 100;
                r.Success = owner != null && owner.Gold >= cost;
                r.DoerGold = r.Success ? -cost : 0;
                r.TargetGold = r.Success && target != null ? cost : 0;
                r.Owns = r.Success ? what.Replace("buy ", "") : "";
                r.Story = r.Success ? who + " paid " + cost + " gold and made it theirs: " + what + "." : who + " could not raise the " + cost + " gold to " + what + ".";
                return r;
            }
            r.Success = rng.NextDouble() < 0.35 + skill / 200.0;
            if (Sneaky(s))
            {
                r.Caught = rng.NextDouble() < (Dark(NpcProfileStore.CurrentMinute()) ? 0.25 : 0.5);
                r.StrangerBlamed = r.Caught && rng.NextDouble() < 0.5;
                r.DoerStatus = r.Caught ? "jailed" : "";
                if (r.Success && target != null)
                {
                    r.TargetGold = -Mathf.Min(target.Gold, 20 + rng.Next(60));
                    r.Feeling = "angry";
                }
            }
            else if (r.Success && target != null)
                r.Feeling = s.Kind == "help" ? "grateful" : "";
            r.Story = who + (r.Success ? " did it: " : " tried but failed to ") + what + "." +
                      (r.Caught ? " The watch caught " + who + " in the act." : "");
            return r;
        }

        static void Resolve(ActivePlan plan, PlanStep s, NpcProfile owner, NpcProfile target, Result r)
        {
            if (!plan.Own && !NpcPlan.All.Contains(plan))
                return;
            if (plan.Own)
                r.StrangerBlamed = false;
            // Reason: a purchase the doer cannot pay for fails, whatever the judge wrote.
            if (s.Kind == "buy" && r.Success)
            {
                int cost = s.Count > 0 ? s.Count : 100;
                if (owner == null || owner.Gold < cost)
                {
                    r.Success = false;
                    r.DoerGold = 0;
                    r.TargetGold = 0;
                    r.Owns = "";
                    r.Shop = "";
                    r.Story = (owner != null ? owner.Name : "The doer") + " could not raise the " + cost + " gold.";
                }
                else
                    r.DoerGold = -cost;
            }
            // Reason: an unseen deed is never a real fight, so the judge may wound but never kill.
            if (r.TargetStatus == "dead")
                r.TargetStatus = "injured";
            // Reason: honest work done for no one in particular (odd jobs, a day's hire) is paid by the town's customers -
            // the purse - or Lysolda, deep in debt, "found work" 21 times and was never paid a coin of it.
            int hired = 0;
            if (r.Success && target == null && r.DoerGold > 0 && (s.Kind == "other" || s.Kind == "help" || s.Kind == "build"))
            {
                TownSim ts = NpcSimStore.Town(plan.Region, plan.Town);
                hired = Mathf.Max(0, Mathf.Min(r.DoerGold, Mathf.Min(MaxHire, ts.Purse / 10)));
                ts.Purse -= hired;
                // #region agent log
                NpcHandover.Dbg("H144", "deed paid by town", "{\"npc\":" + NpcHandover.Q(owner != null ? owner.Name : "") + ",\"deed\":" + NpcHandover.Q(s.Text) + ",\"asked\":" + r.DoerGold + ",\"paid\":" + hired + ",\"purse\":" + ts.Purse + "}");
                // #endregion
            }
            // Reason: the judge's words move no coin from nowhere - gold one side gains, the other side really loses.
            if (r.TargetGold < 0)
                r.TargetGold = -Mathf.Min(target != null ? target.Gold : 0, -r.TargetGold);
            if (r.DoerGold > 0)
                r.DoerGold = hired > 0 ? hired : Mathf.Min(r.DoerGold, -Mathf.Min(0, r.TargetGold));
            if (r.TargetGold > 0)
                r.TargetGold = Mathf.Min(r.TargetGold, -Mathf.Min(0, r.DoerGold));
            // Reason: only a bought thing is owned, and only a crime or harm puts anyone in a cell.
            if (s.Kind != "buy")
            {
                r.Owns = "";
                r.Shop = "";
            }
            if (s.Kind != "crime" && s.Kind != "harm")
            {
                r.Caught = r.StrangerBlamed = false;
                if (r.DoerStatus == "jailed")
                    r.DoerStatus = "";
            }
            // #region agent log
            NpcHandover.Dbg("H16", "plan act resolve", "{\"kind\":" + NpcHandover.Q(s.Kind) + ",\"success\":" + NpcHandover.B(r.Success) + ",\"target\":" + NpcHandover.Q(r.TargetStatus) + ",\"doerGold\":" + r.DoerGold + "}");
            // #endregion
            TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
            var lines = new List<string> { NpcProfileStore.Clip(r.Story, 300) };
            if (owner != null)
                ApplyDoer(plan, s, owner, r, lines);
            if (target != null && target != owner)
                ApplyTarget(plan, s, owner, target, r, lines);
            if (r.Caught && (r.StrangerBlamed || plan.OwnerComes))
                Wanted(plan, lines);
            if (r.News.Length > 0)
                NpcWorldStore.AddNews(plan.Region, plan.Town, NpcProfileStore.Clip(r.News, 160));
            NpcWorldStore.Record(town, NpcProfileStore.Clip(r.Story, 200));
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            string hud = string.Join(" ", lines.ToArray());
            if (plan.Own)
                NpcAgentTick.Ended(plan, s, r.Success && (owner == null || owner.Status != "jailed"), hud);
            else if (!r.Success || (owner != null && owner.Status == "jailed"))
                NpcPlan.Fail(plan, hud);
            else
                NpcPlan.Complete(plan, s, hud);
        }

        static void ApplyDoer(ActivePlan plan, PlanStep s, NpcProfile owner, Result r, List<string> lines)
        {
            int gold = Mathf.Clamp(r.DoerGold, -Mathf.Min(MaxLoss, owner.Gold), MaxGain);
            owner.Gold += gold;
            if (gold != 0)
                lines.Add(owner.Name + (gold > 0 ? " gained " : " spent ") + Mathf.Abs(gold) + " gold.");
            if (r.Success && r.Owns.Length > 0)
            {
                NpcProfileStore.AddMemory(owner, "I now own " + NpcProfileStore.Clip(r.Owns, 80) + ".");
                lines.Add(owner.Name + " now owns " + NpcProfileStore.Clip(r.Owns, 80) + ".");
            }
            if (r.Success && r.Shop.Length > 0 && !owner.HasShop)
            {
                owner.HasShop = true;
                owner.ShopName = NpcProfileStore.Clip(r.Shop, 40);
                lines.Add(owner.Name + " now runs \"" + owner.ShopName + "\".");
            }
            int day = NpcProfileStore.CurrentDay();
            if (r.DoerStatus == "jailed" || r.Caught)
            {
                owner.Status = "jailed";
                owner.StatusUntilDay = day + JailDays;
                owner.AwayPlace = "";
                NpcFeelings.Feel(owner, 0, 20, 30, 20, 0, "I was caught and jailed");
                lines.Add(owner.Name + " was thrown in jail for " + JailDays + " days.");
            }
            else if (r.DoerStatus == "injured")
            {
                owner.Status = "injured";
                owner.StatusUntilDay = day + InjuredDays;
                owner.AwayPlace = "";
                lines.Add(owner.Name + " got hurt and must rest.");
            }
            else if (!plan.OwnerComes && (owner.Status == "with_player" || (plan.Own && owner.Status == "away")))
            {
                owner.Status = "home";
                owner.AwayPlace = "";
            }
            string did = plan.Own ? (r.Success ? "I did it: " : "I tried to ") : (r.Success ? "For the stranger I did it: " : "For the stranger I tried to ");
            NpcProfileStore.AddMemory(owner, did + Describe(s) + ". " +
                                             NpcProfileStore.Clip(r.Story, 120));
        }

        static void ApplyTarget(ActivePlan plan, PlanStep s, NpcProfile owner, NpcProfile target, Result r, List<string> lines)
        {
            int gold = Mathf.Clamp(r.TargetGold, -target.Gold, MaxGain);
            target.Gold += gold;
            if (gold < 0)
                lines.Add(target.Name + " lost " + (-gold) + " gold.");
            int day = NpcProfileStore.CurrentDay();
            if (r.Success && r.TargetStatus == "dead" && s.Kind != "help" && s.Kind != "buy")
            {
                target.Status = "dead";
                lines.Add(target.Name + " is dead.");
            }
            else if (r.Success && target.Protected && (r.TargetStatus == "injured" || r.TargetStatus == "fled"))
                lines.Add(target.Name + " was shaken, but is still at their post.");
            else if (r.Success && r.TargetStatus == "injured")
            {
                target.Status = "injured";
                target.StatusUntilDay = day + InjuredDays;
                lines.Add(target.Name + " was hurt.");
            }
            else if (r.Success && r.TargetStatus == "fled")
            {
                target.Status = "away";
                target.StatusUntilDay = day + FleeDays;
                target.AwayPlace = "fled the town for a while";
                lines.Add(target.Name + " fled town.");
            }
            string doer = owner != null ? owner.Name : "someone";
            switch (r.Feeling)
            {
                case "angry": NpcFeelings.Feel(target, 0, 45, 10, 10, 0, doer + ": " + Describe(s)); break;
                case "afraid": NpcFeelings.Feel(target, 0, 10, 45, 10, 0, doer + ": " + Describe(s)); break;
                case "grieving": NpcFeelings.Feel(target, 0, 10, 10, 45, 0, doer + ": " + Describe(s)); break;
                case "grateful": NpcFeelings.Feel(target, 35, 0, 0, 0, 0, doer + " helped me"); break;
            }
            bool harmed = s.Kind == "crime" || s.Kind == "harm";
            // Reason: F-plan-ties — deed outcomes deepen TiesRich, not labels alone.
            if (owner != null && (r.Caught || r.Feeling == "angry") && harmed)
                MarkPlanEnemy(target, owner);
            else if (owner != null && r.Feeling == "grateful")
                MarkPlanFriend(target, owner);
            if (r.StrangerBlamed && harmed)
            {
                target.Disposition = Mathf.Clamp(target.Disposition - 30, -100, 100);
                lines.Add(target.Name + " knows you were behind it (-30).");
            }
            NpcProfileStore.AddMemory(target, (r.Caught || !harmed ? doer : "Someone") + " did this to me: " + Describe(s) + "." +
                                              (r.StrangerBlamed ? " The stranger put them up to it." : ""));
        }

        /// <summary>The watch learns the player was part of a crime: real reputation loss and, in town, guards come.</summary>
        static void Wanted(ActivePlan plan, List<string> lines)
        {
            GameManager gm = GameManager.Instance;
            PlayerEntity player = gm.PlayerEntity;
            NpcWitness.LegalHit(plan.Region, LegalHit);
            lines.Add("The watch knows you were part of it (-" + LegalHit + " legal standing).");
            bool inTown = gm.PlayerGPS.CurrentLocation.Loaded && gm.PlayerGPS.CurrentLocation.Name == plan.Town && !gm.PlayerEnterExit.IsPlayerInside;
            if (plan.OwnerComes && inTown)
            {
                WorldEvents.Charge(PlayerEntity.Crimes.Criminal_Conspiracy);
                player.SpawnCityGuards(true);
                lines.Add("Guards are coming for you!");
            }
        }

        static bool Sneaky(PlanStep s)
        {
            return s.Kind == "crime" || s.Kind == "harm";
        }

        static bool Dark(int minute)
        {
            int hour = (minute / 60) % 24;
            return hour >= 21 || hour < 5;
        }

        static int NextDark(int now)
        {
            int dayStart = now - now % 1440;
            int dark = dayStart + DarkHour * 60;
            return dark > now ? dark : dark + 1440;
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }

        static int Int(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null) return 0;
            if (v.IsInt64) return (int)v.AsInt64;
            if (v.IsDouble) return (int)v.AsDouble;
            int n;
            return v.IsString && int.TryParse(v.AsString, out n) ? n : 0;
        }

        static bool Bool(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null) return false;
            if (v.IsBool) return v.AsBool;
            return v.IsString && v.AsString.Trim().ToLowerInvariant() == "true";
        }

        /// <summary>F-plan-ties: harmed target marks enemy and deepens TiesRich both ways.</summary>
        public static void MarkPlanEnemy(NpcProfile target, NpcProfile owner)
        {
            if (target == null || owner == null) return;
            NpcProfileStore.SetRelation(target, "enemy", owner.Name);
            NpcTiesRich.Shift(target, owner, -12, -15, -4, 20, 0, 0, "they harmed me");
            NpcTiesRich.Shift(owner, target, -4, -6, 0, 6, 0, 0, "I harmed them");
        }

        /// <summary>F-plan-ties: grateful target marks friend and warms TiesRich both ways.</summary>
        public static void MarkPlanFriend(NpcProfile target, NpcProfile owner)
        {
            if (target == null || owner == null) return;
            NpcProfileStore.SetRelation(target, "friend", owner.Name);
            NpcTiesRich.Shift(target, owner, 10, 12, 4, 0, 0, 2, "they helped me");
            NpcTiesRich.Shift(owner, target, 6, 6, 2, 0, 0, 1, "I helped them");
        }

        public static void Reset()
        {
            pending.Clear();
        }
    }
}
