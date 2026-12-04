// NPC Minds - talk overheard indoors (Living World: Denizens).
// The pack fills rooms with its own crowd and lets nameless voices pass rumours: at a tavern table, hushed in
// a temple, a customer in a shop, courtiers in a palace. Its crowd stays out. The idea is kept: inside a
// building the player now and then overhears one of the town's own people who is really standing in that
// room, and what they say is talk the town really has (its gossip, its events, news that reached it).
// Street talk was heard only outdoors before this.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcRoomTalk
    {
        const float Gap = 75f, Seconds = 6f, Reach = 14f;

        static float nextTry;
        static string lastTopic = "";
        // Reason: a room has only a few things to tell; each is heard once per visit, then the room is quiet.
        static readonly List<string> told = new List<string>();
        static int toldIn = -1;

        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextTry)
                return;
            nextTry = Time.realtimeSinceStartup + Gap + UnityEngine.Random.Range(0f, 30f);
            string line = Line(false);
            if (line.Length > 0)
                NpcHud.Say(line, Seconds);
        }

        public static void Reset()
        {
            nextTry = Time.realtimeSinceStartup + 20f;
            lastTopic = "";
            told.Clear();
            toldIn = -1;
        }

        // Reason: a tavern is where talk is loudest and a home where a stranger hears least (the pack's own order).
        static int Chance(DFLocation.BuildingTypes type)
        {
            if (RMBLayout.IsTavern(type)) return 70;
            if (type == DFLocation.BuildingTypes.GuildHall) return 45;
            if (type == DFLocation.BuildingTypes.Palace) return 40;
            if (type == DFLocation.BuildingTypes.Temple) return 30;
            if (RMBLayout.IsResidence(type)) return 20;
            return 40;
        }

        static string Words(DFLocation.BuildingTypes type, string a, string b, string said)
        {
            string to = b.Length > 0 ? " to " + b : "";
            if (RMBLayout.IsTavern(type))
                return (b.Length > 0 ? "At a table nearby, " + a + " tells " + b : a + " says over a mug") + ": \"" + said + "\"";
            if (type == DFLocation.BuildingTypes.Temple)
                return "In a hushed voice, " + a + " says" + to + ": \"" + said + "\"";
            if (type == DFLocation.BuildingTypes.GuildHall)
                return "You catch part of a guildhall talk. " + a + to + ": \"" + said + "\"";
            if (type == DFLocation.BuildingTypes.Palace)
                return a + " speaks under their breath" + to + ": \"" + said + "\"";
            if (RMBLayout.IsResidence(type))
                return a + " says" + to + ": \"" + said + "\"";
            return a + " remarks quietly" + to + ": \"" + said + "\"";
        }

        /// <summary>The line the player overhears now, or empty. "sure" skips the roll (tests).</summary>
        public static string Line(bool sure)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || NpcMindsConfig.Settings == null || !NpcMindsConfig.Settings.StreetChatter || NpcSession.Current != null || NpcReactions.Pending)
                return "";
            PlayerEnterExit pee = gm.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding || pee.Interior == null || !gm.PlayerGPS.CurrentLocation.Loaded || gm.AreEnemiesNearby())
                return "";
            DFLocation.BuildingTypes type = pee.BuildingDiscoveryData.buildingType;
            if (!sure && UnityEngine.Random.Range(0, 100) >= Chance(type))
                return "";
            List<NpcProfile> here = Present(pee);
            if (here.Count == 0)
                return "";
            if (toldIn != pee.BuildingDiscoveryData.buildingKey)
            {
                toldIn = pee.BuildingDiscoveryData.buildingKey;
                told.Clear();
            }
            TownState town = NpcWorldStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            string topic = Topic(town);
            if (topic.Length == 0)
                return "";
            if (!sure)
                told.Add(topic);
            int first = UnityEngine.Random.Range(0, here.Count);
            NpcProfile a = here[first], b = here.Count > 1 ? here[(first + 1 + UnityEngine.Random.Range(0, here.Count - 1)) % here.Count] : null;
            lastTopic = topic;
            return NpcProfileStore.Clip(Words(type, a.Name, b != null ? b.Name : "", "Did you hear? " + topic), 220);
        }

        /// <summary>The town's own grown people who really stand in this room, near enough to be heard.</summary>
        static List<NpcProfile> Present(PlayerEnterExit pee)
        {
            var here = new List<NpcProfile>();
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            foreach (StaticNPC n in pee.Interior.GetComponentsInChildren<StaticNPC>(false))
            {
                if (n == null || n.IsChildNPC || !n.gameObject.activeInHierarchy || Vector3.Distance(player, n.transform.position) > Reach)
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(n));
                if (p == null || string.IsNullOrEmpty(p.Name) || p.Status == "dead" || NpcLifeStage.IsChild(p) || here.Contains(p))
                    continue;
                here.Add(p);
            }
            return here;
        }

        // Real talk only: with nothing to tell, nobody says anything.
        static string Topic(TownState town)
        {
            if (town == null)
                return "";
            var topics = new List<string>();
            foreach (string g in NpcWorldStore.Last(town.Gossip, 3)) topics.Add(Strip(g));
            foreach (string e in NpcWorldStore.Last(town.Events, 3)) topics.Add(Strip(e));
            foreach (string n in NpcWorldStore.NewsFor(town.Region, town.Town, 2)) topics.Add(Strip(n));
            topics.RemoveAll(delegate(string t) { return string.IsNullOrEmpty(t) || t == lastTopic || told.Contains(t); });
            return topics.Count > 0 ? topics[UnityEngine.Random.Range(0, topics.Count)] : "";
        }

        static string Strip(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace(s ?? "", @"^Day \d+: ", "").Trim();
        }

        /// <summary>Test, asked while standing in a room: who is there, and the line that would be overheard. Nothing is kept.</summary>
        public static string Test()
        {
            GameManager gm = GameManager.Instance;
            PlayerEnterExit pee = gm != null ? gm.PlayerEnterExit : null;
            if (pee == null || !pee.IsPlayerInsideBuilding || pee.Interior == null)
                return "ok=False asked while standing in the street";
            List<NpcProfile> here = Present(pee);
            string names = "";
            foreach (NpcProfile p in here)
                names += (names.Length > 0 ? ", " : "") + p.Name;
            string was = lastTopic;
            string line = Line(true);
            lastTopic = was;
            TownState town = NpcWorldStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            bool real = false;
            if (town != null && line.Length > 0)
            {
                var all = new List<string>();
                all.AddRange(NpcWorldStore.Last(town.Gossip, 3));
                all.AddRange(NpcWorldStore.Last(town.Events, 3));
                all.AddRange(NpcWorldStore.NewsFor(town.Region, town.Town, 2));
                foreach (string t in all)
                    if (Strip(t).Length > 0 && line.IndexOf(NpcProfileStore.Clip(Strip(t), 60)) >= 0)
                        real = true;
            }
            bool named = false;
            foreach (NpcProfile p in here)
                if (line.IndexOf(p.Name) >= 0)
                    named = true;
            return "ok=" + (line.Length > 0 && real && named) + " room=" + pee.BuildingDiscoveryData.buildingType + " people in the room=" + here.Count + " (" + names + ") | said by one of them=" + named +
                   " | is real town talk=" + real + " | line: " + line;
        }
    }
}
