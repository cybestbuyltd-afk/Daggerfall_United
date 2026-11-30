// NPC Minds - townsfolk talk to each other in the street: two walkers near the player stop, face each
// other and chat about real town gossip, news, the weather or a holiday, and the player overhears it.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcStreetChatter
    {
        const float MinGap = 60f, AiGap = 180f, LineSeconds = 3.2f, PairDistance = 7f, NearPlayer = 22f, MinPlayerDistance = 3f;

        static MobilePersonNPC a, b;
        static readonly List<string> lines = new List<string>();
        static float nextTry, nextLine, lastAi = -1000f;
        static bool waiting;

        public static void Tick()
        {
            if (a != null || waiting)
            {
                Talk();
                return;
            }
            if (Time.realtimeSinceStartup < nextTry)
                return;
            nextTry = Time.realtimeSinceStartup + MinGap + UnityEngine.Random.Range(0f, 40f);
            TryStart();
        }

        public static void Reset()
        {
            Release();
            waiting = false;
            lines.Clear();
        }

        static void TryStart()
        {
            GameManager gm = GameManager.Instance;
            if (!NpcMindsConfig.Settings.StreetChatter || NpcSession.Current != null || NpcReactions.Pending)
                return;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerEnterExit.IsPlayerInside || gm.AreEnemiesNearby())
                return;
            List<MobilePersonNPC> near = Walkers();
            for (int i = 0; i < near.Count; i++)
                for (int j = i + 1; j < near.Count; j++)
                    if (Vector3.Distance(near[i].transform.position, near[j].transform.position) <= PairDistance)
                    {
                        Begin(near[i], near[j]);
                        return;
                    }
        }

        static void Begin(MobilePersonNPC first, MobilePersonNPC second)
        {
            a = first;
            b = second;
            Hold(a, b);
            Hold(b, a);
            lines.Clear();
            TownState town = NpcWorldStore.Town(GameManager.Instance.PlayerGPS.CurrentRegionName, GameManager.Instance.PlayerGPS.CurrentLocation.Name);
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (s.AiEnabled && NpcMindsConfig.HasKey && NpcMindsMod.Instance != null && Time.realtimeSinceStartup - lastAi > AiGap)
            {
                lastAi = Time.realtimeSinceStartup;
                waiting = true;
                var messages = new List<string[]>
                {
                    new[] { "system", Prompt(town) },
                    new[] { "user", "(They talk now.)" },
                };
                NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                    text => { waiting = false; Parse(text, town); if (lines.Count == 0) Offline(town); nextLine = 0f; LinkChat(town); },
                    err => { waiting = false; Offline(town); nextLine = 0f; LinkChat(town); }));
                return;
            }
            Offline(town);
            nextLine = 0f;
            LinkChat(town);
        }

        /// <summary>OT-F1 - street overhear uses the same conversation record (participants/topic/turns).</summary>
        static void LinkChat(TownState town)
        {
            if (town == null || a == null || b == null)
                return;
            NpcProfile pa = NpcProfileStore.FindByKey(NpcTarget.FromMobile(a).Key);
            NpcProfile pb = NpcProfileStore.FindByKey(NpcTarget.FromMobile(b).Key);
            if (pa == null || pb == null)
                return;
            TownSim tsChat = NpcSimStore.Town(town.Region, town.Town);
            string topic = lines.Count > 0 ? lines[0] : "street talk";
            int colon = topic.IndexOf(':');
            if (colon >= 0) topic = topic.Substring(colon + 1).Trim();
            NpcConverse.RegisterVisible(tsChat, pa, pb, topic);
        }

        static void Talk()
        {
            if (waiting)
                return;
            bool gone = a == null || b == null || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy;
            if (gone || NpcSession.Current != null || GameManager.Instance.PlayerEnterExit.IsPlayerInside)
            {
                Release();
                return;
            }
            Hold(a, b);
            Hold(b, a);
            // Reason: a spoken line can outlast LineSeconds; the reply waits until the voice has finished
            if (Time.realtimeSinceStartup < nextLine || NpcVoice.Speaking)
                return;
            if (lines.Count == 0)
            {
                Release();
                return;
            }
            float d = Vector3.Distance(GameManager.Instance.PlayerObject.transform.position, a.transform.position);
            if (d <= NearPlayer)
            {
                NpcHud.Say(lines[0], LineSeconds);
                SpeakLine(lines[0]);
            }
            lines.RemoveAt(0);
            nextLine = Time.realtimeSinceStartup + LineSeconds;
        }

        /// <summary>Voices a "Name: words" line from whichever of the two said it.</summary>
        static void SpeakLine(string line)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
                return;
            string name = line.Substring(0, colon).Trim();
            MobilePersonNPC speaker = name == Name(b) && name != Name(a) ? b : a;
            string key = NpcTarget.FromMobile(speaker).Key;
            NpcVoice.Chatter(speaker, key, line.Substring(colon + 1));
        }

        static void Hold(MobilePersonNPC npc, MobilePersonNPC other)
        {
            if (npc == null || npc.Motor == null)
                return;
            npc.Motor.enabled = false;
            if (npc.Asset != null)
                npc.Asset.IsIdle = true;
            Vector3 to = other != null ? other.transform.position - npc.transform.position : Vector3.zero;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                npc.transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        static void Release()
        {
            if (a != null && a.Motor != null) a.Motor.enabled = true;
            if (b != null && b.Motor != null) b.Motor.enabled = true;
            a = b = null;
        }

        /// <summary>Visible walkers near the player (not guards, not anyone NPC Minds is already moving).</summary>
        static List<MobilePersonNPC> Walkers()
        {
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            var list = new List<MobilePersonNPC>();
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || NpcPartnerBody.IsBody(npc) || !go.activeInHierarchy || npc.Motor == null || !npc.Motor.enabled || npc.Motor.MoveCount == 0)
                    continue;
                float d = Vector3.Distance(player, go.transform.position);
                if (d >= MinPlayerDistance && d <= NearPlayer)
                    list.Add(npc);
            }
            return list;
        }

        static string Prompt(TownState town)
        {
            var sb = new StringBuilder();
            sb.Append("Two townsfolk of ").Append(town.Town).Append(", ").Append(town.Region)
              .Append(" (The Elder Scrolls II: Daggerfall, 3E 405) stop in the street for a quick chat: ")
              .Append(Who(a)).Append(" and ").Append(Who(b)).Append(". A stranger (the player) is walking by and may overhear.\n");
            sb.Append(GameKnowledge.Moment()).Append(' ').Append(NpcLife.HolidayLine()).Append('\n');
            sb.Append("Things people in town are talking about:\n");
            foreach (string l in Topics(town))
                sb.Append("- ").Append(l).Append('\n');
            sb.Append("Write 2 to 4 short, natural lines of their talk (medieval fantasy tone, no modern words), alternating speakers. ")
              .Append("They may gossip about the stranger or about townsfolk, complain, joke or worry. ")
              .Append("Tell as fact only the talk listed above; invent no event, person, place or trouble. ")
              .Append("Reply ONLY as JSON: {\"lines\":[\"Name: words\",\"Name: words\"]}");
            return sb.ToString();
        }

        static string Who(MobilePersonNPC npc)
        {
            string name = string.IsNullOrEmpty(npc.NameNPC) ? "a townsperson" : npc.NameNPC;
            NpcTarget t = NpcTarget.FromMobile(npc);
            NpcProfile p = NpcProfileStore.FindByKey(t.Key) ?? NpcProfileStore.FindByKey(t.LegacyKey);
            return name + " (" + npc.Gender.ToString().ToLowerInvariant() + (p != null ? ", " + p.Personality + ", " + p.Occupation : "") + ")";
        }

        static List<string> Topics(TownState town)
        {
            var topics = new List<string>();
            foreach (string g in NpcWorldStore.Last(town.Gossip, 3)) topics.Add(Strip(g));
            foreach (string e in NpcWorldStore.Last(town.Events, 3)) topics.Add(Strip(e));
            foreach (string n in NpcWorldStore.NewsFor(town.Region, town.Town, 2)) topics.Add(Strip(n));
            if (topics.Count == 0)
                topics.Add("the weather, prices at the market and the day's work");
            return topics;
        }

        static void Parse(string text, TownState town)
        {
            lines.Clear();
            // Reason: overheard talk is heard as fact, so in every mode each line keeps only what the town really knows (a nameless townsperson of this town judges it).
            NpcProfile judge = town != null ? new NpcProfile { Region = town.Region, Town = town.Town, Name = "" } : null;
            int start = (text ?? "").IndexOf('{');
            int end = (text ?? "").LastIndexOf('}');
            FullSerializer.fsData data;
            if (start < 0 || end <= start || !FullSerializer.fsJsonParser.Parse(text.Substring(start, end - start + 1), out data).Succeeded || !data.IsDictionary)
                return;
            FullSerializer.fsData list;
            if (!data.AsDictionary.TryGetValue("lines", out list) || !list.IsList)
                return;
            foreach (FullSerializer.fsData l in list.AsList)
            {
                if (!l.IsString || l.AsString.Trim().Length == 0 || lines.Count >= 4)
                    continue;
                string line = l.AsString;
                if (judge != null)
                {
                    int colon = line.IndexOf(':');
                    string words = NpcTruthStrict.Filter(judge, colon >= 0 ? line.Substring(colon + 1).Trim() : line);
                    if (words.Length == 0)
                        continue;
                    line = (colon >= 0 ? line.Substring(0, colon + 1) + " " : "") + words;
                }
                lines.Add(NpcProfileStore.Clip(line, 140));
            }
        }

        static readonly string[] Replies =
        {
            "Gods preserve us.", "I heard the same at the market.", "Pah. Idle gossip.", "Keep your voice down!",
            "That's what I said to my wife.", "Strange times, friend.", "I'll believe it when I see it.",
        };

        static void Offline(TownState town)
        {
            lines.Clear();
            List<string> topics = Topics(town);
            string topic = topics[UnityEngine.Random.Range(0, topics.Count)];
            string holiday = NpcLife.HolidayLine();
            lines.Add(Name(a) + ": " + (holiday.Length > 0 && UnityEngine.Random.value < 0.5f ? "A fine holiday, isn't it?" : "Did you hear? " + topic));
            lines.Add(Name(b) + ": " + Replies[UnityEngine.Random.Range(0, Replies.Length)]);
        }

        static string Name(MobilePersonNPC npc)
        {
            return npc == null || string.IsNullOrEmpty(npc.NameNPC) ? "Someone" : npc.NameNPC;
        }

        static string Strip(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace(s ?? "", @"^Day \d+: ", "");
        }
    }
}
