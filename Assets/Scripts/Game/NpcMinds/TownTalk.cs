// NPC Minds - town talk: what the player claims ("I am a spy, war is coming") becomes something the
// townsfolk really discuss among themselves. Each person weighs it by who said it, their character,
// their opinion of the stranger and what neighbours think: some believe, some doubt, some waver,
// minds can change in a second round the next day, and people act on what they believe.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class TownTalk
    {
        public const string Believe = "believe", Doubt = "doubt", Unsure = "unsure";
        const int MaxTopics = 5, MaxRounds = 2, MaxSpeakers = 5, ForgetAfterDays = 10, NewsBelievers = 3;
        const float CheckInterval = 5f;

        static bool discussing;
        static float nextCheck;

        /// <summary>A load drops replies still on the wire without their callbacks - the round must not stay open.</summary>
        public static void Reset()
        {
            discussing = false;
            nextCheck = 0;
        }

        /// <summary>Stores a new claim by the player and/or this NPC's view on town talk, from an AI reply.</summary>
        public static void Record(NpcProfile p, NpcReply r)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            NpcSession session = NpcSession.Current;
            bool inSession = session != null && session.Profile == p;
            if (!string.IsNullOrEmpty(r.Claim))
            {
                TalkTopic topic = inSession ? Find(town, session.ClaimId) : null;
                if (topic == null)
                {
                    topic = new TalkTopic { Id = ++NpcWorldStore.World.TalkCounter, Source = p.Name, Day = NpcProfileStore.CurrentDay() };
                    town.Talk.Add(topic);
                    while (town.Talk.Count > MaxTopics)
                        town.Talk.RemoveAt(0);
                    if (inSession)
                        session.ClaimId = topic.Id;
                }
                // Reason: within one conversation a claim may grow ("a spy" -> "a spy, war is coming"); keep the latest wording.
                topic.Claim = NpcProfileStore.Clip(Named(r.Claim, p.Name), 140);
                string stance = Stance(r.ClaimStance);
                SetView(topic, p.Name, stance, "");
                NpcProfileStore.AddMemory(p, "The stranger told me: \"" + topic.Claim + "\". " + FirstPerson(stance));
                NpcWorldStore.MarkDirty();
            }
            if (r.TalkId > 0 && !string.IsNullOrEmpty(r.TalkStance))
            {
                TalkTopic topic = Find(town, r.TalkId);
                if (topic != null)
                {
                    string old = ViewOf(topic, p.Name);
                    string stance = Stance(r.TalkStance);
                    SetView(topic, p.Name, stance, NpcProfileStore.Clip(r.TalkWhy, 120));
                    if (old != null && old != stance)
                        NpcProfileStore.AddMemory(p, "I changed my mind about \"" + topic.Claim + "\". " + FirstPerson(stance));
                    NpcWorldStore.MarkDirty();
                }
            }
        }

        /// <summary>
        /// The claim with the listener named instead of "me". Reason: the claim is retold by others, and
        /// "someone wants to kill me" would end up about whoever retells it.
        /// </summary>
        static string Named(string claim, string listener)
        {
            claim = System.Text.RegularExpressions.Regex.Replace(claim, @"\b(?:me|myself)\b", listener, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return System.Text.RegularExpressions.Regex.Replace(claim, @"\bmy\b", listener + "'s", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        /// <summary>Prompt lines: each claim, how the town splits on it, a few voices, and this NPC's own view.</summary>
        public static List<string> Describe(NpcProfile p)
        {
            var lines = new List<string>();
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (town.Talk.Count == 0)
                return lines;
            lines.Add("Talk of the town about things the stranger has claimed (id in brackets):");
            foreach (TalkTopic t in town.Talk)
            {
                int believe = 0, doubt = 0, unsure = 0;
                var voices = new List<string>();
                foreach (string v in t.Views)
                {
                    string[] parts = v.Split('|');
                    if (parts.Length < 3)
                        continue;
                    if (parts[1] == Believe) believe++;
                    else if (parts[1] == Doubt) doubt++;
                    else unsure++;
                    if (parts[0] != p.Name && parts[2].Length > 0 && voices.Count < 3)
                        voices.Add(parts[0] + " (" + parts[1] + "s): " + parts[2]);
                }
                var sb = new StringBuilder();
                sb.Append("- [").Append(t.Id).Append("] ").Append(NpcJournalText.Cap(NpcDays.Spoken(t.Day))).Append(", the stranger told ")
                  .Append(t.Source == p.Name ? "YOU" : t.Source).Append(": \"").Append(t.Claim).Append("\". ")
                  .Append(believe).Append(" believe it, ").Append(doubt).Append(" doubt it, ").Append(unsure).Append(" are unsure.");
                if (voices.Count > 0)
                    sb.Append(" Heard around town: ").Append(string.Join("; ", voices.ToArray())).Append('.');
                string mine = ViewOf(t, p.Name);
                sb.Append(mine == null ? " You have not made up your mind yet." : " So far you " + (mine == Unsure ? "are unsure" : mine + " it") + ".");
                lines.Add(sb.ToString());
            }
            return lines;
        }

        /// <summary>Called every frame in game state: holds the next discussion round in the current town.</summary>
        public static void Tick()
        {
            if (discussing || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckInterval;
            // Reason: people talk it over after the player has gone, not in the middle of a conversation.
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (NpcSession.Current != null || gps == null || !gps.CurrentLocation.Loaded || !NpcMindsConfig.Settings.SocietySim)
                return;
            TownState town = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            int today = NpcProfileStore.CurrentDay();
            if (town.Talk.RemoveAll(t => today - t.Day > ForgetAfterDays) > 0)
                NpcWorldStore.MarkDirty();
            foreach (TalkTopic t in town.Talk)
            {
                if (t.Rounds >= MaxRounds || (t.Rounds > 0 && today <= t.LastRoundDay))
                    continue;
                Discuss(town, t, today);
                return;
            }
        }

        static void Discuss(TownState town, TalkTopic t, int today)
        {
            List<NpcProfile> speakers = Speakers(town, t, today);
            t.Rounds++;
            t.LastRoundDay = today;
            NpcWorldStore.MarkDirty();
            if (speakers.Count < 2)
                return;

            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
            {
                OfflineRound(town, t, speakers, today);
                Finish();
                return;
            }
            discussing = true;
            var messages = new List<string[]>
            {
                new[] { "system", Prompt(town, t, speakers) },
                new[] { "user", "(The townsfolk talk it over now.)" },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text =>
                {
                    discussing = false;
                    if (!ApplyRound(town, t, speakers, text))
                        OfflineRound(town, t, speakers, today);
                    Finish();
                },
                err =>
                {
                    discussing = false;
                    Debug.LogWarning("NPC Minds town talk: " + err);
                    OfflineRound(town, t, speakers, today);
                    Finish();
                }));
        }

        /// <summary>The first to hear it, then people with no view yet, then the rest (in a daily random order).</summary>
        static List<NpcProfile> Speakers(TownState town, TalkTopic t, int today)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(town.Region, town.Town).FindAll(o => SocietySim.CanAct(o));
            var rng = new System.Random(today * 31 + t.Id);
            // Reason: ranks are drawn once; a random value inside the comparer would make Sort inconsistent.
            var rank = new Dictionary<NpcProfile, int>();
            foreach (NpcProfile o in folk)
            {
                if (o.Name == t.Source)
                    rank[o] = t.Rounds == 0 ? 0 : 50;
                else
                    rank[o] = (ViewOf(t, o.Name) == null ? 100 : 200) + rng.Next(50);
            }
            folk.Sort((a, b) => rank[a].CompareTo(rank[b]));
            return folk.GetRange(0, Mathf.Min(MaxSpeakers, folk.Count));
        }

        static string Prompt(TownState town, TalkTopic t, List<NpcProfile> speakers)
        {
            string stranger = GameManager.Instance.PlayerEntity != null ? GameManager.Instance.PlayerEntity.Name : "the stranger";
            var sb = new StringBuilder();
            sb.Append("You write a short, believable conversation among townsfolk of ").Append(town.Town).Append(", ").Append(town.Region)
              .Append(" in the Iliac Bay (The Elder Scrolls II: Daggerfall, 3E 405). Medieval fantasy tone, no modern words.\n");
            sb.Append("They are real people, not robots. Each weighs the claim by who told it, any evidence, their own character, ")
              .Append("their opinion of the stranger and what the others say. Some believe it, some doubt it, some are unsure; ")
              .Append("people can be fooled or stay sceptical, argue, sway each other or change their mind, and they act on what they believe ")
              .Append("(prepare, warn family, hide valuables, stock food, tell the watch, laugh it off).\n");
            sb.Append("The stranger (").Append(stranger).Append(") told ").Append(t.Source).Append(" ").Append(NpcDays.Spoken(t.Day))
              .Append(": \"").Append(t.Claim).Append("\". Town standing of the stranger: ").Append(town.Standing).Append(".\n");
            if (t.Views.Count > 0)
            {
                sb.Append("Views so far:\n");
                foreach (string v in t.Views)
                    sb.Append("- ").Append(v.Replace("|", ": ")).Append('\n');
            }
            sb.Append("People talking now:\n");
            foreach (NpcProfile o in speakers)
            {
                sb.Append("- ").Append(o.Name).Append(", ").Append(string.IsNullOrEmpty(o.Occupation) ? o.Role : o.Occupation)
                  .Append(", ").Append(o.Personality).Append(", mood ").Append(o.Mood).Append(", opinion of the stranger ").Append(o.Disposition);
                if (o.Relations.Count > 0)
                    sb.Append(", relations: ").Append(string.Join("; ", o.Relations.GetRange(0, Mathf.Min(3, o.Relations.Count)).ToArray()));
                sb.Append('\n');
            }
            sb.Append("Reply with ONLY one JSON object, no other text:\n");
            sb.Append("{\"discussion\":[{\"name\":\"exact name from the list\",\"stance\":\"believe|doubt|unsure\",\"line\":\"what they say, one sentence\",")
              .Append("\"action\":\"what they do about it, or empty\"}]}\n");
            sb.Append("Give every person in the list one entry.\n");
            return sb.ToString();
        }

        static bool ApplyRound(TownState town, TalkTopic t, List<NpcProfile> speakers, string text)
        {
            string json = text ?? "";
            int start = json.IndexOf('{');
            int end = json.LastIndexOf('}');
            fsData data;
            if (start < 0 || end <= start || !NpcJsonSafe.Parse(json.Substring(start, end - start + 1), out data) || !data.IsDictionary)
                return false;
            Dictionary<string, fsData> d = data.AsDictionary;
            fsData list;
            if (!d.TryGetValue("discussion", out list) || list == null || !list.IsList)
                return false;

            int applied = 0;
            foreach (fsData entry in list.AsList)
            {
                if (entry == null || !entry.IsDictionary)
                    continue;
                Dictionary<string, fsData> e = entry.AsDictionary;
                NpcProfile who = speakers.Find(o => string.Equals(o.Name, Str(e, "name"), StringComparison.OrdinalIgnoreCase));
                if (who == null)
                    continue;
                Hear(town, t, who, Stance(Str(e, "stance")), NpcProfileStore.Clip(Str(e, "line"), 120), NpcProfileStore.Clip(Str(e, "action"), 120));
                applied++;
            }
            if (applied == 0)
                return false;
            // Reason: the journal holds only what the game counted, never the model's own sentence of "news".
            NpcWorldStore.AddEvent(town, "Folk talked over the stranger's claim \"" + NpcProfileStore.Clip(t.Claim, 70) + "\": " +
                                         Count(t, Believe) + " believe it, " + Count(t, Doubt) + " doubt it.");
            Spread(town, t);
            return true;
        }

        /// <summary>No AI: each person leans by character, opinion of the stranger and what most others think.</summary>
        static void OfflineRound(TownState town, TalkTopic t, List<NpcProfile> speakers, int today)
        {
            var rng = new System.Random(today * 977 + t.Id);
            foreach (NpcProfile o in speakers)
            {
                string old = ViewOf(t, o.Name);
                // Reason: settled people rarely move, but a second round lets some reconsider.
                if (old != null && rng.NextDouble() > 0.3)
                    continue;
                int believe = Count(t, Believe), doubt = Count(t, Doubt);
                double lean = 0.4 + o.Disposition / 250.0 + (believe - doubt) * 0.06 + Gullibility(o.Personality);
                double roll = rng.NextDouble();
                string stance = roll < lean - 0.1 ? Believe : (roll > lean + 0.1 ? Doubt : Unsure);
                string line = stance == Believe ? "If it is true, we had better be ready." :
                              stance == Doubt ? "I would not trust a word that stranger says." : "Who can say? We shall see soon enough.";
                // Reason: F-claim-act - offline believers pick a real deed; empty action left intentions forever undone.
                string action = "";
                if (stance == Believe)
                {
                    string[] acts = { "stock food", "warn family", "hide valuables", "tell the watch", "prepare" };
                    action = acts[rng.Next(acts.Length)];
                }
                else if (stance == Doubt)
                    action = "laugh it off";
                Hear(town, t, o, stance, line, action);
            }
            NpcWorldStore.AddEvent(town, "Folk argued over the stranger's claim \"" + NpcProfileStore.Clip(t.Claim, 60) + "\": " +
                                         Count(t, Believe) + " believe it, " + Count(t, Doubt) + " doubt it.");
            Spread(town, t);
        }

        static void Hear(TownState town, TalkTopic t, NpcProfile o, string stance, string line, string action)
        {
            string old = ViewOf(t, o.Name);
            SetView(t, o.Name, stance, line);
            string memory = "We talked over the stranger's claim \"" + NpcProfileStore.Clip(t.Claim, 70) + "\". " + FirstPerson(stance);
            if (old != null && old != stance)
                memory = "I changed my mind about the stranger's claim \"" + NpcProfileStore.Clip(t.Claim, 70) + "\". " + FirstPerson(stance);
            NpcProfileStore.AddMemory(o, memory);
            // Reason: F-claim-act - believers (and scoffers) really act; memory names only what the sim did.
            if (stance == Believe || stance == Doubt)
            {
                string deed = action ?? "";
                if (deed.Length > 0)
                    deed = System.Text.RegularExpressions.Regex.Replace(deed.TrimEnd('.'), @"^\s*I\s+", "");
                string did = TownTalkAct.Do(o, deed, t.Claim);
                if (did.Length > 0)
                    NpcProfileStore.AddMemory(o, "Because of it I " + did + ".");
                else if (deed.Length > 0)
                    NpcProfileStore.AddMemory(o, "Because of it I meant to (" + deed + "), but could not yet.");
            }
        }

        /// <summary>A claim most people believe travels to other towns of the region as news.</summary>
        static void Spread(TownState town, TalkTopic t)
        {
            if (t.Rounds == MaxRounds && Count(t, Believe) >= NewsBelievers)
                NpcWorldStore.AddNews(town.Region, town.Town, "Folk say a stranger warned them: \"" + NpcProfileStore.Clip(t.Claim, 90) + "\"");
        }

        static double Gullibility(string personality)
        {
            string p = (personality ?? "").ToLowerInvariant();
            if (p.Contains("suspicious") || p.Contains("sarcastic") || p.Contains("gruff") || p.Contains("observant") || p.Contains("stern"))
                return -0.2;
            if (p.Contains("nervous") || p.Contains("gossip") || p.Contains("dreamer") || p.Contains("warm") || p.Contains("jumpy"))
                return 0.15;
            return 0;
        }

        static void Finish()
        {
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        static TalkTopic Find(TownState town, int id)
        {
            return id <= 0 ? null : town.Talk.Find(t => t.Id == id);
        }

        static string ViewOf(TalkTopic t, string name)
        {
            foreach (string v in t.Views)
            {
                string[] parts = v.Split('|');
                if (parts.Length >= 2 && parts[0] == name)
                    return parts[1];
            }
            return null;
        }

        static void SetView(TalkTopic t, string name, string stance, string line)
        {
            string clean = (line ?? "").Replace("|", " ");
            for (int i = 0; i < t.Views.Count; i++)
            {
                if (t.Views[i].StartsWith(name + "|", StringComparison.Ordinal))
                {
                    // Reason: keep what they said before if this update carries no words.
                    if (clean.Length == 0)
                    {
                        string[] parts = t.Views[i].Split('|');
                        clean = parts.Length >= 3 ? parts[2] : "";
                    }
                    t.Views[i] = name + "|" + stance + "|" + clean;
                    return;
                }
            }
            t.Views.Add(name + "|" + stance + "|" + clean);
        }

        static int Count(TalkTopic t, string stance)
        {
            int n = 0;
            foreach (string v in t.Views)
            {
                string[] parts = v.Split('|');
                if (parts.Length >= 2 && parts[1] == stance)
                    n++;
            }
            return n;
        }

        static string Stance(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("believ") || s == "yes" || s == "true")
                return Believe;
            if (s.StartsWith("doubt") || s.StartsWith("disbeliev") || s == "no" || s == "false")
                return Doubt;
            return Unsure;
        }

        static string FirstPerson(string stance)
        {
            if (stance == Believe) return "I believe it.";
            if (stance == Doubt) return "I doubt it.";
            return "I am not sure what to make of it.";
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }
    }
}
