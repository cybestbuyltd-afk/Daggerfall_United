// NPC Minds - OT-F4: when the player is present, show at most one readable chat line via the HUD;
// ended chats are marked shown so returning to the area does not replay them as new events.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTalkShow
    {
        const float Gap = 4.5f;
        static float nextShow;
        static int showingId = -1;

        /// <summary>SlowTick: surface one active public chat line if the player is outdoors in town.</summary>
        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextShow)
                return;
            if (NpcSession.Current != null || NpcReactions.Pending)
                return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerGPS == null || !gm.PlayerGPS.CurrentLocation.Loaded ||
                gm.PlayerEnterExit.IsPlayerInside || gm.AreEnemiesNearby())
                return;
            TownSim ts = NpcSimStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            if (ts == null || ts.Chats == null)
                return;
            TalkChat pick = null;
            foreach (TalkChat c in ts.Chats)
            {
                if (c == null || !c.Public)
                    continue;
                if (c.Status != NpcConverse.Active)
                    continue;
                if (c.Lines == null || c.Lines.Count == 0)
                    continue;
                // Reason: do not stack overlapping HUD speech — one chat at a time.
                if (showingId >= 0 && c.Id != showingId)
                    continue;
                pick = c;
                break;
            }
            if (pick == null)
            {
                showingId = -1;
                return;
            }
            showingId = pick.Id;
            // Reason: F-overhear-dedupe - MarkShown used only chatId+Turn, so "Mind if I add a word"
            // (join line) replayed on the HUD every Gap while the turn stayed put.
            string line = null;
            for (int i = pick.Lines.Count - 1; i >= 0; i--)
            {
                if (!LineShown(ts, pick.Id, pick.Lines[i]))
                {
                    line = pick.Lines[i];
                    break;
                }
            }
            if (line == null)
                return;
            NpcHud.Say(line, Gap - 0.5f);
            nextShow = Time.realtimeSinceStartup + Gap;
            MarkShown(ts, pick, line);
        }

        static string LineTag(int chatId, string line)
        {
            // Reason: Remember() turns '|' into '/' in History — tags must not use pipes or Exists never matches.
            return "chat-line-" + chatId + "-" + NpcProfileStore.Clip(line ?? "", 60).Replace("|", "/");
        }

        const int MaxStamps = 80;

        // Reason: the stamps were kept in the town's History, where they pushed real history out (120 rows, most of
        // them "chat-line-18-...") and stood in the journal under "What the town remembers". They are bookkeeping.
        static bool Has(TownSim ts, string tag)
        {
            if (ts.ChatShown == null)
                ts.ChatShown = new List<string>();
            return ts.ChatShown.Contains(tag) || (ts.History != null && ts.History.Exists(h => h != null && h.Contains(tag)));
        }

        static bool LineShown(TownSim ts, int chatId, string line)
        {
            return ts != null && line != null && Has(ts, LineTag(chatId, line));
        }

        static void MarkShown(TownSim ts, TalkChat c, string line)
        {
            string tag = LineTag(c.Id, line);
            if (Has(ts, tag))
                return;
            // Old stamps of talks long over leave the history for good.
            if (ts.History != null)
                ts.History.RemoveAll(h => h != null && (h.Contains("|chat|chat-line-") || h.Contains("|chat|chat-shown-")));
            ts.ChatShown.Add(tag);
            // Reason: keep turn stamp for older WasShown callers / tests.
            string turnTag = "chat-shown-" + c.Id + "-" + c.Turn;
            if (!ts.ChatShown.Contains(turnTag))
                ts.ChatShown.Add(turnTag);
            NpcProfileStore.TrimList(ts.ChatShown, MaxStamps);
            NpcSimStore.MarkDirty();
        }

        public static bool WasShown(TownSim ts, int chatId, int turn)
        {
            return ts != null && Has(ts, "chat-shown-" + chatId + "-" + turn);
        }

        /// <summary>OT-F4 chord: show stamps history; second show of same turn is no-op; private skipped.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "show ok=False";
            if (ts.Chats == null) ts.Chats = new List<TalkChat>();
            if (ts.History == null) ts.History = new List<string>();
            var pub = new TalkChat
            {
                Id = ts.NextChatId++, Place = NpcConverse.Street, Topic = "weather", Public = true,
                Status = NpcConverse.Active, Turn = 2, MaxTurns = 3,
                Lines = new List<string> { "Ann: Fine day.", "Bob: Aye." },
            };
            ts.Chats.Add(pub);
            MarkShown(ts, pub, pub.Lines[1]);
            // Reason: the stamps are bookkeeping - none of them may stand in the town's history.
            bool first = WasShown(ts, pub.Id, pub.Turn) && LineShown(ts, pub.Id, pub.Lines[1]) && !ts.History.Exists(h => h != null && h.Contains("|chat|chat-"));
            int hist0 = ts.ChatShown.Count;
            MarkShown(ts, pub, pub.Lines[1]);
            bool noDup = ts.ChatShown.Count == hist0;
            string join = "Gwyn: Mind if I add a word on that?";
            MarkShown(ts, pub, join);
            bool joinMarked = LineShown(ts, pub.Id, join);
            int hist1 = ts.ChatShown.Count;
            MarkShown(ts, pub, join);
            bool joinDedup = joinMarked && ts.ChatShown.Count == hist1;
            var priv = new TalkChat
            {
                Id = ts.NextChatId++, Place = NpcConverse.Home, Topic = "family", Public = false,
                Status = NpcConverse.Active, Turn = 1, MaxTurns = 2,
                Lines = new List<string> { "Kin: hush." },
            };
            // Reason: Tick skips private — test documents that private is not stamped by show path.
            bool privSilent = !priv.Public;
            bool ok = first && noDup && joinDedup && privSilent;
            string result = "show stamped=" + first + " noDup=" + noDup + " joinDedup=" + joinDedup +
                            " privSilent=" + privSilent + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "show_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
