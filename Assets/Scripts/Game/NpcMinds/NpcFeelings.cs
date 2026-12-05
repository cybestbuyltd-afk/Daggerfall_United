// NPC Minds - feelings that last: joy, anger, fear, sadness and jealousy (0..100) rise with what happens
// and fade day by day. Long, deep sadness becomes depression; a lover who hears the player romanced
// someone else grows jealous and acts on it - a scene, a fight with the rival (the watch steps in), or worse.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcFeelings
    {
        const int DeepSadness = 60, CrisisSadness = 75, CrisisDays = 5, ConfrontJealousy = 40, AttackJealousy = 70, WorseJealousy = 90;
        const int SameTownHearPercent = 60, OtherTownHearPercent = 25, SlapMinAnger = 40;

        static readonly string[] HotWords = { "gruff", "proud", "impatient", "sarcastic", "boastful", "hot", "fierce", "jealous", "greedy" };

        /// <summary>Adds feeling changes (negative values soothe). The biggest rise becomes the reason.</summary>
        public static void Feel(NpcProfile p, int joy, int anger, int fear, int sadness, int jealousy, string why)
        {
            Catch(p);
            p.Joy = Mathf.Clamp(p.Joy + joy, 0, 100);
            p.Anger = Mathf.Clamp(p.Anger + anger, 0, 100);
            p.Fear = Mathf.Clamp(p.Fear + fear, 0, 100);
            p.Sadness = Mathf.Clamp(p.Sadness + sadness, 0, 100);
            p.Jealousy = Mathf.Clamp(p.Jealousy + jealousy, 0, 100);
            // Reason: real comfort lifts sadness and softens anger a little.
            if (joy > 0)
            {
                p.Sadness = Mathf.Max(0, p.Sadness - joy / 2);
                p.Anger = Mathf.Max(0, p.Anger - joy / 3);
            }
            int rise = Mathf.Max(Mathf.Max(joy, anger), Mathf.Max(Mathf.Max(fear, sadness), jealousy));
            if (rise >= 8 && !string.IsNullOrEmpty(why))
                p.FeelingWhy = NpcProfileStore.Clip(why, 100);
            // Reason: an NPC acts on their fear or rage with its own cause - being elected once relabelled an old fear.
            if (fear >= 8 && !string.IsNullOrEmpty(why))
                p.FearWhy = NpcProfileStore.Clip(why, 100);
            if (anger >= 8 && !string.IsNullOrEmpty(why))
                p.AngerWhy = NpcProfileStore.Clip(why, 100);
            if (sadness >= 8 && !string.IsNullOrEmpty(why))
                p.SadWhy = NpcProfileStore.Clip(why, 100);   // Reason: item 4 - a sorrow is spoken of with its own cause.
        }

        /// <summary>Feelings from a reply, plus the plain human reaction to threats and insults.</summary>
        public static void ApplyReply(NpcProfile p, NpcReply r)
        {
            Feel(p, r.Joy, r.Anger, r.Fear, r.Sadness, r.Jealousy, r.FeelWhy);
            if (r.Hostility >= 3)
            {
                if (NpcThreats.IsBrave(p)) Feel(p, 0, 40, 15, 0, 0, "the stranger threatened my life");
                else Feel(p, 0, 10, 45, 5, 0, "the stranger threatened my life");
            }
            else if (r.Hostility == 2)
            {
                Feel(p, 0, 20, 0, 8, 0, "the stranger insulted me vilely");
            }
            else if (r.Hostility == 1)
            {
                Feel(p, 0, 12, 0, 0, 0, "the stranger was rude");
            }
            SyncMoodWord(p);
        }

        /// <summary>T3.02: short Mood label from the strongest feeling, never from AI mood text.</summary>
        public static void SyncMoodWord(NpcProfile p)
        {
            if (p == null)
                return;
            Catch(p);
            int best = p.Joy; string word = "calm";
            if (p.Anger > best) { best = p.Anger; word = p.Anger >= 70 ? "furious" : "angry"; }
            if (p.Fear > best) { best = p.Fear; word = p.Fear >= 70 ? "terrified" : "afraid"; }
            if (p.Sadness > best) { best = p.Sadness; word = p.Sadness >= 70 ? "heartbroken" : "sad"; }
            if (p.Jealousy > best) { best = p.Jealousy; word = p.Jealousy >= 70 ? "jealous" : "wary"; }
            if (best < 25)
                word = p.Joy >= 15 ? "content" : "calm";
            else if (word == "calm" && p.Joy >= 25)
                word = p.Joy >= 70 ? "joyful" : "happy";
            p.Mood = word;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Catch(p);
            var parts = new List<string>();
            Add(parts, p.Joy, "happy", "joyful", "overjoyed");
            Add(parts, p.Anger, "irritated", "angry", "furious");
            Add(parts, p.Fear, "uneasy", "afraid", "terrified");
            Add(parts, p.Sadness, "a little low", "sad", "heartbroken");
            Add(parts, p.Jealousy, "a bit jealous", "jealous", "consumed by jealousy");
            if (parts.Count == 0)
                sb.Append("Your feelings right now: calm and steady.\n");
            else
                sb.Append("Your feelings right now: ").Append(string.Join(", ", parts.ToArray()))
                  .Append(string.IsNullOrEmpty(p.FeelingWhy) ? "" : " - because " + p.FeelingWhy)
                  .Append(p.Fear >= 30 && !string.IsNullOrEmpty(p.FearWhy) && p.FearWhy != p.FeelingWhy ? "; afraid because " + p.FearWhy : "")
                  .Append(p.Anger >= 30 && !string.IsNullOrEmpty(p.AngerWhy) && p.AngerWhy != p.FeelingWhy ? "; angry because " + p.AngerWhy : "")
                  .Append(". They show in every word you say.\n");
            if (p.SadDays >= 3)
                sb.Append("You have been deeply low for ").Append(p.SadDays).Append(" days: you sleep badly, eat little and see little point in things. ")
                  .Append("You hide it from most people, but you might open up to someone who is truly kind.\n");
            if (p.Jealousy >= ConfrontJealousy && !string.IsNullOrEmpty(p.JealousOf))
                sb.Append("You heard the player has been romancing ").Append(p.JealousOf).Append(". It burns in you; you want the truth from them.\n");
        }

        public static void Rules(StringBuilder sb, NpcProfile p)
        {
            sb.Append("feelings: how this moment changes YOUR feelings, each -30..30 (joy, anger, fear, sadness, jealousy) and why in a few words. ")
              .Append("Be human: kindness and gifts cheer you, insults anger you, threats frighten you, betrayal and loss sadden you, ")
              .Append("and the one you love flirting with someone else makes you jealous. Comfort from someone you trust eases sadness.\n");
            if (!p.Protected && p.Occupation != "child")
                sb.Append("You may use action \"slap\" (slap the player across the face) only when you are furious or deeply hurt by them, ")
                  .Append("e.g. a lover's betrayal or a vile insult.\n");
        }

        /// <summary>A slap: a few points of damage and a lasting memory. Returns the line for the player.</summary>
        public static string Slap(NpcProfile p, NpcReply r)
        {
            if (p.Protected || p.Occupation == "child" || (p.Anger < SlapMinAnger && p.Jealousy < SlapMinAnger && r.Hostility < 2))
                return "";
            // Reason: a slap stings but never kills - it leaves at least 1 health.
            var pe = GameManager.Instance.PlayerEntity;
            pe.DecreaseHealth(Mathf.Min(UnityEngine.Random.Range(1, 4), pe.CurrentHealth - 1));
            NpcProfileStore.AddMemory(p, "I slapped the stranger across the face.");
            p.Anger = Mathf.Max(0, p.Anger - 15);
            return "(" + p.Name + " slaps you hard across the face.)";
        }

        /// <summary>Someone close died: grief for their spouse, family, friends and sweetheart.</summary>
        public static void Mourn(NpcProfile dead, List<NpcProfile> folk)
        {
            foreach (NpcProfile o in folk)
            {
                if (o == dead || o.Status == "dead")
                    continue;
                // Reason: F-tell-close — mourn all kin/sweet/friend rows, not RelationTo first.
                if (o.Name == dead.Spouse || NpcFamily.IsKin(o, dead))
                    Feel(o, 0, 10, 0, 70, 0, dead.Name + " died");
                else if (NpcClose.Sweet(o, dead))
                    Feel(o, 0, 10, 0, 65, 0, dead.Name + " died");
                else if (NpcClose.Friend(o, dead))
                    Feel(o, 0, 5, 0, 35, 0, dead.Name + " died");
            }
        }

        /// <summary>The player romanced someone: every other sweetheart or partner may hear of it.</summary>
        public static void OnRomance(NpcProfile with, NpcReply r)
        {
            bool serious = r.Romance != "flirt";
            WorldState w = NpcWorldStore.World;
            var rng = new System.Random(NpcProfileStore.CurrentMinute() + with.Key.GetHashCode());
            foreach (NpcProfile lover in NpcProfileStore.AllBonded())
            {
                if (lover == with || lover.Status == "dead")
                    continue;
                bool watching = w.OutingKey == lover.Key;
                int chance = watching ? 100 : lover.Town == with.Town ? SameTownHearPercent : OtherTownHearPercent;
                if (serious) chance += 30;
                if (rng.Next(100) >= chance)
                    continue;
                lover.JealousOf = with.Name;
                lover.Disposition = Mathf.Clamp(lover.Disposition - (serious ? 20 : 8), -100, 100);
                Feel(lover, 0, serious ? 30 : 15, 0, serious ? 25 : 10, serious ? 60 : 35, "the stranger romanced " + with.Name);
                NpcProfileStore.AddMemory(lover, (watching ? "I saw with my own eyes " : "I heard ") + "the stranger " +
                                          (serious ? "court " : "flirt with ") + with.Name + ". How could they?");
                NpcProfileStore.AddMemory(with, lover.Name + " is with the stranger too - I may have made an enemy.");
                if (watching)
                {
                    NpcHud.Say(lover.Name + " saw that. " + Cap(NpcRomance.Her(lover)) + " eyes fill with tears and fury.", 6f);
                    NpcPartnerBody.EndOuting(lover, lover.Name + " storms off home without a word.");
                }
            }
        }

        /// <summary>One day passes in the town: feelings fade, depression deepens or lifts, jealousy turns into action.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            foreach (NpcProfile p in folk)
            {
                if (p.Status == "dead" || p.LastFeelDay >= day)
                    continue;
                Step(p, t, folk, day, rng);
            }
        }

        /// <summary>Lovers far from the player still live their feelings (their town is not being simulated).</summary>
        public static void DailyBonded(int day)
        {
            foreach (NpcProfile p in NpcProfileStore.AllBonded())
            {
                if (p.Status == "dead" || p.LastFeelDay >= day)
                    continue;
                TownState t = NpcWorldStore.Town(p.Region, p.Town);
                Step(p, t, NpcProfileStore.AllInTown(p.Region, p.Town), day, new System.Random(day * 131 + p.Key.GetHashCode()));
            }
        }

        static void Step(NpcProfile p, TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (p.LastFeelDay < 0)
                p.LastFeelDay = day - 1;
            Fade(p, 1);
            p.LastFeelDay = day;
            p.SadDays = p.Sadness >= DeepSadness ? p.SadDays + 1 : 0;
            if (!SocietySim.CanAct(p) || p.Protected)
                return;
            if (p.Jealousy >= ConfrontJealousy && !string.IsNullOrEmpty(p.JealousOf))
                ActOnJealousy(p, t, folk, rng);
            else if (p.SadDays >= CrisisDays && p.Sadness >= CrisisSadness && rng.Next(100) < 12)
                Crisis(p, t, folk);
        }

        static void ActOnJealousy(NpcProfile p, TownState t, List<NpcProfile> folk, System.Random rng)
        {
            NpcProfile rival = folk.Find(o => o.Name == p.JealousOf && o.Status == "home");
            bool hot = IsHotHeaded(p);
            if (rival == null)
            {
                // Reason: the rival lives elsewhere; the hurt turns inward instead.
                Feel(p, 0, 0, 0, 15, -20, "the stranger betrayed me");
                return;
            }
            NpcMindsSettings s = NpcMindsConfig.Settings;
            string text;
            if (hot && p.Jealousy >= WorseJealousy && p.Anger >= 80 && s.AllowDeaths && !rival.Protected && rng.Next(100) < 15)
            {
                rival.Status = "dead";
                rival.StatusUntilDay = -1;
                Jail(p, 30);
                text = p.Name + " killed " + rival.Name + " in a jealous rage over the stranger, and was dragged off by the watch to await trial.";
                SocietySim.TellFamily(rival, folk, p.Name + " murdered my dear " + rival.Name + " out of jealousy.");
                Mourn(rival, folk);
                Feel(p, 0, -40, 30, 50, -60, "I killed " + rival.Name);
            }
            else if (p.Jealousy >= AttackJealousy && (hot || p.Anger >= 60) && !rival.Protected)
            {
                rival.Status = "injured";
                rival.StatusUntilDay = NpcProfileStore.CurrentDay() + 3;
                Jail(p, 3 + rng.Next(3));
                text = p.Name + " attacked " + rival.Name + " in the street over the stranger. The watch dragged " + NpcRomance.Them(p) + " off to jail.";
                // Reason: F-jealous-ties — street attack deepens TiesRich enmity, not labels alone.
                MarkJealousAttack(rival, p);
                NpcProfileStore.AddMemory(rival, p.Name + " beat me in the street because of the stranger.");
                Feel(rival, 0, 30, 40, 20, 0, p.Name + " attacked me");
                Feel(p, 0, -30, 10, 20, -40, "I lost control and attacked " + rival.Name);
            }
            else if (hot || rng.Next(2) == 0)
            {
                text = p.Name + " confronted " + rival.Name + " in the street and screamed at " + NpcRomance.Them(rival) + " to keep away from the stranger.";
                // Reason: F-jealous-ties — shouting match cools affinity and raises fear.
                MarkJealousRival(rival, p);
                NpcProfileStore.AddMemory(rival, p.Name + " shouted at me in front of everyone because of the stranger.");
                Feel(p, 0, -15, 0, 5, -25, "I confronted " + rival.Name);
            }
            else
            {
                Feel(p, 0, 0, 0, 20, -15, "the stranger broke my heart");
                return;
            }
            p.JealousOf = p.Jealousy >= ConfrontJealousy ? p.JealousOf : "";
            NpcProfileStore.AddMemory(p, text);
            NpcWorldStore.AddEvent(t, text);
            NpcScenes.Happened(t, text.Contains(" confronted ") ? NpcScenes.Jealous : NpcScenes.Attack, p, rival, text);
            NpcWorldStore.AddNews(p.Region, p.Town, text);
            NpcWorldStore.AddGossip(t, "Everyone blames the stranger: " + text, -3);
            Tell("Word reaches you from " + p.Town + ": " + text);
        }

        /// <summary>Deep, lasting despair ends in a crisis. Reason: it is always survived (the healers find them) so the player can help.</summary>
        static void Crisis(NpcProfile p, TownState t, List<NpcProfile> folk)
        {
            p.Status = "injured";
            p.StatusUntilDay = NpcProfileStore.CurrentDay() + 4;
            p.SadDays = 0;
            string text = p.Name + " was found badly hurt after trying to end " + NpcRomance.Her(p) + " own life. The temple healers saved " + NpcRomance.Them(p) + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcProfileStore.AddMemory(p, "I could not bear it any longer and tried to end it. The healers brought me back.");
            SocietySim.TellFamily(p, folk, "I nearly lost " + p.Name + ". I should have seen how low they were.");
            if (NpcRomance.IsBonded(p))
            {
                NpcNotes.Add("Someone needs you", p.Name + ", " + p.Town, text + " " + Cap(NpcRomance.Her(p)) + " needs you.");
                Tell("Terrible news from " + p.Town + ": " + text);
            }
        }

        /// <summary>F-jealous-ties: jealous street attack marks enemy and deepens TiesRich both ways.</summary>
        public static void MarkJealousAttack(NpcProfile victim, NpcProfile attacker)
        {
            if (victim == null || attacker == null) return;
            NpcProfileStore.SetRelation(victim, "enemy", attacker.Name);
            NpcProfileStore.SetRelation(attacker, "enemy", victim.Name);
            NpcTiesRich.Shift(victim, attacker, -12, -15, -5, 22, 0, 0, "jealous attack");
            NpcTiesRich.Shift(attacker, victim, -5, -8, 0, 8, 0, 0, "I attacked them in jealousy");
        }

        /// <summary>F-jealous-ties: jealous shout marks rival and cools TiesRich both ways.</summary>
        public static void MarkJealousRival(NpcProfile target, NpcProfile jealous)
        {
            if (target == null || jealous == null) return;
            NpcProfileStore.SetRelation(target, "rival", jealous.Name);
            NpcProfileStore.SetRelation(jealous, "rival", target.Name);
            NpcTiesRich.Shift(target, jealous, -8, -6, 0, 10, 0, 0, "jealous confrontation");
            NpcTiesRich.Shift(jealous, target, -6, -4, 0, 5, 0, 0, "I confronted them in jealousy");
        }

        static void Jail(NpcProfile p, int days)
        {
            NpcPartnerBody.EndOuting(p, null);
            p.Status = "jailed";
            p.StatusUntilDay = NpcProfileStore.CurrentDay() + days;
        }

        static void Tell(string text)
        {
            if (GameManager.Instance.StateManager.CurrentState == StateManager.StateTypes.Game)
                NpcHud.Say(text, 8f);
        }

        /// <summary>Feelings fade with every day that passed since they were last looked at.</summary>
        static void Catch(NpcProfile p)
        {
            int today = NpcProfileStore.CurrentDay();
            if (p.LastFeelDay < 0)
            {
                p.LastFeelDay = today;
                return;
            }
            // Reason: town simulation steps days itself (with actions); here only fade days nobody simulated, at most a week.
            int days = Mathf.Min(7, today - p.LastFeelDay - 1);
            if (days > 0)
            {
                Fade(p, days);
                p.LastFeelDay = today - 1;
            }
        }

        static void Fade(NpcProfile p, int days)
        {
            p.Joy = Mathf.Max(0, p.Joy - 10 * days);
            p.Anger = Mathf.Max(0, p.Anger - 10 * days);
            p.Fear = Mathf.Max(0, p.Fear - 15 * days);
            p.Jealousy = Mathf.Max(0, p.Jealousy - 6 * days);
            // Reason: sadness lingers far longer than anger, more so once it has become depression.
            p.Sadness = Mathf.Max(0, p.Sadness - (p.SadDays >= 3 ? 2 : 5) * days);
            if (p.Jealousy < 15)
                p.JealousOf = "";
        }

        public static bool IsHotHeaded(NpcProfile p)
        {
            if (p == null)
                return false;
            string t = (p.Personality ?? "").ToLowerInvariant();
            foreach (string w in HotWords)
                if (t.Contains(w))
                    return true;
            // Reason: T3.06 - short patience / bold+reckless life traits also count as hot-headed.
            LifeState life = NpcSimStore.Life(p);
            if (life != null && (life.Patience <= 35 || (life.Courage >= 70 && life.Caution <= 40)))
                return true;
            return NpcThreats.IsBrave(p) && p.Skill >= 40;
        }

        static void Add(List<string> parts, int v, string low, string mid, string high)
        {
            if (v >= 70) parts.Add(high + " (" + v + ")");
            else if (v >= 35) parts.Add(mid + " (" + v + ")");
            else if (v >= 15) parts.Add(low + " (" + v + ")");
        }

        static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
