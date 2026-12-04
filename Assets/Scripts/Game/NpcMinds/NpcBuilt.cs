// NPC Minds - what the player builds (Living World: World Builder).
// The builder is the player's own tool. What they raise with it in a town really stands there, so the town
// takes note: it goes into the town's record and news, and a few townsfolk remember that it was not there
// before. A piece taken down again is noted too. Nothing is said of a piece that was never placed.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcBuilt
    {
        const int Noticers = 3;

        /// <summary>The pieces standing in this town now, when the player is in it; null when the player is elsewhere.</summary>
        static List<string[]> Here(TownState t)
        {
            GameManager game = GameManager.Instance;
            if (t == null || game == null || game.PlayerGPS == null || !game.PlayerGPS.HasCurrentLocation ||
                game.PlayerGPS.CurrentLocation.Name != t.Town || game.PlayerEnterExit == null || game.PlayerEnterExit.IsPlayerInside)
                return null;
            return LivingWorldBuilder.Placed();
        }

        /// <summary>One town day: note what was built or taken down since the last look.</summary>
        public static int Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            List<string[]> now = Here(t);
            if (now == null || ts == null)
                return 0;
            var fresh = new List<string>();
            var ids = new List<string>();
            foreach (string[] piece in now)
            {
                ids.Add(piece[0]);
                if (!ts.BuiltIds.Contains(piece[0]))
                    fresh.Add(piece[1]);
            }
            int gone = ts.BuiltIds.FindAll(id => !ids.Contains(id)).Count;
            if (fresh.Count == 0 && gone == 0)
                return 0;
            ts.BuiltIds = ids;
            NpcSimStore.MarkDirty();
            string who = GameManager.Instance.PlayerEntity != null ? GameManager.Instance.PlayerEntity.Name : "The stranger";
            if (fresh.Count > 0)
            {
                string what = fresh[0] + (fresh.Count == 2 ? " and " + fresh[1] : fresh.Count > 2 ? ", " + fresh[1] + " and " + (fresh.Count - 2) + " more" : "");
                string text = who + " built in " + t.Town + ": " + what + ".";
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(t.Region, t.Town, text);
                int told = 0;
                foreach (NpcProfile p in folk)
                {
                    if (p == null || !SocietySim.CanAct(p) || told >= Noticers)
                        continue;
                    NpcProfileStore.AddMemory(p, "Something new stands in " + t.Town + " that was not there before: " + what + ". " + who + " built it.");
                    told++;
                }
                NpcProfileStore.MarkDirty();
            }
            if (gone > 0)
                NpcWorldStore.AddEvent(t, gone + (gone == 1 ? " piece" : " pieces") + " of " + who + "'s building in " + t.Town + " " + (gone == 1 ? "was" : "were") + " taken down.");
            // #region agent log
            NpcHandover.Dbg("H312", "built in town", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"new\":" + fresh.Count + ",\"gone\":" + gone + "}");
            // #endregion
            return fresh.Count;
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            TownSim ts = NpcSimStore.Town(region, town);
            List<string[]> now = Here(t);
            if (ts == null)
                return "no town";
            int fresh = 0;
            string names = "";
            if (now != null)
                foreach (string[] piece in now)
                {
                    if (!ts.BuiltIds.Contains(piece[0]))
                        fresh++;
                    if (names.Length < 120)
                        names += (names.Length > 0 ? ", " : "") + piece[1];
                }
            return "ok=True builder " + LivingWorldBuilder.Status() + " | standing here: " + (now != null ? now.Count.ToString() : "player not in the streets of this town") +
                   (names.Length > 0 ? " (" + names + ")" : "") + " | the town knows of: " + ts.BuiltIds.Count + " | would note as new: " + fresh;
        }
    }
}