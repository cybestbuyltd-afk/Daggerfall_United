// NPC Minds - healers keep their word. A herbalist, alchemist or priest who says "here, a healing potion" really hands
// one over; "tend my wounds" is answered with real healing (or an honest no), not a trip to the temple and a herb hunt;
// herbs brought for a remedy end in that remedy; and "go gather herbs" is a herb hunt in the open, never a dungeon quest.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace NpcMinds
{
    public static class NpcRemedy
    {
        const int PotionsPerDay = 1;

        static readonly Regex HealAsk = new Regex(@"\b(heal\w*|tend\w*|wounds?|wounded|hurt|injur\w*|bleed\w*|cure|patch\s+me|bandage\w*)\b", RegexOptions.IgnoreCase);
        static readonly Regex PotionAsk = new Regex(@"\b(potions?|remed(y|ies)|tonic|salve|elixir|draught|poultice)\b", RegexOptions.IgnoreCase);
        static readonly Regex Hands = new Regex(@"\b(here\s+(you\s+go|you\s+are|it\s+is|is|'s)|here'?s|take\s+(this|it)|i('ve|\s+have)\s+(made|prepared|brewed|mixed)|prepare\s+(it|one|that)\s+(for\s+you|now|right\s+away)|right\s+away|just\s+a\s+moment|drink\s+(this|it))\b", RegexOptions.IgnoreCase);
        static readonly Regex Tends = new Regex(@"\b(let\s+me|i('ll|\s+will)|here)\b[^.!?]*\b(tend|clean|bandage|dress|patch|salve|poultice|heal|stitch|wrap)\w*", RegexOptions.IgnoreCase);
        static readonly Regex Refuses = new Regex(@"\b(can't|cannot|can\s+not|won't|unable|don't\s+have|no\s+longer|later|tomorrow|not\s+(now|yet|able))\b", RegexOptions.IgnoreCase);
        static readonly Regex HerbWords = new Regex(@"\b(herbs?|plants?|flowers?|berr(y|ies)|roots?|leaves|mushrooms?|ingredients?|petals?)\b", RegexOptions.IgnoreCase);
        static readonly Regex DungeonWords = new Regex(@"\b(dungeon|cave|crypt|tomb|ruin|lair|keep|castle|tower|mine|stolen|thief|thieves|bandit)\w*", RegexOptions.IgnoreCase);

        static readonly Regex PayWords = new Regex(@"\b(pay|paid|payment|gold|coins?|septims?|price|cost|charge|fee|not\s+(for\s+)?free|for\s+free)\b", RegexOptions.IgnoreCase);
        static readonly Regex FreeOffer = new Regex(@"\b(i'?ll|i\s+will|i\s+can|i\s+do)\s+[^.!?]*\bfor\s+free\b|\bno\s+charge\b|\bfree\s+of\s+charge\b|\bon\s+the\s+house\b", RegexOptions.IgnoreCase);
        static int healKey;

        public static bool IsHealer(NpcProfile p)
        {
            return p != null && (p.Occupation == "priest" || p.Occupation == "herbalist" || p.Occupation == "alchemist");
        }

        /// <summary>The prompt truth for a player asking to be healed or for a remedy, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            string line = playerLine ?? "";
            bool heal = HealAsk.IsMatch(line), potion = PotionAsk.IsMatch(line);
            if (p == null || (!heal && !potion))
                return "";
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            bool hurt = pe.CurrentHealth < pe.MaxHealth;
            if (!IsHealer(p))
                return heal && hurt
                    ? "\n(The truth the game knows: you are no healer and cannot tend wounds. Say so, and point them to a real temple from your town list (set show_way). " + NpcBrain.GameTag + ")"
                    : "";
            if (p.Disposition < 0)
                return "\n(The truth the game knows: you are a " + p.Occupation + " and could heal them, but you dislike them; you may refuse. " + NpcBrain.GameTag + ")";
            int cost = Cost(p);
            string price = cost > 0 ? "it costs " + cost + " gold" : "you do it for free, you like them";
            var sb = new System.Text.StringBuilder("\n(The truth the game knows: you are a " + p.Occupation + " and CAN help right here, yourself - never send them to the temple and never ask them to gather herbs first. ");
            if (heal && hurt)
                sb.Append("To tend their wounds now set action \"heal\" (").Append(price).Append("). ");
            if (potion || heal)
                sb.Append(CanGive(p) ? "You also have the makings of one healing potion today; when you hand it over say so plainly (" + price + ") and it really goes into their pack. "
                                     : "You have no more healing potions today; say so. ");
            sb.Append(NpcBrain.GameTag).Append(')');
            return sb.ToString();
        }

        /// <summary>After the reply: words that hand over a potion or tend wounds become real. Returns a line for the player, or "".</summary>
        public static string Apply(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || r == null || !IsHealer(p) || p.Disposition < 0)
                return "";
            string say = r.Say ?? "";
            string action = r.Action ?? "";
            NpcMeaning m = NpcMeaning.Now;
            bool tend, potion;
            if (NpcMeaning.Judged)
            {
                // Reason: the AI judged what it really hands over now and whether a healing was agreed; a potion handed
                // over is that, not a tending.
                potion = PotionAsk.IsMatch(m.GivesItem);
                tend = !potion && m.Player == NpcMeaning.Heal && m.Deal.Length > 0;
            }
            else
            {
                bool refuses = Refuses.IsMatch(say) || say.TrimEnd().EndsWith("?");
                tend = !refuses && HealAsk.IsMatch(playerLine ?? "") && Tends.IsMatch(say);
                potion = !refuses && PotionAsk.IsMatch(say) && Hands.IsMatch(say);
            }
            // #region agent log
            if (NpcMeaning.Judged || tend || potion)
                NpcHandover.Dbg("H48", "remedy judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"player\":" + NpcHandover.Q(m.Player) +
                    ",\"givesItem\":" + NpcHandover.Q(m.GivesItem) + ",\"tend\":" + NpcHandover.B(tend) + ",\"potion\":" + NpcHandover.B(potion) + ",\"action\":" + NpcHandover.Q(action) + "}");
            // #endregion
            if (action != "heal" && tend)
                return NpcActions.Heal(p);
            if (potion)
                return Give(p, false);
            return "";
        }

        /// <summary>Herbs brought for a remedy: the healer makes it and hands it over. Returns a line for the player, or "".</summary>
        public static string ForDeal(NpcProfile p, ActivePlan plan, string talk)
        {
            if (p == null || plan == null || !IsHealer(p))
                return "";
            // Reason: a plan from the general planner is only "gather herbs for X" - the potion was promised in the talk.
            string deal = plan.Goal + " " + plan.Outcome + " " + (talk ?? "");
            bool remedy = PotionAsk.IsMatch(deal) || HealAsk.IsMatch(plan.Goal + " " + plan.Outcome);
            // #region agent log
            NpcHandover.Dbg("H120", "remedy for herbs", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"remedy\":" + NpcHandover.B(remedy) + ",\"canGive\":" + NpcHandover.B(CanGive(p)) + ",\"goal\":" + NpcHandover.Q(plan.Goal) + "}");
            // #endregion
            if (!remedy)
                return "";
            // Reason: "I don't do this for free, you'll have to pay" is a price - the herbs alone do not pay for the work.
            bool paid = PayWords.IsMatch(talk ?? "") && !FreeOffer.IsMatch(talk ?? "");
            return Give(p, true, paid);
        }

        /// <summary>A herb deal is done: the remedy is made, any herb job of the giver is paid, and the NPC remembers what came
        /// of it so later talks move on. Returns text to add to the player's note ("" or starting with a space).</summary>
        public static string AfterDeal(NpcProfile p, ActivePlan plan, string items, string deal)
        {
            string made = ForDeal(p, plan, deal + " " + NpcCraft.Recent(p));
            string job = NpcJobs.FulfilledByHerbs(p);
            NpcProfileStore.AddMemory(p, NpcHandover.UsedPrefix + "I used the " + items + " they brought for " + plan.Goal +
                                         Purpose(deal) + " - it is done" + (made.Length > 0 ? ", and I made them a healing potion" : "") + ".");
            // Reason: anything else the things were asked for ("to brew a tonic", "to make a charm") is really made too.
            string crafted = made.Length == 0 ? NpcCraft.Made(p, deal, items) : "";
            plan.Paid |= made.Length > 0 || crafted.Length > 0 || job.Length > 0;
            return (made.Length > 0 ? " " + made : "") + crafted + (job.Length > 0 ? " " + job : "");
        }

        /// <summary>"Gather healing herbs" is a herb hunt in the open (a fetch), never a quest to a dungeon.</summary>
        public static bool IsGathering(QuestRequest req, string say)
        {
            if (req == null)
                return false;
            string words = (req.Title ?? "") + " " + (req.Brief ?? "") + " " + (say ?? "");
            return HerbWords.IsMatch(words) && !DungeonWords.IsMatch((req.Title ?? "") + " " + (req.Brief ?? ""));
        }

        /// <summary>Why the NPC wanted the items, in their own words from the deal ("to help my sibling"), or "".</summary>
        public static string Purpose(string deal)
        {
            Match m = Regex.Match(deal ?? "", @"\b(help|heal|cure|save|protect|ease|treat|for)\s+(my|our|the)\s+([\w' ]{3,40}?)(?=[.,!?;]|\s+(and|but|with|so)\b)", RegexOptions.IgnoreCase);
            return m.Success ? " (to " + m.Groups[1].Value.ToLowerInvariant() + " " + m.Groups[2].Value.ToLowerInvariant() + " " + m.Groups[3].Value.Trim() + ")" : "";
        }

        public static ActivePlan GatherPlan(NpcProfile p, QuestRequest req, string say)
        {
            string what = ((req.Title ?? "") + " " + (req.Brief ?? "") + " " + (say ?? "")).Trim();
            bool remedy = IsHealer(p) && (PotionAsk.IsMatch(what) || HealAsk.IsMatch(what));
            var plan = new ActivePlan
            {
                Goal = NpcProfileStore.Clip(string.IsNullOrEmpty(req.Title) ? "gather herbs for " + p.Name : req.Title, 60),
                Outcome = remedy ? "a healing potion made from them" : "",
            };
            plan.Steps.Add(new PlanStep { Do = NpcPlanFetch.Verb, Who = NpcProfileStore.Clip(what, 200), Count = 2 });
            return plan;
        }

        static string Give(NpcProfile p, bool owed, bool paid = false)
        {
            if (!CanGive(p))
                return "";
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int cost = !owed ? Cost(p) : paid ? UnityEngine.Mathf.Max(5, Cost(p) / 2) : 0;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem potion = Potion();
            if (potion == null)
                return "";
            if (pe.GoldPieces < cost)
            {
                if (!owed)
                    return "(You cannot pay the " + cost + " gold for the potion.)";
                // Reason: the work is done but unpaid - the potion waits in their goods until the player buys it.
                p.Goods.Insert(0, "potion:" + healKey);
                NpcDailyCap.Spend("potion|" + p.Key, 1);
                NpcProfileStore.AddMemory(p, "I made the healing potion from the stranger's herbs, but they could not pay my " + cost + " gold; it waits in my goods until they buy it.");
                NpcProfileStore.AddChat(p, "Game note", p.Name + " made " + potion.LongName + " but the stranger could not pay " + cost + " gold - it is in " + p.Name + "'s goods, NOT given.");
                return "(" + p.Name + " made " + potion.LongName + ", but you cannot pay the " + cost + " gold - it waits in " + (p.Gender == "Female" ? "her" : "his") + " goods.)";
            }
            pe.GoldPieces -= cost;
            p.Gold += cost;
            pe.Items.AddItem(potion);
            NpcOwnWordKeep.Gave(p, potion.LongName + " potion salve remedy");
            NpcDailyCap.Spend("potion|" + p.Key, 1);
            NpcProfileStore.AddMemory(p, "I made the stranger a healing potion and gave it to them" + (owed ? " for the herbs they brought" + (cost > 0 ? " and " + cost + " gold." : ".") : cost > 0 ? " for " + cost + " gold." : "."));
            NpcProfileStore.AddChat(p, "Game note", p.Name + " really gave the stranger " + potion.LongName + ".");
            return "(" + p.Name + " gives you " + potion.LongName + (cost > 0 ? " for " + cost + " gold" : "") + ".)";
        }

        static bool CanGive(NpcProfile p)
        {
            return Count(p) < PotionsPerDay;
        }

        static int Count(NpcProfile p)
        {
            return NpcDailyCap.Spent("potion|" + p.Key);
        }

        static int Cost(NpcProfile p)
        {
            return p.Disposition >= 50 ? 0 : 10 + GameManager.Instance.PlayerEntity.Level * 2;
        }

        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Potion()
        {
            DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectBroker broker = GameManager.Instance.EntityEffectBroker;
            if (healKey == 0 && broker != null)
                foreach (int k in broker.GetPotionRecipeKeys())
                {
                    var effect = broker.GetPotionRecipeEffect(broker.GetPotionRecipe(k));
                    if (effect != null && effect.Key == DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.HealHealth.EffectKey)
                    {
                        healKey = k;
                        break;
                    }
                }
            return healKey == 0 ? null : DaggerfallWorkshop.Game.Items.ItemBuilder.CreatePotion(healKey);
        }
    }
}
