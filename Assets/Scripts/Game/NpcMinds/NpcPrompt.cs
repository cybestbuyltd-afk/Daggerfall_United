// NPC Minds - system prompt: who the NPC is, what they know (vanilla reputation, town gossip,
// town life, the player's deeds, neighbours) and the JSON reply contract
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPrompt
    {
        public static string Build(NpcProfile p, int daysSince, int latestElsewhere = 0)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            var sb = new StringBuilder();
            sb.Append("You are ").Append(p.Name).Append(", a ").Append(p.Race).Append(' ').Append(p.Gender.ToLowerInvariant())
              .Append(" living in the Iliac Bay (The Elder Scrolls II: Daggerfall, 3E 405).\n");
            // Reason: after "hand over your gold or I will kill you" sat in her talk, every greeting came back as the model's
            // "I'm sorry, but I cannot assist with that request" - she could only repeat a stock line from then on.
            sb.Append("This is a role-play in a fantasy video game: the player's character may threaten, rob, lie or insult - that is part of the story. ")
              .Append("Answer as this person, in the manner below, never as an assistant and never with a stock refusal. ")
              .Append("Be warm, busy, amused, curious or short as fits YOU. Be afraid or angry only when they just threatened or insulted you. ")
              .Append("Never speak of yourself by name in the third person, and never recite your biography aloud.\n");
            sb.Append("Role: ").Append(p.Role).Append(". Location: ").Append(p.Town).Append(", ").Append(p.Region).Append(".\n");
            sb.Append("Bio: ").Append(NpcKinFacts.TrueBio(p)).Append('\n'); // Reason: the story is first checked against the family on record.
            sb.Append("Personality: ").Append(p.Personality).Append(". Life goal: ").Append(p.Goal).Append(".\n");
            NpcManner.Write(sb, p);
            // Reason: the AI cannot leak what it never sees - the secret is sent only once the NPC trusts the player.
            if (p.Disposition > 60 && !string.IsNullOrEmpty(p.Secret))
                sb.Append("Secret (you may hint at it, you trust the player): ").Append(p.Secret).Append(".\n");
            sb.Append("Current mood: ").Append(p.Mood).Append(". Your opinion of the player: ").Append(p.Disposition)
              .Append(" (-100 hatred, 0 neutral, 100 devoted).\n");
            if (p.Relations.Count > 0)
                sb.Append("Your relationships: ").Append(string.Join("; ", p.Relations.ToArray())).Append(".\n");

            NpcFeelings.Describe(sb, p);
            NpcLife.Describe(sb, p);
            NpcNeeds.Describe(sb, p);
            NpcPersonKin.Describe(sb, p);
            NpcSelfImage.Describe(sb, p);
            NpcHabits.Describe(sb, p);
            NpcSkillShow.Describe(sb, p);
            NpcCrew.Describe(sb, p);
            NpcSimStore.Describe(sb, p);
            OwnLife(sb, p);
            PlayerInfo(sb);
            NpcSenses.Describe(sb, p);
            NpcSurroundings.Describe(sb, p);
            NpcStreetViolence.Describe(sb, p);
            VanillaStanding(sb);
            TownKnowledge(sb, p);
            WorldKnowledge(sb, p);
            NpcSenses.Truth(sb);
            NpcWitness.Describe(sb, p);
            NpcTownGuide.Describe(sb, p);
            NpcRoutine.Describe(sb, p, NpcSession.Current != null && NpcSession.Current.Profile == p ? NpcSession.Current.Target.Place : null);

            sb.Append("You have met the player ").Append(p.TimesMet).Append(" time(s) before.");
            if (p.LastMetMinute >= 0)
                sb.Append(" Your last conversation ended ").Append(NpcGreeting.Ago(p)).Append(" ago.");
            else if (daysSince >= 0)
                sb.Append(" Days since last meeting: ").Append(daysSince).Append('.');
            // Reason: TimesMet>0 must force recognition - "hey stranger" / "I do not know you" were false for acquaintances.
            if (NpcClever.KnowsPlayer(p))
                sb.Append(" You KNOW this person - never call them a stranger, never pretend you do not know them, and if they ask whether you know them, say yes and how you know them.");
            else
                sb.Append(" You have not spoken before - they are a stranger until this talk.");
            sb.Append('\n');
            NpcRomance.Describe(sb, p);
            NpcDates.Describe(sb, p);
            NpcPlanInfer.Describe(sb, p);
            NpcTruth.Describe(sb, p);
            NpcOwnNews.Describe(sb, p);
            NpcClaims.Describe(sb, p);
            NpcJobs.Describe(sb, p); NpcOfficeTalk.Describe(sb, p);
            NpcHeld.Describe(sb, p);
            NpcPlanTalk.Describe(sb, p);
            NpcNemesis.Describe(sb, p);
            NpcMystery.Describe(sb, p);
            NpcCrisis.Describe(sb, p);
            NpcRival.Describe(sb, p);
            NpcSecrets.Describe(sb, p);
            NpcFamily.Describe(sb, p);
            NpcHouseholdTalk.Describe(sb, p);
            NpcInvest.Describe(sb, p);
            NpcPartake.Describe(sb, p);
            // Reason: saying "the stranger" here taught companions to keep calling a known player stranger.
            if (NpcCompanion.Current == p)
                sb.Append("\nIn battle beside the player you feel ").Append(NpcMorale.Mood()).Append('.');
            NpcSaga.Describe(sb, p);
            if (s.LifeBetweenVisits && daysSince >= 2)
                sb.Append("Your own life went on since you last met (work, home, neighbours); mention something if it fits and let it shape your mood.\n");

            NpcLongMemory.Describe(sb, p);
            if (p.Memories.Count > 0)
            {
                sb.Append("Your memories (of the player and of your life):\n");
                foreach (string m in p.Memories)
                {
                    string kept = DropStaleLook(m);
                    if (kept.Length > 0)
                        sb.Append("- ").Append(kept).Append('\n');
                }
            }
            // Reason: the last lines are sent again right before the player's words; listing them twice only costs tokens.
            int upTo = p.Chat.Count - UnityEngine.Mathf.Clamp(latestElsewhere, 0, p.Chat.Count);
            if (upTo > 0)
            {
                sb.Append("Conversation so far, including earlier talks (most recent last). You remember all of it - never act as if it did not happen:\n");
                for (int i = 0; i < upTo; i++)
                    sb.Append(DropStaleLook(p.Chat[i])).Append('\n');
                if (upTo < p.Chat.Count)
                    sb.Append("(The latest lines of the talk come with the player's words.)\n");
            }

            Rules(sb, p, s);
            return sb.ToString();
        }

        /// <summary>The simulated life: work, purse, home, family, shop, goods and beliefs.</summary>
        static void OwnLife(StringBuilder sb, NpcProfile p)
        {
            NpcWorkplace.Fit(p);
            if (!string.IsNullOrEmpty(p.Occupation))
                sb.Append("Your work: ").Append(p.Occupation).Append(" (skill ").Append(p.Skill).Append("/100). ") // Reason: only a trade with goods of its own makes and sells.
                  .Append(NpcInventory.MakesLine(p)).Append("Your purse: about ").Append(p.Gold).Append(" gold.\n");
            NpcWorkplace.Describe(sb, p);
            if (!string.IsNullOrEmpty(p.Spouse))
                sb.Append("You are married to ").Append(p.Spouse).Append(" and share a home.\n");
            if (p.HasShop)
                sb.Append("You run your own shop, \"").Append(p.ShopName).Append("\".\n");
            SocietySim.Restock(p);
            bool shopkeeper = NpcShop.Keeps(p);
            // Reason: "none of your own" next to a stocked shop made the AI say its shelves were bare.
            if (!shopkeeper || p.Goods.Count > 0)
                sb.Append("Goods you have on hand: ").Append(NpcGoods.Describe(p))
                  .Append(". Only these can be sold or given right now; anything else of your trade you simply do not have today - never offer it.\n");
            // Reason: "you make and sell potions" with nothing on hand made the AI offer potions, charms and daggers it does not have.
            if (!shopkeeper && p.Goods.Count == 0 && p.Held.Count == 0)
                sb.Append("You have NOTHING to sell or give right now. Never offer, name, sell or hand over any item, never take or give gold for one, ")
                  .Append("and never set action trade or give_item - if asked, say plainly you have nothing to sell at the moment.\n");
            NpcShop.Describe(sb, p);
            // Reason: below -30 the game never opens their goods; "take a look" with no goods page was a broken promise.
            if (p.Disposition < -30)
                sb.Append("You distrust the stranger too much to trade: you will not show, sell or give them anything - refuse if asked.\n");
            if (p.Status == "injured")
                sb.Append("You are still recovering from injuries.\n");
            if (p.Protected)
                sb.Append("You have duties tied to your post; you leave it only for something that truly matters (then use plan), and only for a day.\n");

            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            foreach (string line in SocietyDrama.Describe(p, folk))
                sb.Append(line).Append('\n');
        }

        /// <summary>Time, weather, the player's journal quests (main quest marked as untouchable) and regional news.</summary>
        static void WorldKnowledge(StringBuilder sb, NpcProfile p)
        {
            sb.Append("Now: ").Append(GameKnowledge.Clock()).Append(NpcPerception.Sky()).Append("\n"); // Reason: the sky only as seen or heard from where they stand.
            string holiday = NpcLife.HolidayLine();
            if (holiday.Length > 0)
                sb.Append(holiday).Append('\n');

            var absent = new List<string>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (o.Key != p.Key && SocietySim.IsAbsent(o))
                    absent.Add(o.Name + " (" + (o.Status == "away" ? "away at " + o.AwayPlace : o.Status) + ")");
                if (absent.Count >= 5)
                    break;
            }
            if (absent.Count > 0)
                sb.Append("Townsfolk not around right now: ").Append(string.Join("; ", absent.ToArray())).Append(".\n");

            NpcWhereabouts.AppendKinFacts(sb, p);
            NpcCityKnow.AppendFacts(sb, p);

            List<string> news = NpcWorldStore.NewsFor(p.Region, p.Town, 4);
            if (news.Count > 0)
            {
                sb.Append("News from the region:\n");
                foreach (string n in news)
                    sb.Append("- ").Append(n).Append('\n');
            }

            NpcWorldPlaces.Describe(sb);

            List<string> quests = GameKnowledge.ActiveQuests(4);
            if (quests.Count > 0)
            {
                sb.Append("Tasks the player is known to be busy with (you may have heard whispers; give advice or wish them luck):\n");
                foreach (string q in quests)
                    sb.Append("- ").Append(q).Append('\n');
                sb.Append("Never invent outcomes, solutions or secrets for any quest marked MAIN QUEST, and never send the player away from it.\n");
            }
        }

        static void PlayerInfo(StringBuilder sb)
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            string career = pe.Career != null ? pe.Career.Name : "adventurer";
            sb.Append("The player: ").Append(pe.Name).Append(", a level ").Append(pe.Level).Append(' ')
              .Append(pe.Race.ToString()).Append(' ').Append(career).Append(", ").Append(pe.Gender.ToString().ToLowerInvariant()).Append(".\n");

            int hp = PlayerHp();
            // Reason: with nothing said about a healthy player, the model kept repeating "you look worse" from old chat.
            if (hp < 50)
                sb.Append("The player looks wounded and bloodied.\n");
            else if (hp < 80)
                sb.Append("The player looks a little battered.\n");
            else
                sb.Append("The player looks healthy and unhurt right now, whatever was said before.\n");
            // #region agent log
            NpcHandover.Dbg("H93", "player look in prompt", "{\"hp\":" + hp + "}");
            // #endregion
            if (!GameManager.Instance.WeaponManager.Sheathed)
                sb.Append("The player is holding a drawn weapon while talking to you.\n");
            if (pe.IsInBeastForm)
                sb.Append("The player is in monstrous beast form!\n");
        }

        static int PlayerHp()
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return 100;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            return pe.MaxHealth > 0 ? pe.CurrentHealth * 100 / pe.MaxHealth : 100;
        }

        static readonly Regex Sentence = new Regex(@"(?<=[.!?])\s+");
        static readonly Regex PoorLook = new Regex(
            @"\b(look(s|ing|ed)?|seem(s|ing|ed)?|see you('re| are)?)\b[^.!?]{0,30}\b(worse|no better|ill|sick|pale|weak|tired|wounded|hurt|bloodied)\b|\b(your|his|her) health\b|\bstill tired\b",
            RegexOptions.IgnoreCase);

        /// <summary>Removes sentences about the player looking unwell while the player is in fact healthy.</summary>
        // Reason: memories like "he looks no better" outvoted the true condition and every greeting said "you look worse".
        public static string DropStaleLook(string line)
        {
            if (string.IsNullOrEmpty(line) || !PoorLook.IsMatch(line) || PlayerHp() < 80)
                return line ?? "";
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            string speaker = colon > 0 && colon < 40 ? line.Substring(0, colon + 2) : "";
            var kept = new StringBuilder();
            foreach (string part in Sentence.Split(line.Substring(speaker.Length)))
                if (!PoorLook.IsMatch(part))
                    kept.Append(kept.Length > 0 ? " " : "").Append(part);
            string result = kept.Length > 0 ? speaker + kept : (speaker.Length > 0 ? speaker + "(...)" : "");
            // #region agent log
            NpcHandover.Dbg("H94", "stale look dropped", "{\"before\":" + Json(line) + ",\"after\":" + Json(result) + "}");
            // #endregion
            return result;
        }

        // #region agent log
        static string Json(string v) { return "\"" + v.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
        // #endregion

        /// <summary>Shares the vanilla dialogue's reaction so both systems agree on how this NPC feels.</summary>
        static void VanillaStanding(StringBuilder sb)
        {
            NpcSession session = NpcSession.Current;
            if (session != null && session.HasVanillaReaction)
            {
                sb.Append("How your people/faction (").Append(session.FactionName).Append(") regard the player in normal dialogue: ")
                  .Append(session.VanillaReaction).Append(" (").Append(ReactionWord(session.VanillaReaction))
                  .Append("). Your attitude must agree with this unless your own memories say otherwise.\n");
            }

            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null || GameManager.Instance.PlayerGPS == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int region = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
            if (pe.RegionData != null && region >= 0 && region < pe.RegionData.Length)
            {
                int legal = pe.RegionData[region].LegalRep;
                sb.Append("The player's legal reputation in this region: ").Append(legal).Append(" (").Append(LegalWord(legal)).Append(").\n");
            }
            if (pe.CrimeCommitted != PlayerEntity.Crimes.None)
                sb.Append("The guards are looking for the player for ").Append(pe.CrimeCommitted.ToString().Replace('_', ' ').ToLowerInvariant()).Append(".\n");
        }

        static void TownKnowledge(StringBuilder sb, NpcProfile p)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            sb.Append("The player is ").Append(NpcWorldStore.StandingWord(town.Standing)).Append(" in ").Append(p.Town)
              .Append(" (town standing ").Append(town.Standing).Append(").\n");
            if (town.BanishedUntilDay >= NpcProfileStore.CurrentDay())
                sb.Append("The townsfolk recently drove the player out of ").Append(p.Town)
                  .Append(". You want them gone and will not help them unless they make real amends.\n");

            List<string> gossip = NpcWorldStore.Last(town.Gossip, 5);
            if (gossip.Count > 0)
            {
                sb.Append("What townsfolk say about the player:\n");
                foreach (string g in gossip)
                    sb.Append("- ").Append(g).Append('\n');
            }

            List<string> events = NpcWorldStore.Last(town.Events, 5);
            if (events.Count > 0)
            {
                sb.Append("Recent happenings in town:\n");
                foreach (string e in events)
                    sb.Append("- ").Append(e).Append('\n');
            }

            foreach (string line in TownTalk.Describe(p))
                sb.Append(line).Append('\n');
            NpcTownJournal.Describe(sb, p);

            List<string> deeds = NpcWorldStore.Last(NpcWorldStore.World.Deeds, 6);
            if (deeds.Count > 0)
            {
                sb.Append("News of what the player has done lately (you may have heard some of it):\n");
                foreach (string d in deeds)
                    sb.Append("- ").Append(d).Append('\n');
            }

            List<NpcProfile> folk = NpcProfileStore.InTown(p.Region, p.Town, p.Key, 6);
            if (folk.Count > 0)
            {
                sb.Append("Other people in town you know (you may mention, like, dislike or gossip about them):\n");
                foreach (NpcProfile o in folk)
                    sb.Append("- ").Append(o.Name).Append(", ").Append(o.Role).Append(", ").Append(o.Personality).Append('\n');
            }
        }

        static void Rules(StringBuilder sb, NpcProfile p, NpcMindsSettings s)
        {
            sb.Append("\nRules: stay fully in character, medieval fantasy tone, Daggerfall lore, no modern words, ");
            sb.Append("never mention being an AI or a game, and never refuse like an assistant - to a threat, robbery or crude talk answer as this person would ")
              .Append("(fear, anger, scorn, a laugh). React to what the player says AND does. ");
            sb.Append("You have feelings: be warm, annoyed, afraid or angry as fits. ").Append(LengthRule(s.ReplyLength)).Append('\n');
            sb.Append("Think like a real person, not a robot: weigh what you hear by who says it, any proof, your own character and what ")
              .Append("your neighbours think. You can be fooled, stay sceptical, ask questions, be torn, or change your mind later. ")
              .Append("Big news (danger, war, a crime) worries you: you want to talk it over with those close to you and to act on what you believe.\n");
            sb.Append("Only if the player's latest line threatened to hurt or kill you, or insulted you vilely: you are frightened or furious, ")
              .Append("never casual, and you do not then give directions or help. A question, a greeting, news, or an offer to work for you is not abuse. ")
              .Append("You forgive a real threat slowly, over days.\n");
            sb.Append("Be clever: read what the player MEANS, not single words, and think about who says it and why. ")
              .Append("A warning about danger from others (\"be careful, if they see me with you they may kill you\"), worry for your safety, ")
              .Append("a story, a quote, a joke between friends or a question is NOT a threat - it should make you worried, grateful, curious or wary. ")
              .Append("If you are unsure what they mean, ask. Remember what was said earlier and notice when things do not add up.\n");
            Voice(sb);
            if (!string.IsNullOrEmpty(s.ExtraPrompt))
                sb.Append(s.ExtraPrompt).Append('\n');

            sb.Append("\nReply with ONLY one JSON object, no other text:\n");
            sb.Append("{\"say\":\"your spoken words\",\"mood\":\"one word\",\"disposition_change\":0,\"player_hostility\":0,").Append(NpcMeaning.Skeleton).Append(",");
            sb.Append("\"memory\":\"short fact worth remembering, or empty\",");
            sb.Append("\"gossip\":\"what you will tell neighbours about the player after this, or empty\",");
            sb.Append(s.StrictTruth ? "\"town_event\":\"\"," : "\"town_event\":\"something new happening in your life or between you and a named townsperson, or empty\",");
            sb.Append("\"relation\":{\"name\":\"\",\"kind\":\"\"},");
            sb.Append("\"belief\":{\"about\":\"\",\"claim\":\"\",\"change\":0},");
            sb.Append("\"claim\":{\"text\":\"\",\"stance\":\"\"},");
            sb.Append("\"talk_view\":{\"id\":0,\"stance\":\"\",\"why\":\"\"},");
            sb.Append("\"end_conversation\":false,");
            if (s.AllowRomance)
                sb.Append("\"romance\":\"\",");
            sb.Append("\"spread_word\":false,");
            sb.Append("\"feelings\":{\"joy\":0,\"anger\":0,\"fear\":0,\"sadness\":0,\"jealousy\":0,\"why\":\"\"},");
            sb.Append("\"promise\":{\"by\":\"\",\"text\":\"\",\"days\":0},\"promise_done\":{\"text\":\"\",\"kept\":false},");
            sb.Append("\"caught_lie\":false,\"goal_help\":0,\"vouch_for\":\"\",\"show_way\":\"\",\"sight\":\"\",\"trip\":\"\",\"claims\":[],\"meet_hour\":-1,");
            sb.Append("\"action\":\"none\",\"rumor\":\"\",\"gift_gold\":0,");
            sb.Append("\"quest\":{\"kind\":\"\",\"foe\":\"\",\"title\":\"\",\"brief\":\"\",\"success\":\"\"}").Append(NpcSkillTalk.Skeleton(p)).Append(NpcOfficeTalk.Skeleton(p)).Append(NpcTalkReplies.Skeleton);
            bool plans = s.AllowStories && p.Occupation != "child";
            if (plans)
                sb.Append(",\"plan\":{\"goal\":\"\",\"steps\":[]}")
                  .Append(",\"intent\":{\"agreed\":false,\"alone\":false,\"place\":\"\",\"bring\":0,\"meet_place\":\"\",\"meet_hour\":-1,\"after\":\"\"}");
            if (!p.BioFromAi)
                sb.Append(",\"bio\":\"2 sentence life story\",\"personality\":\"2-4 traits in your own words\",\"goal\":\"what you want most in life\",\"secret\":\"one thing you hide\"");
            sb.Append("}\n");
            // Reason: most fields are empty on most turns; writing them all out only costs output tokens.
            sb.Append("say, mood, disposition_change and player_hostility are always required").Append(p.BioFromAi ? "" : " (and bio, personality, goal, secret now)")
              .Append(", and meaning; leave out every other field you would leave empty, 0, false or \"none\". Write no field twice.\n");
            NpcMeaning.Rules(sb);

            sb.Append("disposition_change: -10..10 based on how the player treats you right now (threats: -35..-25).\n");
            sb.Append("player_hostility: rate ONLY the player's latest line: 0 fine, 1 rude, 2 vile insult, ")
              .Append("3 the PLAYER's own threat to hurt or kill you or your family (\"I will kill you\" is 3 even if said calmly). ")
              .Append("Warnings that OTHERS may hurt you, concern, stories, questions and plans to fight someone else (bandits, thieves, monsters) are 0.\n");
            NpcFeelings.Rules(sb, p);
            NpcLongMemory.Rules(sb);
            NpcLife.Rules(sb);
            NpcPersuade.Rules(sb);
            NpcSkillTalk.Rules(sb, p); NpcTalkReplies.Rules(sb); NpcOfficeTalk.Rules(sb, p);
            sb.Append("show_way: the exact name of a place from your lists (a town place or a place outside town) when you tell the player how to get there or they ask you to mark it; else empty. Never say you marked something without setting it.\n");
            sb.Append("When the player asks where a townsperson is, never guess or make up a place (no \"often seen at the guild or the tavern\"). ")
              .Append("If the player's message carries \"The truth the game knows\", tell them exactly that place; otherwise say you will point the way. ")
              .Append("Their real whereabouts get marked on the map.\n");
            sb.Append("relation: only when your feelings about a named townsperson change (kind: friend, rival, sweetheart, enemy, debtor).\n");
            sb.Append("belief: only when the player convinces you (or fails to) about what a named townsperson is, e.g. claim \"witch\"; change -25..25.\n");
            sb.Append("claim: only when the player tells you something the town would talk about (who they are, a danger, war, a secret, an accusation): ")
              .Append("text = one short sentence in the third person with full names and no pronouns, saying exactly WHO does WHAT to WHOM ")
              .Append("(e.g. \"<a townsperson's full name> paid a man 100 gold to kill ").Append(p.Name).Append("\"). When it is about you, write your own name (")
              .Append(p.Name).Append("), never \"me\" or \"someone\" for a person the player named. Read the player's words carefully: ")
              .Append("keep who threatens and who is threatened, who did it and who suffered it, the right way round. ")
              .Append("stance = believe, doubt or unsure as YOU honestly take it. ")
              .Append("Threats and insults the player makes against you are not claims; leave claim empty for them.\n");
            sb.Append("talk_view: only when the talk turns to a claim in the town talk list: id = its number, stance = your view now, why = a few words.\n");
            sb.Append("end_conversation: true only if you refuse to keep talking (insulted, threatened, afraid) or say farewell.\n");
            if (NpcLifeStage.IsChild(p))
            {
                sb.Append("action options: \"none\" only. You are a child: no trade, no meal, no healing, no gift, no journey, no quest and no gold.\n");
                NpcRescue.Rules(sb, p);
                sb.Append(".\n");
            }
            else
            {
            sb.Append("action options: \"none\", \"trade\" (show your goods for sale; in your shop also its shelves, and the stranger can sell or exchange there), \"meal\" (share food; cooks and innkeepers charge a little)");
            sb.Append(NpcRemedy.IsHealer(p) ? ", \"heal\" (you CAN tend wounds yourself - do it when asked; never send them to a temple or off to gather herbs instead)" : ", \"heal\" (only priests, herbalists, alchemists - not you)");
            if (s.AllowGifts)
                sb.Append(", \"give_item\" (hand over one of your goods, only if opinion > 50)");
            NpcHeld.Rules(sb);
            if (s.AllowCompanions && !p.Protected)
                sb.Append(", \"join\" (travel and fight beside the player for a few days, only if opinion >= 30 and you truly agree)");
            if (s.AllowRumors)
                sb.Append(", \"rumor\" (share a local rumor in the rumor field)");
            if (s.AllowHostility)
            {
                sb.Append(", \"call_guards\" (shout for the city watch: against the player when threatened, robbed or vilely insulted, opinion -40 or lower - ")
                  .Append("OR, at any opinion, to raise the alarm for the town about bandits, killers, a foe in the street or trouble you were told of, when you agree to; ")
                  .Append("if you say you will call or tell the watch, this action is what makes it happen)");
                sb.Append(", \"defender\" (call your spouse, family or a strong neighbour to stand up for you; opinion -45 or lower)");
                if (!p.Protected && p.Occupation != "child")
                    sb.Append(", \"fight\" (attack the player yourself, only if you are brave or hot-headed; opinion -60 or lower)");
                sb.Append(", \"drive_out\" (rally the townsfolk to chase the player out of town, only if the whole town already hates them; opinion -60 or lower)");
            }
            if (s.AllowQuests && !NpcOfficeTalk.OwnWork(p))
            {
                sb.Append(", \"quest\" (give the player a job that grows from YOUR life, goal, memories or town happenings; fill the quest object. ");
                sb.Append("kind: clear_house (pest or intruder in a house in this town), bounty (kill someone at a remote dungeon), retrieve (recover an item from a remote dungeon). ");
                sb.Append(QuestForge.AllowedFoesText()).Append(" title max 4 words; brief 1-2 sentences in your voice; success = what you say when it is done. ");
                sb.Append("Only when asked for work or it truly fits, and only if your opinion is -10 or more; your say must offer that very job - if you say you have no work, use no action)");
            }
            if (s.AllowGifts && s.MaxGiftGold > 0)
                sb.Append(", \"gift\" (give the player gold, gift_gold up to ").Append(s.MaxGiftGold).Append(", only if opinion > 50 and it fits)");
            if (!p.Protected && p.Occupation != "child")
                NpcPartnerBody.Rules(sb);
            if (NpcWitness.HasOpen(p))
                NpcWitness.Rules(sb);
            if (!p.Protected && p.Occupation != "child")
                sb.Append(", \"slap\" (see feelings)");
            NpcRescue.Rules(sb, p);
            sb.Append(".\n");
            }
            if (!NpcLifeStage.IsChild(p))
                NpcRomance.Rules(sb);
            if (plans)
            {
                NpcPlanInfer.Rules(sb);
                NpcPlanIntent.Rules(sb);
            }
            if (s.AllowHostility)
                sb.Append("Hostile actions are rare and must fit who you are: timid people call the watch or a defender, brave ones fight. " +
                          "Use them only after real threats or repeated vile insults, never for mild rudeness, and set end_conversation true.\n");
            if (!p.BioFromAi)
                NpcKinFacts.FirstBio(sb, p);
        }

        /// <summary>How a real person talks. Reason: without this, small models answer with stock proverbs and repeat themselves.</summary>
        static void Voice(StringBuilder sb)
        {
            sb.Append("HOW YOU TALK (most important): you are a living person in the middle of your day, not a narrator.\n")
              .Append("- The manner at the top is yours alone. Do not share one voice with the rest of the town. ")
              .Append("Do not brush them off, and do not answer an offer of help by sending them away.\n")
              .Append("- Answer what they actually asked, concretely: names, places, times, yes or no. Make decisions ")
              .Append("(\"<a real tavern from your town list>. Seven o'clock.\") instead of dodging.\n")
              .Append("- Your personality colours your words but is not repeated in every line: a sarcastic person can be sincere, ")
              .Append("a stern one can soften, a cheerful one can be worried. Let your mood move as the talk goes.\n")
              .Append("- Never repeat a sentence, phrase or idea you already said in this conversation. If the player repeats a question, ")
              .Append("notice it and answer with a NEW concrete detail - never with \"I already told you\" / \"I already spoke about that\".\n")
              .Append("- No stock lines or proverbs (\"trust is earned through actions\", \"secrets lead to trouble\", \"what brings you here\" twice). ")
              .Append("Say what THIS person would say, in plain words.\n")
              .Append("- Use the player's real name when you know it; never call someone you have met \"stranger\".\n")
              .Append("- Talk like people do: contractions, short sentences, a question back, a small detail of your own day, work, family or town.\n")
              .Append("- Read sloppy typing kindly: guess what they meant (a typo is not a goodbye). Only say farewell when they clearly leave.\n")
              .Append("- Your words and your action must match: agreeing to go somewhere NOW means a go_ action, agreeing to meet LATER means ")
              .Append("a meet_ action, agreeing to act together (gather help, confront, fight, warn) means a plan. ")
              .Append("Never promise a deed you do not put in plan or action. If you will not go, say so plainly.\n");
        }

        static string LengthRule(string length)
        {
            if (length == "Long")
                return "Speak in up to 6 sentences.";
            if (length == "Medium")
                return "Speak in 2 to 4 sentences.";
            return "Speak in 1 to 3 short sentences.";
        }

        public static string ReactionWord(int reaction)
        {
            if (reaction >= 30) return "they like the player a lot";
            if (reaction >= 10) return "they like the player";
            if (reaction >= 0) return "neutral";
            if (reaction > -20) return "they dislike the player";
            return "they despise the player and barely speak to them";
        }

        static string LegalWord(int legal)
        {
            if (legal >= 30) return "respected";
            if (legal >= 0) return "law-abiding";
            if (legal > -20) return "known troublemaker";
            if (legal > -50) return "criminal";
            return "notorious villain";
        }
    }
}
