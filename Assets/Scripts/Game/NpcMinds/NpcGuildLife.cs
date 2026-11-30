// NPC Minds - members' lives in their guild. A townsperson who really joined a guild, order or temple gets real work
// from it, like the player does: a foe in a real lair, or something to bring back. They may ask the player for help
// (a real quest, through the needs system); otherwise they go themselves, and the town hears how it went - each
// success brings them closer to their next rank.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildLife
    {
        const double AssignChance = 0.05;
        const int GoAloneDays = 5, Rank = 15, Pay = 20;
        const string Prefix = "My guild";

        public static bool IsMember(NpcProfile p)
        {
            return p != null && !string.IsNullOrEmpty(p.Guild);
        }

        const string TownHallGuild = "The Fighters Guild";
        const int EnrollCap = 4;

        /// <summary>F-guild-recruit: among HallFit non-members, prefer Skill + warm lean to a member.</summary>
        public static NpcProfile AmongRecruits(List<NpcProfile> folk, List<string> done)
        {
            if (folk == null)
                return null;
            NpcProfile face = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile m = folk[i];
                if (m != null && IsMember(m) && m.Status != "dead" && m.Status != "exiled")
                { face = m; break; }
            }
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || IsMember(p) || p.Status == "dead" || p.Status == "exiled")
                    continue;
                if (done != null && done.Contains(p.Key))
                    continue;
                if (!HallFit(p))
                    continue;
                // Reason: F-guild-recruit — first HallFit ignored Skill and ties to members.
                int score = p.Skill;
                if (face != null)
                    score += NpcTiesRich.BallotLean(p, face);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>F-craft-remote: done town guildhalls enroll fitting folk offscreen (FromWorkplace needs player inside).</summary>
        public static int EnrollHall(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null || !NpcPublicWorks.Has(ts, NpcWorksPick.Guildhall))
                return 0;
            int n = 0;
            var done = new List<string>();
            // Reason: F-guild-recruit — enroll skilled warm recruits first, not raw list order.
            while (n < EnrollCap)
            {
                NpcProfile p = AmongRecruits(folk, done);
                if (p == null)
                    break;
                done.Add(p.Key);
                p.Guild = TownHallGuild;
                NpcProfileStore.AddMemory(p, "I joined " + TownHallGuild + " at our town guildhall.");
                n++;
            }
            if (n > 0)
                NpcProfileStore.MarkDirty();
            return n;
        }

        static bool HallFit(NpcProfile p)
        {
            string o = (p.Occupation ?? "").ToLowerInvariant();
            return o == "guard" || o == "smith" || o == "fighter" || o == "warrior" ||
                   o == "armorer" || o == "guild member" || o == "guild master";
        }

        /// <summary>Staff of a guild hall or temple belong to the faction that owns the building (the real one the game knows).</summary>
        public static void FromWorkplace(NpcProfile p, NpcTarget t)
        {
            if (p == null || t == null || !t.IsStaff || t.Static == null || IsMember(p) || (t.BuildingType != "GuildHall" && t.BuildingType != "Temple"))
                return;
            var gm = DaggerfallWorkshop.Game.GameManager.Instance;
            if (!gm.PlayerEnterExit.IsPlayerInsideBuilding)
                return;
            DaggerfallConnect.Arena2.FactionFile.FactionData fd;
            int id = gm.PlayerEnterExit.BuildingDiscoveryData.factionID;
            if (id != 0 && gm.PlayerEntity.FactionData.GetFactionData(id, out fd) && !string.IsNullOrEmpty(fd.name))
                p.Guild = fd.name;
        }

        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile p in folk)
            {
                // Reason: F-guild-task-remote - members away from home still owe the guild work.
                if (!IsMember(p) || p.Status == "dead" || p.Status == "exiled")
                    continue;
                bool assigned = NpcNeeds.Has(p) && (p.NeedText ?? "").StartsWith(Prefix);
                if (assigned && string.IsNullOrEmpty(p.NeedQuest) && day - p.NeedDay >= GoAloneDays)
                    GoAlone(p, t, rng);
            }
            // Reason: F-guild-ambition — foreach Assign favored list order; Rank gives Ambition first rolls.
            List<NpcProfile> free = NpcGuildAmbitionPick.Rank(folk);
            for (int i = 0; i < free.Count; i++)
            {
                if (rng.NextDouble() < AssignChance)
                    Assign(free[i], t, rng);
            }
        }

        /// <summary>F-guild-task-remote: remote guild members without a need get one forced assignment.</summary>
        public static int HealAssignTowns(string hereR, string hereT)
        {
            int n = 0, assigned = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(29);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && IsMember(x) && x.Status != "dead" &&
                    x.Status != "exiled" && !NpcNeeds.Has(x));
                if (p == null)
                {
                    // Reason: hall towns may still lack members after CanAct enroll; force one HallFit join.
                    if (NpcPublicWorks.Has(ots, NpcWorksPick.Guildhall))
                    {
                        NpcProfile fit = folk.Find(x => x != null && !IsMember(x) && HallFit(x) &&
                            x.Status != "dead" && x.Status != "exiled");
                        if (fit != null)
                        {
                            fit.Guild = TownHallGuild;
                            NpcProfileStore.AddMemory(fit, "I joined " + TownHallGuild + " at our town guildhall.");
                            p = fit;
                        }
                    }
                }
                if (p == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                Assign(p, ot, rng);
                if (NpcNeeds.Has(p) && (p.NeedText ?? "").StartsWith(Prefix))
                {
                    assigned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + (p.NeedKind ?? "");
                }
            }
            if (assigned > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "guild_task_remote_test.txt"),
                    "towns=" + n + " assigned=" + assigned + " sample=" + sample + " ok=" + (assigned > 0));
            }
            catch { }
            return assigned + HealAloneTowns(hereR, hereT);
        }

        /// <summary>F-guild-alone-remote: overdue remote guild needs resolve alone (assign waited forever offscreen).</summary>
        public static int HealAloneTowns(string hereR, string hereT)
        {
            int n = 0, alone = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(31);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && IsMember(x) && x.Status != "dead" &&
                    x.Status != "exiled" && NpcNeeds.Has(x) && (x.NeedText ?? "").StartsWith(Prefix) &&
                    string.IsNullOrEmpty(x.NeedQuest));
                if (p == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                // Reason: chord may run same day as Assign; age NeedDay so GoAlone gate passes.
                p.NeedDay = day - GoAloneDays;
                int gold0 = p.Gold, prog0 = p.GoalProgress;
                GoAlone(p, ot, rng);
                if (!NpcNeeds.Has(p))
                {
                    alone++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " gold=" + gold0 + "->" + p.Gold +
                                 " prog=" + prog0 + "->" + p.GoalProgress;
                }
            }
            if (alone > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "guild_alone_remote_test.txt"),
                    "towns=" + n + " alone=" + alone + " sample=" + sample + " ok=" + (alone > 0));
            }
            catch { }
            return alone;
        }

        /// <summary>The guild hands its member a real task of the guild's own kind.</summary>
        static void Assign(NpcProfile p, TownState t, System.Random rng)
        {
            string foe = QuestForge.RemoteFoes[rng.Next(QuestForge.RemoteFoes.Length)];
            string beast = foe.Replace('_', ' ').ToLowerInvariant();
            bool lore = System.Text.RegularExpressions.Regex.IsMatch(p.Guild, @"mage|magic|arcan|scholar|thie|shadow|archive", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string text = lore
                ? Prefix + " (" + p.Guild + ") sent me to recover a relic a " + beast + " dragged into its lair - my task to prove myself."
                : Prefix + " (" + p.Guild + ") ordered me to slay a " + beast + " in its lair - my task to prove myself.";
            NpcNeeds.Set(p, lore ? "retrieve" : "bounty", foe, text);
            NpcWorldStore.Record(t, p.Guild + " gave " + p.Name + " a task: " + (lore ? "recover a relic from a " : "slay a ") + beast + "'s lair.");
            // #region agent log
            NpcHandover.Dbg("H30", "guild assignment", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"guild\":" + NpcHandover.Q(p.Guild) + ",\"foe\":" + NpcHandover.Q(foe) + "}");
            // #endregion
        }

        /// <summary>Nobody helped in time: the member goes alone. Skill and progress decide; the town hears either way.</summary>
        static void GoAlone(NpcProfile p, TownState t, System.Random rng)
        {
            string task = p.NeedText.Substring(p.NeedText.IndexOf(')') + 1).Trim().TrimEnd('.');
            bool ok = rng.Next(100) < 40 + p.GoalProgress / 2;
            if (ok)
            {
                // Reason: guild pay comes from outside the town purse (D10 boundary).
                NpcLedger.BoundaryGain(p, Pay, p.Guild + " treasury", "guild task alone");
                p.GoalProgress = Mathf.Min(100, p.GoalProgress + Rank);
                NpcProfileStore.AddMemory(p, "I did what my guild asked of me alone: " + task + ". They paid me " + Pay + " gold.");
                NpcWorldStore.Record(t, p.Name + " of " + p.Guild + " came back victorious: " + task + ".");
                NpcWorldStore.AddGossip(t, p.Name + " of " + p.Guild + " is making a name for " + NpcRomance.Her(p) + "self.", 3);
            }
            else
            {
                p.GoalProgress = Mathf.Max(0, p.GoalProgress - 5);
                NpcProfileStore.AddMemory(p, "I failed the task my guild gave me and came back hurt: " + task + ".");
                NpcWorldStore.Record(t, p.Name + " of " + p.Guild + " came back hurt and empty-handed: " + task + ".");
                NpcFeelings.Feel(p, 0, 5, 10, 20, 0, "I failed my guild");
            }
            // #region agent log
            NpcHandover.Dbg("H30", "guild task alone", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"ok\":" + NpcHandover.B(ok) + ",\"progress\":" + p.GoalProgress + "}");
            // #endregion
            NpcNeeds.Clear(p);
        }
    }
}
