// NPC Minds - daily bonds: feed, sell, gift, lend, argue, brawl, bully, tale (one bond/day).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBonds
    {
        const int HungryAt = 70, Meeting = 4, LendAmount = 20, PartyBonus = 15;
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            // Reason: F-bonds-remote - remotes are Status=moved; CanAct left Feed/Meet at zero forever.
            var live = folk.FindAll(p => p != null && p.Status != "dead" && p.Status != "exiled" &&
                p.Occupation != "child" && p.Key != NpcWorldStore.World.CompanionKey);
            if (live.Count < 2)
                return;
            // Reason: T5.03 - peer loans try to repay on due day before new bonds of the day.
            NpcPeerLoan.Day(t, live, day);
            foreach (NpcProfile p in live)
            {
                LifeState l = NpcSimStore.Life(p);
                if (l.Hunger >= HungryAt && l.Food == 0 && Free(l, day))
                    Feed(t, p, l, live, day, rng);
            }
            for (int i = 0; i < Meeting; i++)
            {
                // Reason: F-meet-starter — folk with a warm free partner start meets.
                NpcProfile a = NpcMeetStart.Starter(live, day, rng) ?? live[rng.Next(live.Count)];
                // Reason: F-meet-pick — warm TiesRich partners, not two random townsfolk.
                NpcProfile b = NpcMeetPick.Partner(a, live, rng);
                LifeState la = NpcSimStore.Life(a), lb = b != null ? NpcSimStore.Life(b) : null;
                if (b == null || !Free(la, day) || !Free(lb, day))
                    continue;
                Meet(t, a, la, b, lb, live, day, rng, budget);
            }
        }
        static bool Free(LifeState l, int day)
        {
            return l.LastBondDay != day;
        }
        static bool Close(NpcProfile a, NpcProfile b)
        {
            // Reason: F-close-scan — all friend/sweet rows + kin (not RelationTo first only).
            return NpcClose.Is(a, b);
        }
        static bool Foes(NpcProfile a, NpcProfile b)
        {
            // Reason: F-close-scan — all enemy/rival rows.
            return NpcClose.Foe(a, b);
        }
        /// <summary>Heal: one Feed when hungry and free.</summary>
        public static void HealFeedOnce(TownState t, NpcProfile p, List<NpcProfile> live, int day, System.Random rng)
        {
            if (p == null || live == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.Hunger >= HungryAt && l.Food == 0 && Free(l, day))
                Feed(t, p, l, live, day, rng);
        }
        /// <summary>Kin/friend/neighbour shares a real meal or coin for one.</summary>
        static void Feed(TownState t, NpcProfile p, LifeState l, List<NpcProfile> live, int day, System.Random rng)
        {
            // Reason: F-feed-pick — warm TiesRich helpers (household tip) instead of first-found passes.
            NpcProfile helper = NpcFeedPick.Helper(p, live, day);
            if (helper == null)
                return;
            LifeState lh = NpcSimStore.Life(helper);
            string what;
            if (lh.Food >= 2)
            {
                lh.Food--;
                l.Hunger = Mathf.Max(0, l.Hunger - 45);
                what = "shared a meal with";
            }
            else
            {
                helper.Gold -= 10;
                p.Gold += 10;
                what = "gave coin for food to";
            }
            Done(lh, l, day);
            string text = helper.Name + " " + what + " the hungry " + p.Name + ".";
            NpcWorldStore.Record(t, text);
            // Reason: T3.01 - bond feed memories carry source=bond so later belief/lesson code can weight them.
            NpcMemory.Note(p, helper.Name + " fed me when I had nothing. I will not forget it.", "bond", 85, "", p.Town);
            NpcMemory.Note(helper, "I " + what + " " + p.Name + ", who was going hungry.", "bond", 85, "", helper.Town);
            if (!Close(p, helper))
                NpcProfileStore.SetRelation(p, "friend", helper.Name);
            // Reason: F-bonds-ties-rich — gratitude stronger to helper; TiesRich keeps rich dims.
            NpcTiesRich.Shift(p, helper, 12, 10, 0, 0, 0, 0, "fed me");
            NpcTiesRich.Shift(helper, p, 4, 3, 0, 0, 0, 0, "I fed them");
            NpcTraits.Shape(p, "loyalty", 1, "");
            NpcTraits.Shape(helper, "generosity", 1, "");
            NpcFeelings.Feel(p, 3, 0, 0, 0, 0, helper.Name + " fed me");
            Log("fed", helper, p, what);
        }
        /// <summary>Meet: foes, belief clash, bully, sell, loan, gift, or tale.</summary>
        static void Meet(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, List<NpcProfile> live, int day, System.Random rng, EventBudget budget)
        {
            if (Foes(a, b) || Foes(b, a))
            {
                // Reason: F-brawl-odds — warm lean cools to words; cold lean still fists.
                if (la.Patience < 35 && la.Courage >= 50 && a.Anger >= 30 && NpcBrawlOdds.Would(a, b))
                    Brawl(t, a, la, b, lb, day, rng, budget);
                else
                    Argue(t, a, la, b, lb, day, "old bad blood between them");
                return;
            }
            string belief = Disputed(a, b);
            if (belief != null)
            {
                Argue(t, a, la, b, lb, day, belief);
                return;
            }
            // Reason: F-bully-odds — cold TiesRich only; warm bonds are not shaken down.
            if (la.Empathy < 30 && la.Courage >= 50 && lb.Courage < 40 && b.Gold >= 15 && a.Skill > b.Skill &&
                NpcBullyOdds.Would(a, b))
            {
                Bully(t, a, la, b, lb, live, day, rng, budget);
                return;
            }
            if (Sell(t, a, la, b, lb, day, rng) || Sell(t, b, lb, a, la, day, rng))
                return;
            if (Close(a, b) && b.Gold < 10 && a.Gold >= 80 && la.Generosity >= 50)
            {
                // Reason: F-loan-refuse — TiesRich.RefuseLoan can block; PeerLoan owns transfer+debt.
                NpcPeerLoan.BondMeetLend(t, a, la, b, lb, day, LendAmount);
                return;
            }
            // Reason: F-gift-aff — Generosity alone is not enough; affinity/trust tip giving.
            if (Close(a, b) && la.Generosity >= 60 && a.Goods.Count > 1 &&
                NpcTiesRich.WillGift(a, b) && rng.Next(100) < 40)
            {
                Gift(t, a, la, b, lb, day, rng);
                return;
            }
            Tale(t, a, la, b, lb, day, rng);
            // Reason: OT-B2 - neighbours pass on one known public place per meet (registry facts only).
            TownSim tsMeet = NpcSimStore.Town(t.Region, t.Town);
            NpcCityKnow.Hear(a, b, tsMeet);
            NpcCityKnow.Hear(b, a, tsMeet);
        }
        /// <summary>Belief about the other (or their loved one) that sparks a quarrel.</summary>
        static string Disputed(NpcProfile a, NpcProfile b)
        {
            foreach (string s in a.Beliefs)
            {
                string[] f = s.Split('|');
                if (f.Length < 2)
                    continue;
                // Reason: F-bonds-close — RelationTo first friend/family missed later close rows.
                // Reason: a hope ("can_recover") is no grievance; a claim is a key, not words ("is a can_recover").
                if (f[0] != "can_recover" && BeliefTouches(b, f[1]))
                    return a.Name + " believes " + f[1] + " is " + (f[0].IndexOf('_') >= 0 ? f[0].Replace('_', ' ') : "a " + f[0]);
            }
            return null;
        }

        /// <summary>F-bonds-close: subject is b, their spouse, or any close label on any row.</summary>
        public static bool BeliefTouches(NpcProfile b, string subjectName)
        {
            if (b == null || string.IsNullOrEmpty(subjectName))
                return false;
            if (subjectName == b.Name || b.Spouse == subjectName)
                return true;
            if (NpcClose.SoftBondName(b, subjectName))
                return true;
            NpcProfile subj = NpcProfileStore.FindByName(b.Region, b.Town, subjectName);
            return subj != null && NpcFamily.IsKin(b, subj);
        }
        /// <summary>Town-stirred quarrel (fence, debt) as a real falling-out.</summary>
        public static void Quarrel(TownState t, NpcProfile a, NpcProfile b, int day, string cause)
        {
            Argue(t, a, NpcSimStore.Life(a), b, NpcSimStore.Life(b), day, cause);
        }
        static void Argue(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day, string cause)
        {
            Done(la, lb, day);
            // Reason: a cause that already tells the whole quarrel ("A and B had a fierce argument at the inn over
            // ...") was written twice - once in brackets after "argued in the street", once by itself.
            bool whole = cause.IndexOf(a.Name, System.StringComparison.Ordinal) >= 0 && cause.IndexOf(b.Name, System.StringComparison.Ordinal) >= 0;
            string text = whole ? cause : a.Name + " and " + b.Name + " argued in the street (" + cause + ").";
            NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(a, "I argued with " + b.Name + ": " + cause + ".");
            NpcProfileStore.AddMemory(b, "I argued with " + a.Name + ": " + cause + ".");
            NpcFeelings.Feel(a, 0, 8, 0, 0, 0, "the quarrel with " + b.Name);
            NpcFeelings.Feel(b, 0, 8, 0, 2, 0, "the quarrel with " + a.Name);
            // Reason: T5.01 - the starter of the quarrel cools less toward the other than they cool toward them.
            NpcTiesRich.Shift(a, b, -8, -5, 0, 0, 0, 0, "we argued");
            NpcTiesRich.Shift(b, a, -12, -8, 0, 0, 0, 0, "they started a quarrel");
            if (!Close(a, b))
            {
                NpcProfileStore.SetRelation(a, "rival", b.Name);
                NpcProfileStore.SetRelation(b, "rival", a.Name);
            }
            NpcTraits.Shape(a, "patience", -1, "");
            Log("argued", a, b, cause);
        }
        /// <summary>Street fight: better Skill+rng wins; loser injured a day.</summary>
        static void Brawl(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day, System.Random rng, EventBudget budget)
        {
            Done(la, lb, day);
            bool aWins = a.Skill + NpcSkillFight.Odds(a) + rng.Next(30) >= b.Skill + NpcSkillFight.Odds(b) + rng.Next(30);
            NpcProfile w = aWins ? a : b, l = aWins ? b : a;
            if (!l.Protected)
            {
                l.Status = "injured";
                l.StatusUntilDay = day + 1;
            }
            string text = a.Name + " and " + b.Name + " came to blows. " + w.Name + " won; " + l.Name + " went home bruised.";
            if (budget.Take()) NpcWorldStore.AddEvent(t, text); else NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(w, "I beat " + l.Name + " in a street fight.");
            NpcProfileStore.AddMemory(l, w.Name + " beat me in a street fight. I will not forget the shame.");
            NpcProfileStore.SetRelation(a, "enemy", b.Name);
            NpcProfileStore.SetRelation(b, "enemy", a.Name);
            // Reason: F-brawl-ties — fists change TiesRich, not only enemy labels.
            NpcTiesRich.Shift(w, l, -5, -8, 0, 15, 0, 0, "I beat them");
            NpcTiesRich.Shift(l, w, -15, -12, -5, 25, 0, -5, "they beat me");
            NpcTraits.Shape(w, "courage", 1, "");
            NpcTraits.Shape(l, "caution", 2, "Picking a fight with " + w.Name + " cost me - think before raising fists.");
            NpcFeelings.Feel(l, 0, 15, 5, 5, 0, "the beating " + w.Name + " gave me");
            Log("fought", w, l, "won"); NpcSkillFight.Brawled(w, l);
        }
        /// <summary>F-brawl-ties: street fight for heal.</summary>
        public static void Fight(TownState t, NpcProfile a, NpcProfile b, int day, System.Random rng)
        {
            if (a == null || b == null || t == null) return;
            Brawl(t, a, NpcSimStore.Life(a), b, NpcSimStore.Life(b), day,
                  rng ?? new System.Random(day), new EventBudget(1));
        }
        /// <summary>Shake-down unless a brave Close friend stops it.</summary>
        static void Bully(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, List<NpcProfile> live, int day, System.Random rng, EventBudget budget)
        {
            // Reason: F-guard-pick — warmest Close friend stands up, not first Find.
            NpcProfile guard = NpcGuardPick.Defender(a, b, live, day, rng);
            Done(la, lb, day);
            if (guard != null)
            {
                NpcSimStore.Life(guard).LastBondDay = day;
                string text = a.Name + " tried to shake down " + b.Name + ", but " + guard.Name + " stood up for them and drove " + a.Name + " off.";
                if (budget.Take()) NpcWorldStore.AddEvent(t, text); else NpcWorldStore.Record(t, text);
                NpcProfileStore.AddMemory(b, guard.Name + " defended me from " + a.Name + ". A true friend.");
                NpcProfileStore.AddMemory(guard, "I stood up for " + b.Name + " against " + a.Name + ".");
                NpcProfileStore.AddMemory(a, guard.Name + " shamed me in front of " + b.Name + ".");
                NpcProfileStore.SetRelation(a, "enemy", guard.Name);
                // Reason: F-bully-ties — defence deepens victim↔guard; bully fears/hates the guard.
                NpcTiesRich.Shift(b, guard, 10, 12, 5, 0, 0, 2, "they defended me");
                NpcTiesRich.Shift(guard, b, 4, 5, 2, 0, 0, 1, "I defended them");
                NpcTiesRich.Shift(a, guard, -8, -10, 0, 10, 0, 0, "they shamed me");
                NpcTiesRich.Shift(guard, a, -5, -6, 0, 5, 0, 0, "I drove them off");
                NpcTraits.Shape(guard, "courage", 2, "Standing up for " + b.Name + " was right - bullies back down.");
                NpcTraits.Shape(a, "caution", 2, "");
                Log("defended", guard, a, b.Name); NpcSkillFight.Defended(guard, a, b);
                return;
            }
            if (NpcSkillFight.Faced(t, a, b)) return; int took = Mathf.Min(b.Gold, 5 + rng.Next(11));
            b.Gold -= took;
            a.Gold += took;
            string said = a.Name + " bullied " + b.Name + " out of " + took + " gold.";
            NpcWorldStore.Record(t, said);
            NpcProfileStore.AddMemory(b, a.Name + " bullied me out of " + took + " gold. I am afraid of them.");
            NpcProfileStore.AddMemory(a, "I took " + took + " gold off " + b.Name + ". Easy.");
            NpcProfileStore.SetRelation(b, "enemy", a.Name);
            // Reason: F-bully-ties — shakedown raises fear and cools trust, not labels alone.
            NpcTiesRich.Shift(b, a, -10, -12, -5, 20, 0, 0, "they bullied me");
            NpcTiesRich.Shift(a, b, -3, -5, 0, 5, 0, 0, "I bullied them");
            NpcFeelings.Feel(b, 0, 6, 12, 4, 0, a.Name + " bullied me");
            NpcTraits.Shape(b, "caution", 1, "Keep away from " + a.Name + " - they prey on the weak.");
            NpcTraits.Shape(a, "empathy", -1, "");
            Log("bullied", a, b, took + " gold");
        }
        /// <summary>F-bully-ties: shakedown with no defender (heal).</summary>
        public static void ShakeDown(TownState t, NpcProfile bully, NpcProfile victim, int day, System.Random rng)
        {
            if (t == null || bully == null || victim == null) return;
            var duo = new List<NpcProfile>();
            duo.Add(bully); duo.Add(victim);
            Bully(t, bully, NpcSimStore.Life(bully), victim, NpcSimStore.Life(victim), duo, day,
                  rng ?? new System.Random(day), new EventBudget(1));
        }
        /// <summary>Sale when seller has wanted goods and buyer has coin+trust.</summary>
        static bool Sell(TownState t, NpcProfile s, LifeState ls, NpcProfile b, LifeState lb, int day, System.Random rng)
        {
            if (s.Occupation == b.Occupation)
                return false;
            // Reason: F-sellstock-remote - OT-G2 SellStock (intent) never ran; Bonds moved raw Goods only.
            string[] stock = { "weapon", "armor", "potion", "gem", "plant", "clothing", "book" };
            for (int k = 0; k < stock.Length; k++)
            {
                string why = NpcItemOwn.IntentOf(s, stock[k]);
                if (why != NpcItemOwn.Business && why != NpcItemOwn.Resale)
                    continue;
                if (!Wants(b, stock[k]) || b.Gold < Price(stock[k]) + 20)
                    continue;
                // Reason: F-sell-trust — coin moves only when the buyer trusts the seller.
                if (!NpcTiesRich.WillBuy(b, s))
                    continue;
                int price = Price(stock[k]);
                if (!NpcItemUse.SellStock(s, b, stock[k], price))
                    continue;
                Done(ls, lb, day);
                NpcWorldStore.Record(t, b.Name + " bought " + stock[k] + " from " + s.Name + " for " + price + " gold.");
                NpcTiesRich.Shift(b, s, 3, 4, 0, 0, 0, 0, "bought from them");
                NpcTiesRich.Shift(s, b, 1, 2, 0, 0, 0, 0, "sold to them");
                Log("traded", s, b, stock[k] + " " + price);
                return true;
            }
            for (int i = 0; i < s.Goods.Count; i++)
            {
                string g = NpcGoods.Pin(s.Goods[i]);
                int price = Price(g);
                if (!Wants(b, g) || b.Gold < price + 20)
                    continue;
                if (!NpcTiesRich.WillBuy(b, s))
                    continue;
                s.Goods.RemoveAt(i);
                b.Goods.Add(g);
                b.Gold -= price;
                s.Gold += price;
                Done(ls, lb, day);
                string name = NpcGoods.NameOf(g);
                NpcWorldStore.Record(t, b.Name + " bought " + name + " from " + s.Name + " for " + price + " gold.");
                NpcProfileStore.AddMemory(b, "I bought " + name + " from " + s.Name + " for " + price + " gold.");
                NpcProfileStore.AddMemory(s, "I sold " + name + " to " + b.Name + " for " + price + " gold.");
                NpcTiesRich.Shift(b, s, 3, 4, 0, 0, 0, 0, "bought from them");
                NpcTiesRich.Shift(s, b, 1, 2, 0, 0, 0, 0, "sold to them");
                Log("traded", s, b, name + " " + price);
                return true;
            }
            return false;
        }
        static bool Wants(NpcProfile b, string g)
        {
            string job = b.Occupation ?? "";
            bool fighter = job == "adventurer" || job == "guard" || job == "hunter" || b.Skill >= 45;
            if (g.StartsWith("weapon") || g.StartsWith("armor"))
                return fighter;
            if (g.StartsWith("potion"))
                return fighter || job == "healer" || job == "priest";
            if (g == "loot" || g.StartsWith("item:"))
                return job == "alchemist" || job == "herbalist" || job == "cook" || job == "innkeeper" || job == "merchant" || job == "jeweller" || job == "scholar";
            return false;
        }
        static int Price(string g)
        {
            if (g.StartsWith("weapon") || g.StartsWith("armor")) return 40;
            if (g.StartsWith("potion")) return 25;
            return 12;
        }
        static void Gift(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day, System.Random rng)
        {
            // Reason: F-gift-remote - Bonds moved raw Goods without Gift intent; OT-G2 GiveGift owns the transfer.
            string[] kinds = { "clothing", "plant", "gem", "book", "potion", "weapon" };
            for (int k = 0; k < kinds.Length; k++)
            {
                if (NpcItemOwn.IntentOf(a, kinds[k]) != NpcItemOwn.Gift)
                    continue;
                if (!NpcItemUse.GiveGift(a, b, kinds[k]))
                    continue;
                Done(la, lb, day);
                NpcFeelings.Feel(b, 6, 0, 0, 0, 0, a.Name + "'s gift");
                NpcWorldStore.Record(t, a.Name + " gave " + b.Name + " " + kinds[k] + ".");
                NpcTiesRich.Shift(b, a, 8, 6, 0, 0, 0, 0, "they gave me a gift");
                NpcTiesRich.Shift(a, b, 3, 2, 0, 0, 0, 0, "I gave them a gift");
                Log("gift", a, b, kinds[k]);
                return;
            }
            int i = rng.Next(a.Goods.Count);
            string g = a.Goods[i];
            a.Goods.RemoveAt(i);
            b.Goods.Add(g);
            Done(la, lb, day);
            string name = NpcGoods.NameOf(g);
            NpcProfileStore.AddMemory(b, a.Name + " gave me " + name + " as a gift.");
            NpcProfileStore.AddMemory(a, "I gave " + b.Name + " " + name + ".");
            NpcFeelings.Feel(b, 6, 0, 0, 0, 0, a.Name + "'s gift");
            NpcWorldStore.Record(t, a.Name + " gave " + b.Name + " " + name + ".");
            NpcTiesRich.Shift(b, a, 8, 6, 0, 0, 0, 0, "they gave me a gift");
            NpcTiesRich.Shift(a, b, 3, 2, 0, 0, 0, 0, "I gave them a gift");
            Log("gift", a, b, name);
        }
        /// <summary>Tale: pass a lived event and maybe a lesson; warm friendship.</summary>
        static void Tale(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day, System.Random rng)
        {
            string lesson = la.Lessons.Count > 0 ? la.Lessons[rng.Next(la.Lessons.Count)] : null;
            string story = Story(a, rng);
            if (lesson == null && story == null)
                return;
            Done(la, lb, day);
            if (story != null)
                NpcProfileStore.AddMemory(b, a.Name + " told me: \"" + story + "\"");
            // Reason: F-tale-trust — listener curiosity alone is not enough; teller must trust them.
            if (lesson != null && lb.Curiosity + lb.Sociability >= 70 && NpcTiesRich.WillShareTale(a, b))
            {
                string learned = lesson.Contains("|") ? lesson.Substring(lesson.IndexOf('|') + 1) : lesson;
                NpcSimStore.Lesson(lb, "From " + a.Name + "'s tale: " + learned);
                if (learned.Contains("robbed") || learned.Contains("careful") || learned.Contains("cost me"))
                    NpcTraits.Shape(b, "caution", 1, "");
                if (learned.Contains("brave") || learned.Contains("worked") || learned.Contains("right"))
                    NpcTraits.Shape(b, "courage", 1, "");
            }
            // Reason: know-how by word of mouth weighs half and stays marked heard.
            if (lb.Curiosity + lb.Sociability >= 70 && NpcTiesRich.WillShareTale(a, b))
            {
                string know = NpcKnowHow.Pass(la, lb, rng);
                if (know != null)
                {
                    NpcProfileStore.AddMemory(b, a.Name + " told me " + know + ".");
                    NpcHandover.Dbg("H134", "know-how told", "{\"from\":" + NpcHandover.Q(a.Name) + ",\"to\":" + NpcHandover.Q(b.Name) + ",\"what\":" + NpcHandover.Q(know) + "}");
                }
            }
            if (!Close(a, b) && !Foes(a, b) && la.Sociability + lb.Sociability >= 110)
            {
                NpcProfileStore.SetRelation(a, "friend", b.Name);
                NpcProfileStore.SetRelation(b, "friend", a.Name);
            }
            // Reason: T5.01 - hearing someone's tale warms the listener a little more than the teller.
            NpcTiesRich.Shift(b, a, 2, 3, 0, 0, 0, 0, "they told me their tale");
            NpcTiesRich.Shift(a, b, 1, 1, 0, 0, 0, 0, "I told them a tale");
            Log("told", a, b, lesson ?? story);
        }
        /// <summary>Lived event line suitable as a tale (never invented).</summary>
        static string Story(NpcProfile a, System.Random rng)
        {
            var own = a.Memories.FindAll(m => Lived.IsMatch(m));
            return own.Count == 0 ? null : own[rng.Next(own.Count)];
        }
        // Reason: skip player-talk notes; only lived events are tales.
        static readonly System.Text.RegularExpressions.Regex Lived = new System.Text.RegularExpressions.Regex(
            @"^(My work:|We went|I (left for|barely|beat|found|sold|bought|married|lent|went with|stood up|opened|was robbed|lost|survived|returned|came back|helped|fought|moved))",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static void Done(LifeState a, LifeState b, int day)
        {
            a.LastBondDay = day;
            b.LastBondDay = day;
            NpcSimStore.MarkDirty();
        }
        // ---- Adventuring together ----
        /// <summary>Brave friend may join an adventure (same place/days).</summary>
        public static void Companion(NpcProfile p, List<NpcProfile> folk, int day, System.Random rng)
        {
            System.Predicate<NpcProfile> free = o => o != p && SocietySim.CanAct(o) && !o.Protected && !NpcRomance.IsBonded(o) &&
                                                     string.IsNullOrEmpty(NpcSimStore.Life(o).AdventureWith) && !Foes(o, p) && !Foes(p, o);
            // Reason: F-party-pick — warmest Close/brave first; join chance rises with lean.
            var close = folk.FindAll(o => free(o) && (Close(o, p) || Close(p, o)) && NpcSimStore.Life(o).Courage >= 50);
            var bold = folk.FindAll(o => free(o) && o.Skill >= 35 && NpcSimStore.Life(o).Courage >= 60);
            NpcProfile f = NpcPartyPick.Mate(p, close.Count > 0 ? close : bold, rng);
            bool joins = f != null && rng.Next(100) < NpcPartyPick.Chance(p, f);
            // #region agent log
            NpcHandover.Dbg("H123", "party chance", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"place\":" + NpcHandover.Q(p.AwayPlace) +
                            ",\"candidate\":" + NpcHandover.Q(f != null ? f.Name : "") + ",\"joins\":" + (joins ? "true" : "false") + "}");
            // #endregion
            if (!joins)
                return;
            f.Status = "away";
            f.AwayPlace = p.AwayPlace;
            f.StatusUntilDay = p.StatusUntilDay;
            NpcSimStore.Life(f).AdventureWith = p.Key;
            NpcSimStore.Life(p).AdventureWith = f.Key;
            NpcProfileStore.AddMemory(f, "I went with " + p.Name + " to " + p.AwayPlace + ".");
            NpcProfileStore.AddMemory(p, f.Name + " came with me to " + p.AwayPlace + ".");
            NpcSimStore.MarkDirty();
            Log("party", p, f, p.AwayPlace);
        }
        /// <summary>Party of two on the road.</summary>
        public static int Bonus(NpcProfile p)
        {
            return string.IsNullOrEmpty(NpcSimStore.Life(p).AdventureWith) ? 0 : PartyBonus;
        }
        /// <summary>Return together: shared tale, bond, or grief.</summary>
        public static void Back(NpcProfile p, List<NpcProfile> folk, string place, bool won)
        {
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.AdventureWith))
                return;
            NpcProfile f = folk.Find(o => o.Key == l.AdventureWith);
            l.AdventureWith = "";
            if (f == null)
                return;
            if (p.Status == "dead")
                NpcProfileStore.AddMemory(f, "We went to " + place + " together and " + p.Name + " never came back.");
            else
            {
                NpcProfileStore.AddMemory(p, "We went to " + place + " together, " + f.Name + " and I" + (won ? ", and came back rich." : ", and came back alive."));
                if (f.Status != "dead")
                {
                    NpcProfileStore.SetRelation(p, "friend", f.Name);
                    NpcProfileStore.SetRelation(f, "friend", p.Name);
                    // Reason: F-party-ties — shared adventure deepens TiesRich both ways, not a one-way label.
                    int aff = won ? 12 : 6, trust = won ? 10 : 5;
                    NpcTiesRich.Shift(p, f, aff, trust, 3, 0, 0, 2, "we adventured together");
                    NpcTiesRich.Shift(f, p, aff, trust, 3, 0, 0, 2, "we adventured together");
                    NpcTraits.Shape(p, "loyalty", 2, won ? "With " + f.Name + " at my side " + place + " was conquered." : "");
                }
            }
            NpcSimStore.MarkDirty();
        }
        static void Log(string what, NpcProfile a, NpcProfile b, string detail) { }
    }
}
