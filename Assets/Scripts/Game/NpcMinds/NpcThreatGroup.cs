// NPC Minds - T6.03 real threat groups: named bandit bands with members, loot and a camp.
// Road robberies are done by that band; patrol, camp assault or organised pay can break them;
// a broken band does not respawn for a cooldown (no endless remakes).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcThreatGroup
    {
        const int CooldownDays = 21, MaxMembers = 6, OrgChance = 12;
        static readonly string[] BandNames = {
            "Red Road Wolves", "Ashfen Raiders", "Night Wagons", "Hollow Bridge Men", "Frostcut Band"
        };

        /// <summary>Parse one "id|name|members|gold|camp|born|status|defeatDay" row.</summary>
        public static bool TryParse(string row, out string id, out string name, out int members,
                                    out int gold, out string camp, out int born, out string status, out int defeatDay)
        {
            id = name = camp = status = "";
            members = gold = born = defeatDay = 0;
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            if (p.Length < 8)
                return false;
            id = p[0];
            name = p[1];
            int.TryParse(p[2], out members);
            int.TryParse(p[3], out gold);
            camp = p[4];
            int.TryParse(p[5], out born);
            status = p[6];
            int.TryParse(p[7], out defeatDay);
            return true;
        }

        static string Row(string id, string name, int members, int gold, string camp, int born, string status, int defeatDay)
        {
            return id + "|" + name + "|" + members + "|" + gold + "|" + camp + "|" + born + "|" + status + "|" + defeatDay;
        }

        static List<string> List(TownSim ts)
        {
            if (ts.Threats == null)
                ts.Threats = new List<string>();
            return ts.Threats;
        }

        /// <summary>Test helper: wipe threat rows so spawn is deterministic.</summary>
        public static void ListClearForTest(TownSim ts)
        {
            if (ts != null)
                List(ts).Clear();
        }

        /// <summary>The living band on this town's road, or null.</summary>
        public static string ActiveName(TownSim ts)
        {
            string id, name, camp, status;
            int members, gold, born, defeat;
            if (!Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                return "";
            return name;
        }

        public static bool Active(TownSim ts, out string id, out string name, out int members, out int gold,
                                  out string camp, out int born, out string status, out int defeatDay)
        {
            id = name = camp = status = "";
            members = gold = born = defeatDay = 0;
            if (ts == null)
                return false;
            foreach (string row in List(ts))
            {
                if (!TryParse(row, out id, out name, out members, out gold, out camp, out born, out status, out defeatDay))
                    continue;
                if (status == "active")
                    return true;
            }
            return false;
        }

        /// <summary>True when a defeated band still blocks a fresh spawn.</summary>
        public static bool OnCooldown(TownSim ts, int day)
        {
            string id, name, camp, status;
            int members, gold, born, defeat;
            foreach (string row in List(ts))
            {
                if (!TryParse(row, out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                    continue;
                if (status == "defeated" && day - defeat < CooldownDays)
                    return true;
            }
            return false;
        }

        /// <summary>Form a real band that is cutting this town's road.</summary>
        public static string Spawn(TownState t, TownSim ts, int day, System.Random rng)
        {
            if (ts == null || t == null)
                return "";
            string aid, aname, acamp, astatus;
            int am, ag, ab, ad;
            if (Active(ts, out aid, out aname, out am, out ag, out acamp, out ab, out astatus, out ad))
                return aname;
            if (OnCooldown(ts, day))
                return "";
            string name = BandNames[rng.Next(BandNames.Length)];
            // Reason: avoid reusing a name still on the town's defeated list this season.
            for (int n = 0; n < BandNames.Length; n++)
            {
                bool used = false;
                foreach (string row in List(ts))
                {
                    string iid, iname, icamp, ist;
                    int im, ig, ib, idf;
                    if (TryParse(row, out iid, out iname, out im, out ig, out icamp, out ib, out ist, out idf) && iname == name)
                        used = true;
                }
                if (!used)
                    break;
                name = BandNames[(rng.Next(BandNames.Length) + n) % BandNames.Length];
            }
            int members = 3 + rng.Next(MaxMembers - 2);
            int gold = 20 + rng.Next(40) + members * 5;
            string camp = "the wilds near " + t.Town;
            string id = "tg" + day + "-" + (List(ts).Count + 1);
            List(ts).Add(Row(id, name, members, gold, camp, day, "active", -1));
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H227", "threat spawn", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"band\":" + NpcHandover.Q(name) + ",\"members\":" + members + ",\"gold\":" + gold +
                ",\"camp\":" + NpcHandover.Q(camp) + "}");
            return name;
        }

        /// <summary>A robbery on the road: loot goes to the living band if this town (or dest) has one.</summary>
        public static void Robbed(TownSim ts, int taken, string where)
        {
            if (ts == null || taken <= 0)
                return;
            var list = List(ts);
            for (int i = 0; i < list.Count; i++)
            {
                string id, name, camp, status;
                int members, gold, born, defeat;
                if (!TryParse(list[i], out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                    continue;
                if (status != "active")
                    continue;
                gold += taken;
                list[i] = Row(id, name, members, gold, camp, born, status, defeat);
                NpcSimStore.MarkDirty();
                NpcHandover.Dbg("H227", "threat robbed", "{\"band\":" + NpcHandover.Q(name) +
                    ",\"taken\":" + taken + ",\"gold\":" + gold + ",\"where\":" + NpcHandover.Q(where ?? "") + "}");
                return;
            }
        }

        /// <summary>how = camp|patrol|org|moved. Breaks the active band; no respawn until cooldown.</summary>
        public static bool Defeat(TownState t, TownSim ts, int day, string how)
        {
            if (ts == null)
                return false;
            var list = List(ts);
            for (int i = 0; i < list.Count; i++)
            {
                string id, name, camp, status;
                int members, gold, born, defeat;
                if (!TryParse(list[i], out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                    continue;
                if (status != "active")
                    continue;
                string next = how == "moved" ? "moved" : "defeated";
                list[i] = Row(id, name, 0, how == "camp" ? 0 : gold / 2, camp, born, next, day);
                string text;
                if (how == "camp")
                    text = "The camp of the " + name + " was broken - " + members + " brigands scattered and their stash taken.";
                else if (how == "patrol")
                    text = "The town watch drove the " + name + " off the road (" + members + " strong).";
                else if (how == "org")
                    text = "The guilds paid fighters who smashed the " + name + " at " + camp + ".";
                else
                    text = "The " + name + " moved on from the road to " + t.Town + ".";
                if (t != null)
                {
                    NpcWorldStore.AddEvent(t, text);
                    NpcWorldStore.AddNews(t.Region, t.Town, text);
                    NpcSimStore.Remember(ts, how == "moved" ? "crisis" : "defence", text);
                    // Reason: T6.04 - pleas that named this band end when the cause does.
                    NpcQuestClaim.OnThreatDefeated(t, ts, id, how);
                }
                NpcSimStore.MarkDirty();
                NpcHandover.Dbg("H227", "threat defeat", "{\"band\":" + NpcHandover.Q(name) +
                    ",\"how\":" + NpcHandover.Q(how) + ",\"members\":" + members + ",\"day\":" + day + "}");
                return true;
            }
            return false;
        }

        /// <summary>Daily: a funded watch or a rich guild may break the band without a player bounty.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (ts == null || rng == null)
                return;
            string id, name, camp, status;
            int members, gold, born, defeat;
            if (!Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                return;
            // Reason: T6.09 - patrol chance follows real coverage (bodies, fund, watch house, debt).
            int chance = NpcSecurity.PatrolChance(ts, folk);
            if (chance > 0 && rng.Next(100) < chance)
            {
                Defeat(t, ts, day, "patrol");
                if (ts.GuardFund > 0)
                    ts.GuardFund = Mathf.Max(0, ts.GuardFund - 1);
                return;
            }
            Institution guild = null;
            if (ts.Orgs != null)
            {
                foreach (Institution o in ts.Orgs)
                    if (o != null && o.Fund >= 40 && (guild == null || o.Fund > guild.Fund))
                        guild = o;
            }
            if (guild != null && rng.Next(100) < OrgChance)
            {
                guild.Fund -= 25;
                Defeat(t, ts, day, "org");
            }
        }

        /// <summary>T6.03: spawn a band, rob once, defeat by camp, confirm cooldown blocks respawn.</summary>
        public static string TestBand(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null)
                return "no town";
            List(ts).Clear();
            var rng = new System.Random(day * 41 + t.Town.GetHashCode());
            string band = Spawn(t, ts, day, rng);
            Robbed(ts, 15, t.Town);
            string id, name, camp, status;
            int members, gold, born, defeat;
            Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat);
            bool campOk = Defeat(t, ts, day, "camp");
            bool cool = OnCooldown(ts, day);
            string again = Spawn(t, ts, day, rng);
            bool noRespawn = string.IsNullOrEmpty(again) && cool;
            bool ok = campOk && gold >= 15 && members >= 3 && noRespawn;
            NpcHandover.Dbg("H227", "threat test", "{\"band\":" + NpcHandover.Q(band) +
                ",\"members\":" + members + ",\"gold\":" + gold + ",\"campOk\":" + NpcHandover.B(campOk) +
                ",\"cooldown\":" + NpcHandover.B(cool) + ",\"noRespawn\":" + NpcHandover.B(noRespawn) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "band=" + band + " members=" + members + " gold=" + gold +
                   " campOk=" + campOk + " noRespawn=" + noRespawn + " ok=" + ok;
        }
    }
}
