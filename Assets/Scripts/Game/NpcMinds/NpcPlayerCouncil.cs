// NPC Minds - keep-improve-69: the player may file to stand at the next council election, propose at the hall,
// and take a real seat if the townsfolk vote them in. Candidacy and seats are stored on TownSim (truth only).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPlayerCouncil
    {
        public const string PlayerKeyPrefix = "|player|";

        public static string PlayerKey(string region, string town)
        {
            return PlayerKeyPrefix + (region ?? "") + "|" + (town ?? "");
        }

        public static bool IsPlayerKey(string key)
        {
            return key != null && key.StartsWith(PlayerKeyPrefix);
        }

        public static string PlayerName()
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            return pe != null && !string.IsNullOrEmpty(pe.Name) ? pe.Name : "the stranger";
        }

        /// <summary>File to stand when the next election comes. Candidacy can be filed any hour; hall proposals still need 07-18.</summary>
        public static string FileStand(TownState t, TownSim ts, string platform)
        {
            if (t == null || ts == null)
                return "Could not file.";
            // Reason: standing for election is town record, not a hall-hour petition - do not block after 18:00.
            ts.PlayerStandDay = NpcWorldStore.Today();
            ts.PlayerPlatform = string.IsNullOrEmpty(platform) ? NpcPolitics.TopNeed(ts) : platform;
            // Reason: OT-E1 - same candidacy row as NPC filers (key|day|platform|status).
            NpcCandidacy.File(ts, AsProfile(t, ts), ts.PlayerPlatform);
            NpcSimStore.MarkDirty();
            int when = ts.NextElectionDay >= 0 ? ts.NextElectionDay : NpcWorldStore.Today() + 3;
            string msg = PlayerName() + " filed to stand for the council of " + t.Town +
                         " (platform: " + ts.PlayerPlatform + "). The next election is due on " + NpcDays.Date(when) + ".";
            NpcWorldStore.AddEvent(t, msg);
            NpcSimStore.Remember(ts, "election", msg);
            NpcHud.Say("You filed to stand for the council. Next election: " + NpcDays.Spoken(when) + ".", 8f);
            return msg;
        }

        /// <summary>Player hall proposal - same citizen motion path as townsfolk.</summary>
        public static string FileProposal(TownState t, TownSim ts, string text, string why, int cost)
        {
            if (t == null || ts == null || string.IsNullOrEmpty(text))
                return "No proposal.";
            if (NpcHallSession.HasHall(ts) && !NpcHallSession.OpenNow(ts))
                return "Bring proposals to " + NpcHallSession.HallName(ts) + " while the council sits (07-18).";
            NpcProfile who = AsProfile(t, ts);
            NpcHallSession.File(ts, who, text, why ?? "the stranger asked the council", cost, NpcWorldStore.Today());
            NpcWorldStore.AddEvent(t, PlayerName() + " proposed at the hall: " + text + ".");
            NpcHud.Say("You proposed to the council: " + text, 7f);
            NpcSimStore.MarkDirty();
            return "proposed";
        }

        /// <summary>Ensure a filed player is among Elect candidates.</summary>
        public static void AddCandidate(List<NpcProfile> candidates, TownState t, TownSim ts)
        {
            if (candidates == null || t == null || ts == null || ts.PlayerStandDay < 0)
                return;
            string key = PlayerKey(t.Region, t.Town);
            if (candidates.Exists(c => c != null && c.Key == key))
                return;
            candidates.Add(AsProfile(t, ts));
        }

        public static NpcProfile AsProfile(TownState t, TownSim ts)
        {
            string key = PlayerKey(t.Region, t.Town);
            NpcProfile p = NpcProfileStore.FindByKey(key);
            if (p == null)
            {
                p = new NpcProfile
                {
                    Key = key, Name = PlayerName(), Region = t.Region, Town = t.Town,
                    Occupation = "adventurer", Status = "home", Age = 30,
                    // Reason: L15 - a record for the rolls, not a townsperson: no purse, no first opinion, never harmed.
                    Gold = 0, Seeded = true, Protected = true,
                };
                p = NpcProfileStore.PutNew(p);
            }
            else
                p.Name = PlayerName();
            LifeState l = NpcSimStore.Life(p);
            if (l.Ambition < 40) l.Ambition = 55;
            if (l.Honesty < 0) l.Honesty = 50;
            if (!string.IsNullOrEmpty(ts.PlayerPlatform))
                NpcPolitics.SetPlayerPlatform(p, ts.PlayerPlatform);
            return p;
        }

        /// <summary>Chord: file stand + ensure candidate list includes the player.</summary>
        public static string TestStand(TownState t, TownSim ts)
        {
            if (t == null || ts == null)
                return "stand ok=False";
            int day0 = ts.PlayerStandDay;
            FileStand(t, ts, "pave dirt roads");
            bool filed = ts.PlayerStandDay >= 0 && ts.PlayerPlatform == "pave dirt roads";
            var cands = new List<NpcProfile>();
            AddCandidate(cands, t, ts);
            bool inList = cands.Count == 1 && IsPlayerKey(cands[0].Key);
            bool hist = ts.History != null && ts.History.Exists(h => h != null && h.Contains("filed to stand") && h.Contains(PlayerName()));
            return "stand filed=" + filed + " was=" + day0 + " inList=" + inList + " hist=" + hist +
                   " next=" + ts.NextElectionDay + " ok=" + (filed && inList && hist);
        }
    }
}
