// NPC Minds - applies an NPC reply to the world (mood, gossip, romance, dates, plans, trade…).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcActions
    {
        /// <summary>Set when the NPC agreed to trade; the talk window opens the buy list after the reply.</summary>
        public static NpcProfile PendingTrade;
        static readonly System.Text.RegularExpressions.Regex ClaimsMark = new System.Text.RegularExpressions.Regex(
            @"\b(i('ll|\s+will|\s+shall|'ve|\s+have)?\s+(now\s+|just\s+)?mark(ed)?\b|mark(ing)?\s+(it|them|that|this|the\s+\w+)\s+(on|for)\b|(it'?s|is|are|now)\s+marked\b)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly string[] RelationKinds = { "friend", "rival", "enemy", "sweetheart", "debtor" };
        static bool TradeTurn(NpcProfile p, NpcReply r)
        {
            string a = r.Action ?? "";
            return NpcMeaning.Or(NpcMeaning.Trades(), a == "trade" || a == "give_item" || a == "gift" || a == NpcHeld.GiveBack ||
                   a == NpcHeld.SellItem || a == NpcHeld.BuyItem) || NpcHeld.HasOffer(p);
        }

        /// <summary>Updates the profile from the reply and performs its action. Returns an extra line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r, string playerLine)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            NpcMeaning.Begin(r, playerLine);
            if (!string.IsNullOrEmpty(playerLine))
                NpcProfileStore.AddChat(p, "Player", playerLine);
            string deal = NpcHeld.OnSaid(p, playerLine);
            NpcSkillCheck.Settle(p, r.FromAi);
            string truth = NpcTruth.Apply(p, r);
            string handed = Join(Join(deal, NpcPlanFetch.Note(p)), NpcHandover.Check(p, r));
            NpcShop.Correct(p, r);
            // Reason: before the reply is stored, so a sale or handover that never happened is never remembered.
            handed = Join(handed, NpcShop.Settle(p, r, playerLine));
            NpcProfileStore.AddChat(p, p.Name, r.Say);
            handed = Join(handed, NpcRemedy.Apply(p, r, playerLine));
            // Reason: T3.02 - AI mood text must not overwrite feelings; Mood word is derived from Joy/Anger/Fear/….
            NpcFeelings.SyncMoodWord(p);
            NpcThreats.CheckWords(r, playerLine, p.Disposition);
            int change = NpcDailyCap.Take(p, "opinion", NpcThreats.OpinionChange(r), NpcDailyCap.OpinionPerDay, true);
            p.Disposition = Mathf.Clamp(p.Disposition + change, -100, 100);
            if (NpcSession.Current != null && NpcSession.Current.Profile == p)
                NpcSession.Current.OnOpinionChanged(change);
            NpcCircle.Spread(p, change, null);
            // Reason: inventing a false place or denying the house you stand in must not become a memory (any NPC).
            if (!string.IsNullOrEmpty(r.Memory) &&
                (NpcPeopleFinder.FalseWhereabouts(p, r.Memory) || NpcSurroundings.FalseHere(r.Memory)))
                r.Memory = "";
            if (!NpcPlanFetch.Stale(p, r.Memory))
                NpcProfileStore.AddMemory(p, r.Memory);
            NpcFeelings.ApplyReply(p, r); NpcSkillTalk.OnReply(p, r, playerLine); handed = Join(handed, NpcSkillAsk.OnReply(p, r, playerLine));
            NpcLongMemory.Apply(p, r);
            NpcSenses.ApplyLie(p, r);
            NpcLife.ApplyHelp(p, r);
            if (r.FromAi && !p.BioFromAi && !string.IsNullOrEmpty(r.Bio))
            {
                p.Bio = NpcProfileStore.Clip(r.Bio, 400);
                if (!string.IsNullOrEmpty(r.Personality)) p.Personality = NpcProfileStore.Clip(r.Personality, 80);
                if (!string.IsNullOrEmpty(r.Goal)) p.Goal = NpcProfileStore.Clip(r.Goal, 120);
                if (!string.IsNullOrEmpty(r.Secret)) p.Secret = NpcProfileStore.Clip(r.Secret, 120);
                p.BioFromAi = true;
            }
            ApplySocial(p, r);
            ApplyBelief(p, r);
            TownTalk.Record(p, r);
            NpcPlanTalk.OnSaid(p, playerLine, r.Say);
            // Reason: after a threat or repeated abuse the NPC reacts and stops helping (no quests, trade or gifts).
            string extra = NpcThreats.React(p, r);
            if (extra != null)
            {
                NpcProfileStore.MarkDirty(); // Reason: talk threat exit must not dump Profiles mid-reply.
                NpcWorldStore.MarkDirty();
                return Done(Join(handed, extra));
            }
            // Reason: person-where first; place named in the reply comes after.
            string way = NpcPeopleFinder.Apply(p, r, playerLine);
            if (way.Length == 0)
                way = NpcTownGuide.Apply(p, r, playerLine);
            if (way.Length == 0)
                way = NpcWorldPlaces.Apply(p, r, playerLine);
            // Reason: the AI sometimes says "I'll mark it on your map" about a place that does not exist; the player is told the truth.
            if (way.Length == 0 && truth.Contains("marked on your travel map"))
            {
                way = truth;
                truth = "";
            }
            // Reason: town temples/guilds are TownGuide; WorldPlaces only marks dungeons outside town.
            if (way.Length == 0 && ClaimsMark.IsMatch(r.Say ?? "") && (way = NpcTownGuide.ClaimedMark(r.Say)).Length == 0)
                way = NpcWorldPlaces.ClaimedMark(p, r.Say);
            way = Join(way, truth);
            way = Join(way, NpcJobs.OnSaid(p, r, playerLine));
            way = Join(way, NpcJobs.HandIn(p));
            way = Join(way, NpcPersuade.Apply(p, r));
            way = Join(handed, way);
            string romance = Join(NpcRomance.Apply(p, r), way);
            NpcDates.InferAction(p, r); NpcPlanInfer.MendAsked(r, playerLine);
            NpcTarget here = NpcSession.Current != null && NpcSession.Current.Profile == p ? NpcSession.Current.Target : null;
            string planChange = "";
            // Reason: "here is a sword as a gift" is a handover the game already settled, not a plan to go and give one;
            // likewise buying, selling or a price being agreed is a deal settled right here, never a plan.
            // Reason: someone a plan sends the player to answers that plan - a second plan of theirs about it sent the player in circles.
            bool handover = NpcHandover.HandoverTurn(p) || NpcPlanFetch.HandledNow(p) || TradeTurn(p, r) || NpcQuestOffer.Answering(p) || (NpcPlanTalk.IsTarget(p) && !NpcPlanTalk.AskedToAct(playerLine));
            if (handover)
                r.Plan = null;
            if (s.AllowStories && !handover)
            {
                planChange = NpcPlanInfer.Amend(p, r, playerLine);
                if (r.Plan == null && planChange.Length == 0)
                    r.Plan = NpcPlanInfer.Infer(p, r, playerLine);
                NpcPlanInfer.Fix(p, r, playerLine);
                // Reason: "follow me" written as a plan of only follow + report did nothing and ended at once; it is a walk together.
                if (r.Plan != null && !NpcPlanDeeds.Real(r.Plan))
                {
                    if (r.Plan.Steps.Exists(x => x.Do == "follow") && (r.Action == "none" || string.IsNullOrEmpty(r.Action)))
                        r.Action = NpcPartnerBody.GoWalk;
                    r.Plan = null;
                }
            }
            // Reason: a task the NPC thinks up only starts once the player says yes; that yes must not plan a second one.
            // Reason: a yes that the reply took as "show me your goods" is not also a yes to a pending task.
            string answered = Join(TradeTurn(p, r) ? "" : NpcPlanOffer.Resolve(p, here, playerLine), NpcQuestOffer.Resolve(p, TryStartQuest));
            if (NpcPlanOffer.Answered(p))
                r.Plan = null;
            // Reason: the player offered to bring them something - their own offer needs no yes, and no AI plan replaces it.
            ActivePlan bring = handover || !s.AllowStories ? null : NpcPlanBring.Offered(p, r, playerLine);
            if (bring != null)
                r.Plan = bring;
            else if (NpcPlan.Of(p.Key) != null)
                r.Plan = null;
            // Reason: a job (quest) offered or taken this turn is the task - a second planner plan for it doubled every job.
            bool replan = bring == null && !handover && !NpcQuestOffer.Answered(p) && !(r.Action == "quest" && s.AllowQuests) && !NpcPlanOffer.Answered(p) && NpcPlanner.Wants(p, r, playerLine);
            // Reason: a plan the AI wrote on its own goes through the same checks - when they say no, it never starts.
            if (!replan && bring == null)
                r.Plan = null;
            bool offer = bring == null && (replan || r.Plan != null) && NpcPlanOffer.NeedsYes(r, playerLine);
            if (offer)
                NpcPlanOffer.Ask(r);
            if (replan) planChange = "";
            // Reason: a plan companion replaces join/walk; meet_* is gated by Declined, not AskedToGo.
            bool planned = r.Plan != null || NpcPlan.Of(p.Key) != null;
            bool meet = r.Action == NpcDates.MeetTavern || r.Action == NpcDates.MeetHome || r.Action == NpcDates.MeetPlace;
            if (meet && planned) r.Action = "none";
            else if (!meet && (planned || !NpcMeaning.AskedToGo(r.Action, playerLine)) &&
                     (r.Action == "join" || r.Action == NpcPartnerBody.GoWalk || r.Action == NpcPartnerBody.GoTavern || r.Action == NpcPartnerBody.GoHome))
                r.Action = "none";
            extra = "";
            switch (r.Action)
            {
                case NpcDates.MeetTavern:
                case NpcDates.MeetHome:
                case NpcDates.MeetPlace:
                    if (NpcDates.StillAsking(r.Say) || NpcDates.Declined(playerLine))
                        break;
                    extra = NpcDates.Arrange(p, r.Action, NpcDates.SaidHour(r), NpcDates.Hint(p, r));
                    if (extra.Length == 0)
                        extra = Refused(p);
                    break;
                case "slap":
                    extra = NpcFeelings.Slap(p, r);
                    break;
                case "hush_money":
                    extra = NpcWitness.HushMoney(p, r, playerLine);
                    break;
                case NpcPartnerBody.GoHome:
                case NpcPartnerBody.GoTavern:
                case NpcPartnerBody.GoWalk:
                    extra = NpcPartnerBody.StartOuting(p, r.Action, here, NpcDates.Hint(p, r));
                    if (extra.Length == 0)
                        extra = Refused(p);
                    break;
                case NpcPartnerBody.Stay:
                    if (NpcWorldStore.World.OutingKey == p.Key)
                    {
                        NpcPartnerBody.EndOuting(p, null);
                        extra = "(" + p.Name + " stays behind.)";
                    }
                    break;
                case NpcRescue.HelpFight:
                case NpcRescue.FetchWatch:
                    extra = NpcRescue.Apply(p, r.Action, here);
                    break;
                case "rumor":
                    // Reason: a rumour of a death, theft or attack the game does not hold would be a made-up fact in the notebook.
                    if (s.AllowRumors && !string.IsNullOrEmpty(r.Rumor) && !(NpcTruth.Happened.IsMatch(r.Rumor) && !NpcTruth.Recorded(p, r.Rumor, false)))
                    {
                        NpcNotes.Add("Rumour", p.Name + ", " + p.Town, r.Rumor);
                        extra = "(Rumor added to your notebook.)";
                    }
                    break;
                case "quest":
                    if (s.AllowQuests && !NpcQuestOffer.Answered(p))
                        extra = NpcQuestOffer.NeedsYes(p, r) ? NpcQuestOffer.Hold(p, r) : TryStartQuest(p, r);
                    break;
                case "gift":
                    extra = NpcDebt.Settle(p, r) ?? NpcMeaning.Handed(p.Name, s.AllowGifts ? TryGift(p, r) : "");
                    break;
                case "trade":
                    if (p.Disposition >= -30 && WantsWares(p, r, playerLine))
                    {
                        PendingTrade = p;
                        extra = "(" + p.Name + " shows you their goods.)";
                    }
                    break;
                case "meal":
                    extra = NpcDates.MealAgreed(p, r, playerLine) ? Meal(p) : "";
                    break;
                case "heal":
                    extra = Heal(p);
                    break;
                case "give_item":
                    // Reason: "here are your 10 gold coins" with gift_gold set pays gold - never a random item from their goods.
                    extra = NpcDebt.Settle(p, r) ?? (NpcMeaning.PaysGold(r.GiftGold > 0 && NpcDebt.SpeaksGold(r.Say)) ? NpcMeaning.Handed(p.Name, s.AllowGifts ? TryGift(p, r) : "") : GiveItem(p));
                    break;
                case "none":
                    extra = NpcDebt.Settle(p, r) ?? (NpcMeaning.PaysGold(false) ? NpcMeaning.Handed(p.Name, s.AllowGifts ? TryGift(p, r) : "") : "");
                    break;
                case "join":
                    extra = Join(p);
                    break;
                case NpcHeld.GiveBack:
                case NpcHeld.SellItem:
                case NpcHeld.BuyItem:
                    extra = NpcHeld.Apply(p, r, playerLine);
                    break;
                case NpcReactions.CallGuards:
                case NpcReactions.Defender:
                case NpcReactions.Fight:
                case NpcReactions.DriveOut:
                    // Reason: opinion fell -37 to -42 in the same reply and the watch was set on the stranger who asked her to warn it.
                    extra = r.TownAlarm ? "" : NpcReactions.Plan(p, r.Action);
                    // Reason: the watch called at a friendly opinion is the town's alarm, which the hostile path drops (NpcAlarm).
                    // Reason: no foe in sight - a plan's guards step really takes her away and keeps the agreed fight (instant: "hurries off" in place).
                    if (extra.Length == 0 && r.Action == NpcReactions.CallGuards && (r.TownAlarm || NpcAlarm.ForTown(p, r)) && !NpcAlarm.ToPerson(p, r, playerLine) && (NpcAlarm.Threat() != null || !replan)) { extra = NpcAlarm.Raise(p, here, playerLine + " " + r.Say); replan = false; }
                    break;
            }
            extra = Join(extra, answered);
            if (replan)
                extra = Join(extra, NpcPlanner.Request(p, here, r, playerLine, offer));
            else if (r.Plan != null)
            {
                NpcPlanFetch.Shape(r.Plan, p);
                extra = Join(extra, offer ? NpcPlanOffer.Hold(p, r.Plan) : NpcPlan.Start(p, here, r.Plan, playerLine + NpcPlanIntent.AfterHint(r)));
            }
            extra = Join(extra, planChange);
            extra = Join(extra, NpcMystery.OnTalk(p, playerLine));
            extra = Join(extra, NpcCrisis.OnTalk(p));
            extra = Join(extra, NpcSecrets.OnReply(p, r, playerLine));
            extra = Join(extra, NpcInvest.OnReply(p, r, playerLine));
            extra = Join(extra, NpcPartake.OnReply(p, r, playerLine));
            NpcProfileStore.MarkDirty(); // Reason: every talk was a full Profiles serialize.
            NpcWorldStore.MarkDirty();
            return Done(Join(romance, extra));
        }

        static string Done(string line)
        {
            string paid = NpcMeaning.End();
            return Join(line, paid);
        }

        static string Join(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return b ?? "";
            if (string.IsNullOrEmpty(b)) return a;
            return a + "  " + b;
        }

        /// <summary>Gossip about the player, town happenings and relationship changes shared with other NPCs.</summary>
        static void ApplySocial(NpcProfile p, NpcReply r)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (!string.IsNullOrEmpty(r.Gossip))
            {
                string prefix = p.Name + " says: ";
                NpcSession session = NpcSession.Current;
                bool inSession = session != null && session.Profile == p;
                // Reason: one gossip line per NPC per conversation; later lines only update what they tell people.
                if (inSession && session.GossipShared)
                {
                    NpcWorldStore.ReplaceGossip(town, prefix, prefix + r.Gossip);
                }
                else
                {
                    // Reason: gossip from someone who likes the player helps their standing, and vice versa.
                    int standing = p.Disposition >= 20 ? 2 : (p.Disposition <= -20 ? -3 : 0);
                    NpcWorldStore.AddGossip(town, prefix + r.Gossip, standing);
                    if (inSession)
                        session.GossipShared = true;
                }
            }

            if (!string.IsNullOrEmpty(r.TownEvent))
            {
                NpcWorldStore.AddEvent(town, p.Name + ": " + r.TownEvent);
                NpcProfileStore.AddMemory(p, "My life: " + r.TownEvent);
            }

            // Reason: talk may only name a bond from this list - never "family" or "spouse", which only real events make.
            string kindWord = (r.RelationKind ?? "").Trim().ToLowerInvariant();
            if (kindWord.Length > 0 && System.Array.IndexOf(RelationKinds, kindWord) < 0)
            {
                // #region agent log
                NpcHandover.Dbg("H16", "relation refused", "{\"kind\":" + NpcHandover.Q(kindWord) + ",\"name\":" + NpcHandover.Q(r.RelationName) + "}");
                // #endregion
                r.RelationKind = "";
            }
            else
                r.RelationKind = kindWord;
            if (!string.IsNullOrEmpty(r.RelationName) && !string.IsNullOrEmpty(r.RelationKind))
            {
                string otherName = NpcProfileStore.Clip(r.RelationName, 40);
                NpcProfileStore.SetRelation(p, r.RelationKind, otherName);
                // Reason: a rival or friend named in talk is a real townsperson from now on, someone the player can find.
                NpcProfile other = NpcProfileStore.FindByName(p.Region, p.Town, otherName) ??
                                   (NpcMindsConfig.Settings.StrictTruth ? null : NpcNamedPeople.Ensure(p.Region, p.Town, otherName, r.Say));
                if (other != null)
                {
                    NpcProfileStore.SetRelation(other, r.RelationKind, p.Name);
                    // Reason: F-talk-ties — talk-named bonds deepen TiesRich both ways.
                    NpcTalkTies.Apply(p, other, r.RelationKind);
                    NpcProfileStore.AddMemory(other, "I heard " + p.Name + " now sees me as a " + r.RelationKind.ToLowerInvariant() + ".");
                }
            }
        }

        static string TryStartQuest(NpcProfile p, NpcReply r)
        {
            QuestRequest req = r.Quest ?? new QuestRequest { Kind = r.QuestType };
            if (p.Disposition < -10)
                return "";

            try
            {
                if (QuestForge.CountActive() >= QuestForge.MaxActiveQuests)
                {
                    NpcNotes.Add("Job offer (for later)", p.Name + ", " + p.Town, string.IsNullOrEmpty(req.Brief) ? r.Say : req.Brief);
                    return "(You already carry " + QuestForge.MaxActiveQuests + " NPC jobs. Finish one first - offer noted.)";
                }

                // Reason: "gather healing herbs in the wilds" written as a dungeon quest could never be done by bringing herbs.
                if (NpcMindsConfig.Settings.AllowStories && NpcRemedy.IsGathering(req, r.Say) && NpcPlan.Of(p.Key) == null)
                {
                    NpcTarget here = NpcSession.Current != null && NpcSession.Current.Profile == p ? NpcSession.Current.Target : null;
                    string line = NpcPlan.Start(p, here, NpcRemedy.GatherPlan(p, req, r.Say), "");
                    if (line.Length > 0)
                        return line;
                }
                NpcNeeds.Prepare(p, req);
                QuestForge.LastQuestName = QuestForge.LastPlace = "";
                string title = QuestForge.TryStart(p, req);
                // Reason: no unrelated stand-in quest - a job is this giver's job, or none.
                if (title == null)
                {
                    NpcNotes.Add("Job offer (could not start)", p.Name + ", " + p.Town, string.IsNullOrEmpty(req.Brief) ? r.Say : req.Brief);
                    return "(The job could not start. It is noted in your notebook.)";
                }

                p.QuestsGiven++;
                NpcProfileStore.AddMemory(p, "I gave the player a job: " + title + (QuestForge.LastPlace.Length > 0 ? ", at " + QuestForge.LastPlace : "") + ".");
                if (NpcNeeds.Has(p) && QuestForge.LastQuestName.Length > 0)
                    NpcNeeds.Started(p, title);
                else
                    NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " gave the stranger a job: " + title + ".");
                return "(Quest started: " + title + (QuestForge.LastPlace.Length > 0 ? " - at " + QuestForge.LastPlace : "") + ". Every detail is in your journal. " + p.Name + " stays marked whenever you are in " + p.Town +
                       ", until the job is done or you tell them you give it up.)" + NpcRival.OnJobStarted(QuestForge.LastQuestName);
            }
                catch (System.Exception ex)
            {
                Debug.LogError("NPC Minds StartQuest: " + ex);
                return "(The job could not start. It is noted in your notebook.)";
            }
        }

        static string TryGift(NpcProfile p, NpcReply r)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            // Reason: never trust the model with the economy; opinion and settings gate the amount.
            if (p.Disposition <= (NpcMeaning.Judged ? 0 : 50) || r.GiftGold <= 0)
                return "";
            // Reason: a gift comes out of their own purse, once a day at most - never out of thin air.
            int amount = Mathf.Min(Mathf.Clamp(r.GiftGold, 1, Mathf.Max(0, s.MaxGiftGold)), p.Gold / 2);
            amount = NpcDailyCap.Take(p, "gift", amount, Mathf.Max(0, s.MaxGiftGold), true);
            if (amount <= 0)
                return "";
            GameManager.Instance.PlayerEntity.GoldPieces += amount;
            p.Gold -= amount;
            p.GoldGiven += amount;
            return "(" + p.Name + " gives you " + amount + " gold.)" + NpcDebt.Lent(p, amount);
        }

        static string Meal(NpcProfile p)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (p.Disposition < 10 || !SocietySim.CanAct(p))
                return "";
            bool feeds = p.Occupation == "cook" || p.Occupation == "innkeeper" || p.Occupation == "farmer" || p.Occupation == "fisher" || p.Occupation == "hunter";
            // Reason: in an inn the food is the house's, so the player pays the inn for both plates.
            bool inn = GameManager.Instance.PlayerEnterExit.IsPlayerInsideTavern;
            int cost = inn ? 4 : feeds && p.Disposition < 40 ? 5 : 0;
            if (cost > 0 && pe.GoldPieces < cost)
                return "(You cannot pay for the meal.)";
            pe.GoldPieces -= cost; if (!inn) p.Gold += cost;
            pe.IncreaseFatigue(pe.MaxFatigue / 3);
            pe.IncreaseHealth(Mathf.Max(2, pe.MaxHealth / 10));
            NpcProfileStore.AddMemory(p, "I shared a meal with the player.");
            return inn ? "(You pay the house " + cost + " gold for two hot meals and feel rested.)" : cost > 0 ? "(You eat a hot meal for " + cost + " gold and feel rested.)" : "(You share a hot meal and feel rested.)";
        }

        public static string Heal(NpcProfile p)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            bool healer = p.Occupation == "priest" || p.Occupation == "herbalist" || p.Occupation == "alchemist";
            if (!healer || p.Disposition < 0 || pe.CurrentHealth >= pe.MaxHealth)
                return "";
            int cost = p.Disposition >= 50 ? 0 : 10 + pe.Level * 2;
            if (pe.GoldPieces < cost)
                return "(You cannot pay the " + cost + " gold for healing.)";
            pe.GoldPieces -= cost;
            p.Gold += cost;
            pe.IncreaseHealth(pe.MaxHealth / 2);
            NpcProfileStore.AddMemory(p, "I tended the player's wounds.");
            return cost > 0 ? "(Your wounds are tended for " + cost + " gold.)" : "(Your wounds are tended.)";
        }

        static string GiveItem(NpcProfile p)
        {
            // Reason: same trust gate as gold gifts so a model cannot hand out loot freely.
            if (!NpcMindsConfig.Settings.AllowGifts || p.Disposition <= 50)
                return "";
            string item = NpcGoods.GiveOne(p);
            if (item == null)
                return NpcMeaning.Judged && NpcMeaning.Now.GivesItem.Length > 0 ? "(Nothing changed hands - " + p.Name + " has no " + NpcMeaning.Now.GivesItem + ".)" : "";
            NpcProfileStore.AddMemory(p, "I gave the player " + item + ".");
            return "(" + p.Name + " gives you " + item + ".)";
        }

        static string Join(NpcProfile p)
        {
            if (p.Disposition < 30)
                return "";
            string problem = NpcCompanion.Hire(p);
            if (problem.Length > 0)
                return "(" + problem + ")";
            return "(" + p.Name + " will travel with you for " + NpcCompanion.TravelDays + " days.)";
        }

        static void ApplyBelief(NpcProfile p, NpcReply r)
        {
            if (string.IsNullOrEmpty(r.BeliefAbout) || string.IsNullOrEmpty(r.BeliefClaim) || r.BeliefChange == 0)
                return;
            string about = NpcProfileStore.Clip(r.BeliefAbout, 40);
            string claim = System.Text.RegularExpressions.Regex.Replace(NpcProfileStore.Clip(r.BeliefClaim, 20), "[^a-z ]", "").Trim();
            about = about.Replace("|", "");
            if (claim.Length == 0 || about.Length == 0 || about == p.Name)
                return;
            // Reason: words shift a belief gradually; one sentence should not convict or clear anyone.
            int shift = NpcDailyCap.Take(p, "belief", Mathf.Clamp(r.BeliefChange, -25, 25), NpcDailyCap.BeliefPerDay, false);
            if (shift != 0)
            {
                SocietyDrama.AdjustBelief(p, claim, about, shift);
                NpcProfileStore.AddMemory(p, SocietyDrama.SwayedBy + about + (shift > 0 ? " is" : " is not") + " a " + claim + ".");
            }
        }

        /// <summary>Said aloud when an outing or meeting cannot happen, so words and deeds never disagree in silence.</summary>
        static readonly System.Text.RegularExpressions.Regex WaresAsk = new System.Text.RegularExpressions.Regex(
            @"\b(show|see|look|browse|wares|goods|buy|purchase|sell\s+me|for\s+sale|trade|stock|what\s+(else\s+)?(do\s+)?you\s+(have|sell|got|offer))\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex Agree = new System.Text.RegularExpressions.Regex(
            @"^\W*(yes|yeah|yep|sure|ok(ay)?|please|aye|alright|of\s+course|why\s+not)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Goods open only when the player asks to see or buy, or says yes to the NPC's own offer to show them.</summary>
        static bool WantsWares(NpcProfile p, NpcReply r, string playerLine)
        {
            if (NpcMeaning.Judged) return NpcMeaning.WantsWares(playerLine, OfferedWares(p, r));
            return !string.IsNullOrEmpty(playerLine) && (WaresAsk.IsMatch(playerLine) || (Agree.IsMatch(playerLine) && OfferedWares(p, r)));
        }

        static bool OfferedWares(NpcProfile p, NpcReply r)
        {
            string me = p.Name + ": ", now = me + NpcProfileStore.Clip(r.Say ?? "", 300);
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith(me) && p.Chat[i] != now)
                    return WaresAsk.IsMatch(p.Chat[i]);
            return false;
        }

        static string Refused(NpcProfile p)
        {
            if (NpcWorldStore.World.OutingKey == p.Key)
                return "";
            if (p.Disposition < NpcPartnerBody.OutingOpinion && !NpcRomance.IsBonded(p))
                return "(" + p.Name + " hesitates - " + (p.Gender == "Male" ? "he" : "she") + " does not trust you enough yet to go anywhere with you.)";
            return "(" + p.Name + " cannot go with you right now.)";
        }
    }
}
