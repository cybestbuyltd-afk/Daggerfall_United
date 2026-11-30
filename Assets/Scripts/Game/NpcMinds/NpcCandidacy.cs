// NPC Minds - OT-E1: player and eligible NPCs file to stand for the next council election (identity, day, platform, status).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCandidacy
    {
        // Reason: rows "standDay|status|platform|>|key" — key may contain '|' (player keys).
        public const string Filed = "filed", Withdrawn = "withdrawn", Won = "won", Lost = "lost";
        const string KeySep = "|>|";

        /// <summary>Adult townsfolk with enough ambition may stand; player key always eligible when filing.</summary>
        public static bool Eligible(NpcProfile p, TownSim ts)
        {
            if (p == null || ts == null)
                return false;
            if (NpcPlayerCouncil.IsPlayerKey(p.Key))
                return true;
            if (!SocietySim.CanAct(p) || p.Occupation == "child")
                return false;
            LifeState l = NpcSimStore.Life(p);
            return l != null && l.Ambition >= 40;
        }

        public static string File(TownSim ts, NpcProfile who, string platform)
        {
            if (ts == null || who == null || !Eligible(who, ts))
                return "";
            if (ts.Candidates == null)
                ts.Candidates = new List<string>();
            int day = NpcWorldStore.Today();
            string plat = string.IsNullOrEmpty(platform) ? NpcPolitics.TopNeed(ts) : platform;
            if (plat == null) plat = "";
            plat = plat.Replace("|", "/");
            // Reason: re-filing updates platform/day; does not duplicate the row.
            for (int i = 0; i < ts.Candidates.Count; i++)
            {
                string[] parts = Split(ts.Candidates[i]);
                if (parts[0] == who.Key)
                {
                    ts.Candidates[i] = day + "|" + Filed + "|" + plat + KeySep + who.Key;
                    NpcSimStore.MarkDirty();
                    return ts.Candidates[i];
                }
            }
            string row = day + "|" + Filed + "|" + plat + KeySep + who.Key;
            ts.Candidates.Add(row);
            NpcSimStore.MarkDirty();
            return row;
        }

        /// <summary>Push filed candidates (player + NPCs) into the Elect shortlist.</summary>
        public static void AddFiled(List<NpcProfile> candidates, TownState t, TownSim ts)
        {
            if (candidates == null || t == null || ts == null || ts.Candidates == null)
                return;
            foreach (string row in ts.Candidates)
            {
                string[] parts = Split(row);
                if (parts[3] != Filed)
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(parts[0]);
                if (p == null && NpcPlayerCouncil.IsPlayerKey(parts[0]))
                    p = NpcPlayerCouncil.AsProfile(t, ts);
                if (p == null || !Eligible(p, ts))
                    continue;
                if (!string.IsNullOrEmpty(parts[2]))
                    NpcPolitics.SetPlayerPlatform(p, parts[2]);
                if (!candidates.Exists(c => c != null && c.Key == p.Key))
                    candidates.Add(p);
            }
        }

        /// <summary>Ambitious townsfolk file when an election is due within a week.</summary>
        public static void MaybeNpcFile(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.NextElectionDay < 0 || ts.NextElectionDay - day > 7 || ts.NextElectionDay < day)
                return;
            // Reason: F-file-ambition — Ambition*2+Skill ranks slate order; list order favored early folk.
            List<NpcProfile> ranked = NpcFileAmbitionPick.Rank(folk, ts);
            for (int i = 0; i < ranked.Count; i++)
            {
                NpcProfile p = ranked[i];
                File(ts, p, NpcPolitics.TopNeed(ts));
                NpcProfileStore.AddMemory(p, "I filed to stand for the council of " + t.Town + ".");
            }
        }

        /// <summary>In-game reminder before election day (player stand or any filed candidate).</summary>
        public static void Remind(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null || ts.NextElectionDay < 0)
                return;
            int left = ts.NextElectionDay - day;
            if (left < 0 || left > 2)
                return;
            if (ts.Candidates == null || ts.Candidates.Count == 0)
                return;
            // Reason: Remember replaces '|' with '/' in text — tag must not rely on raw pipes.
            string tag = "elect-remind-" + ts.NextElectionDay;
            if (ts.History != null && ts.History.Exists(h => h != null && h.Contains(tag)))
                return;
            string msg = left == 0
                ? "Election day in " + t.Town + " - the townsfolk choose the council today."
                : "Council election in " + t.Town + " in " + left + " day(s). Candidates have filed.";
            NpcWorldStore.AddEvent(t, msg);
            NpcSimStore.Remember(ts, "election", tag + " " + msg);
            if (ts.PlayerStandDay >= 0)
                NpcHud.Say("Reminder: council election in " + left + " day(s).", 7f);
        }

        public static bool HasFiled(TownSim ts, string key)
        {
            if (ts == null || ts.Candidates == null || string.IsNullOrEmpty(key))
                return false;
            foreach (string row in ts.Candidates)
            {
                string[] parts = Split(row);
                if (parts[0] == key && parts[3] == Filed)
                    return true;
            }
            return false;
        }

        /// <summary>After Elect: filed rows become won/lost from the seated winners.</summary>
        public static void MarkResults(TownSim ts, List<NpcProfile> winners)
        {
            if (ts == null || ts.Candidates == null)
                return;
            for (int i = 0; i < ts.Candidates.Count; i++)
            {
                string[] parts = Split(ts.Candidates[i]);
                if (parts[3] != Filed)
                    continue;
                bool win = winners != null && winners.Exists(w => w != null && w.Key == parts[0]);
                ts.Candidates[i] = parts[1] + "|" + (win ? Won : Lost) + "|" + parts[2] + KeySep + parts[0];
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>Returns key, standDay, platform, status.</summary>
        static string[] Split(string row)
        {
            if (string.IsNullOrEmpty(row))
                return new[] { "", "-1", "", "" };
            int k = row.IndexOf(KeySep);
            if (k < 0)
                return new[] { "", "-1", "", "" };
            string key = row.Substring(k + KeySep.Length);
            string head = row.Substring(0, k);
            string[] h = head.Split('|');
            string day = h.Length > 0 ? h[0] : "-1";
            string status = h.Length > 1 ? h[1] : Filed;
            string plat = h.Length > 2 ? h[2] : "";
            for (int i = 3; i < h.Length; i++)
                plat += "|" + h[i];
            return new[] { key, day, plat, status };
        }

        /// <summary>OT-E1 chord: eligible NPC + player file; reject child; reminder; ok when filed rows exist.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "candidacy ok=False";
            if (ts.Candidates == null)
                ts.Candidates = new List<string>();
            ts.Candidates.Clear();
            NpcProfile npc = null;
            NpcProfile child = null;
            if (folk != null)
                foreach (NpcProfile p in folk)
                {
                    if (p == null)
                        continue;
                    if (child == null && p.Occupation == "child")
                        child = p;
                    if (npc == null && Eligible(p, ts) && !NpcPlayerCouncil.IsPlayerKey(p.Key))
                        npc = p;
                }
            bool childBlocked = child != null && File(ts, child, "test") == "";
            if (child == null)
                childBlocked = true;
            bool npcFiled = false;
            if (npc != null)
            {
                LifeState l = NpcSimStore.Life(npc);
                if (l != null && l.Ambition < 40)
                    l.Ambition = 60;
                npcFiled = File(ts, npc, "mend the dirt path") != "" && HasFiled(ts, npc.Key);
            }
            NpcPlayerCouncil.FileStand(t, ts, "pave dirt roads");
            NpcProfile player = NpcPlayerCouncil.AsProfile(t, ts);
            File(ts, player, ts.PlayerPlatform);
            bool playerFiled = HasFiled(ts, player.Key);
            ts.NextElectionDay = NpcWorldStore.Today() + 1;
            Remind(t, ts, NpcWorldStore.Today());
            bool remind = ts.History != null && ts.History.Exists(h => h != null && h.Contains("elect-remind-"));
            var cands = new List<NpcProfile>();
            AddFiled(cands, t, ts);
            bool inList = cands.Exists(c => c != null && c.Key == player.Key) &&
                          (npc == null || cands.Exists(c => c != null && c.Key == npc.Key));
            bool ok = childBlocked && playerFiled && inList && remind && (npc == null || npcFiled);
            string result = "candidacy childBlock=" + childBlocked + " npc=" + npcFiled + " player=" + playerFiled +
                            " inList=" + inList + " remind=" + remind + " n=" + ts.Candidates.Count + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "candidacy_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
