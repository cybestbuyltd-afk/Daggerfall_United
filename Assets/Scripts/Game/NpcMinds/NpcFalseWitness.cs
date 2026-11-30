// NPC Minds - lying to the watch. The player's word as a witness counts with the watch, but a lie can come out - and
// only with real evidence: someone the player told of the frame ("accuse him of something he didn't do", "I made it
// up") goes to the watch. An accomplice who gains from it keeps quiet unless they turn on the player; anyone else may
// speak up when the case is heard, or on a later day. Then the accused goes free, the player pays a fine, loses
// standing with the law and the town, and the accused knows who lied about them.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcFalseWitness
    {
        const int LieFine = 50, LegalHit = 10, StandingHit = -8, SpeakNowChance = 60, SpeakLaterChance = 25, KeepDays = 10;
        const int AccompliceTurns = -20;

        static readonly Regex FrameWords = new Regex(
            @"\b(accus\w*|blame\w*|tell\s+the\s+watch)\b[^.?!]{0,60}\bdid(n['\u2019]?t|\s+not)\s+do\b|\bfram(e|ed|ing)\b|\bset\s+(him|her|them)\s+up\b|\bfalse(ly)?\s+accus|" +
            @"\bma(k|d)e\s+(it|that|this|something|a\s+story)\s+up\b|\bmade\s+up\b|\blie\s+about\b|\bi\s+lied\b|" +
            @"\bfake\s+(proof|evidence|story)\b|\bplant\s+(proof|evidence)\b|\bpin\s+(it|the\s+blame)\s+on\b|\bnot\s+really\s+(do|did)\b",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// When the watch hears the case: a witness to the lie who speaks up now. Returns the verdict text, or null when the
        /// lie stays hidden (then the watch decides on the evidence it has).
        /// </summary>
        public static string Check(string region, string town, NpcProfile accused, TownState t)
        {
            NpcProfile knower = Speaker(region, town, accused, SpeakNowChance, NpcProfileStore.CurrentDay());
            return knower != null ? Exposed(region, town, accused, knower, t) : null;
        }

        /// <summary>The watch acted on the player's word: the lie may still come out on a later day.</summary>
        public static void Remember(string region, string town, NpcProfile accused)
        {
            if (Knowers(region, town, accused).Count == 0)
                return;
            List<string> list = NpcWorldStore.World.Framed;
            list.RemoveAll(x => x.StartsWith(region + "|" + town + "|" + accused.Key + "|"));
            list.Add(region + "|" + town + "|" + accused.Key + "|" + NpcProfileStore.CurrentDay());
        }

        /// <summary>Once a day: a witness to the lie may go to the watch after all (an accomplice who fell out with the player).</summary>
        public static void Daily(int today)
        {
            List<string> list = NpcWorldStore.World.Framed;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                string[] parts = list[i].Split('|');
                int day;
                if (parts.Length < 4 || !int.TryParse(parts[parts.Length - 1], out day) || today - day > KeepDays)
                {
                    list.RemoveAt(i);
                    continue;
                }
                string region = parts[0], town = parts[1];
                string key = string.Join("|", parts, 2, parts.Length - 3);
                NpcProfile accused = NpcProfileStore.FindByKey(key);
                if (accused == null || accused.Status == "dead")
                {
                    list.RemoveAt(i);
                    continue;
                }
                NpcProfile knower = Speaker(region, town, accused, SpeakLaterChance, today);
                if (knower == null)
                    continue;
                list.RemoveAt(i);
                string text = Exposed(region, town, accused, knower, NpcWorldStore.Town(region, town));
                NpcHud.Say(text, 8f);
            }
        }

        /// <summary>Someone who heard the player plot the frame and will tell the watch now, or null.</summary>
        static NpcProfile Speaker(string region, string town, NpcProfile accused, int chance, int day)
        {
            foreach (NpcProfile k in Knowers(region, town, accused))
            {
                if (k.Status == "dead" || k.Status == "away" || k.Status == "exiled" || k.Status == "jailed")
                    continue;
                // Reason: whoever gains from the frame keeps quiet - until they turn on the player.
                if (Accomplice(k, accused))
                {
                    if (k.Disposition < AccompliceTurns)
                        return k;
                    continue;
                }
                var rng = new System.Random((k.Key + accused.Key + day).GetHashCode());
                if (rng.Next(100) < chance)
                    return k;
            }
            return null;
        }

        /// <summary>People who heard the player say the accusation is made up, in a talk about the accused.</summary>
        static List<NpcProfile> Knowers(string region, string town, NpcProfile accused)
        {
            var found = new List<NpcProfile>();
            string[] names = accused.Name.ToLowerInvariant().Split(' ');
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (p.Key == accused.Key || p.Chat == null)
                    continue;
                // Reason: the plot and the name must come together - the player's framing line names the accused, or answers
                // the line just before it that does. Words from two unrelated talks never add up to a frame.
                for (int i = 0; i < p.Chat.Count; i++)
                {
                    string line = p.Chat[i];
                    if (!line.StartsWith("Player:") || !FrameWords.IsMatch(line))
                        continue;
                    if (Names(line, names) || (i > 0 && Names(p.Chat[i - 1], names)))
                    {
                        found.Add(p);
                        break;
                    }
                }
            }
            return found;
        }

        static bool Names(string line, string[] names)
        {
            string l = line.ToLowerInvariant();
            foreach (string n in names)
                if (n.Length >= 4 && Regex.IsMatch(l, @"\b" + Regex.Escape(n) + @"\b"))
                    return true;
            return false;
        }

        static bool Accomplice(NpcProfile k, NpcProfile accused)
        {
            foreach (string r in k.Relations)
                if (r.EndsWith(": " + accused.Name) && (r.StartsWith("rival") || r.StartsWith("enemy") || r.StartsWith("foe")))
                    return true;
            foreach (ActivePlan plan in NpcPlan.All)
                if (plan.OwnerKey == k.Key && plan.Goal.Contains(accused.Name.Split(' ')[0]))
                    return true;
            return false;
        }

        /// <summary>The lie comes out: the accused goes free, the player pays.</summary>
        static string Exposed(string region, string town, NpcProfile accused, NpcProfile knower, TownState t)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int fine = Mathf.Min(LieFine, Mathf.Max(0, pe.GoldPieces));
            pe.GoldPieces -= fine;
            NpcWitness.LegalHit(region, LegalHit);

            bool wasJailed = accused.Status == "jailed";
            if (wasJailed)
            {
                accused.Status = "home";
                accused.StatusUntilDay = -1;
            }
            accused.Disposition = Mathf.Clamp(accused.Disposition - 40, -100, 100);
            NpcProfileStore.AddMemory(accused, "The stranger lied to the watch about me. " + knower.Name + " told them the truth. I will not forget it.");
            NpcFeelings.Feel(accused, 0, 60, 0, 10, 0, "the stranger lied to the watch about me");
            NpcProfileStore.SetRelation(accused, "enemy", "the stranger");
            NpcProfileStore.AddMemory(knower, "I told the watch the stranger made up the story about " + accused.Name + ".");

            string text = knower.Name + " told the watch the stranger made up the story about " + accused.Name + ". The watch " +
                          (wasJailed ? "set " + accused.Name + " free" : "dropped the case") + " and fined you " + fine + " gold for lying.";
            if (t != null)
            {
                NpcWorldStore.AddGossip(t, "The stranger lied to the watch about " + accused.Name + " - " + knower.Name + " told the truth.", StandingHit);
                NpcWorldStore.Record(t, text);
            }
            NpcNotes.Add("Watch", accused.Name + ", " + town, text);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            return text;
        }
    }
}
