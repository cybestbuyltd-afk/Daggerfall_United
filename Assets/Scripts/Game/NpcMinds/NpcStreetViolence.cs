// NPC Minds - violence in the streets that does not touch the player: foes fighting the watch, townsfolk or each other,
// and who fell. It goes into the town's events and journal, the memories and lessons of those who saw it, and the talk
// of everyone in town. Reason: the streets were full of killing and the townsfolk told the player nothing had happened -
// the talk AI only ever heard of foes that were on the player themselves.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcStreetViolence
    {
        const float SeenRange = 70f, CheckEvery = 2f, PlayerKillRange = 25f;
        const int FreshMinutes = 240, MaxFresh = 8, Witnesses = 3, FearStep = 3, DaysTalkedOf = 3, MaxOlder = 4;
        const float WitnessRange = 40f;
        const string Streets = " in the streets of ", Killed = " was killed in the streets of ", SawPrefix = "I saw it with my own eyes: ";

        class Seen
        {
            public int Minute;
            public string Text;
            public bool Death;
        }

        static readonly List<Seen> fresh = new List<Seen>();
        static readonly HashSet<int> fighting = new HashSet<int>();
        static string freshTown = "";
        static float nextCheck;

        public static void Reset()
        {
            fresh.Clear();
            fighting.Clear();
            freshTown = "";
        }

        /// <summary>Every frame: foes in the town streets fighting someone other than the player.</summary>
        public static void Tick()
        {
            if (Time.time < nextCheck)
                return;
            nextCheck = Time.time + CheckEvery;
            string town;
            TownState t = Here(out town);
            GameManager gm = GameManager.Instance;
            // #region agent log
            {
                // Reason: keep-improve-64 — foe scan + Dbg every street tick hitching ms (F-hitch residual).
            }
            // #endregion
            if (t == null || gm.PlayerObject == null)
                return;
            foreach (DaggerfallEntityBehaviour b in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (b == null || !b.isActiveAndEnabled)
                    continue;
                EnemyEntity e = b.Entity as EnemyEntity;
                EnemySenses senses = b.GetComponent<EnemySenses>();
                if (e == null || e.CurrentHealth <= 0 || senses == null || senses.Target == null || senses.Target == gm.PlayerEntityBehaviour)
                    continue;
                if (Vector3.Distance(gm.PlayerObject.transform.position, b.transform.position) > SeenRange)
                    continue;
                int id = b.gameObject.GetInstanceID();
                if (!fighting.Add(id))
                    continue;
                if (fighting.Count > 300)
                    fighting.Clear();
                string a = Who(b), foe = Who(senses.Target);
                // #region agent log
                {
                    EnemyEntity de = b.Entity as EnemyEntity;
                    NpcHandover.Dbg("H132", "fighter name", "{\"name\":" + NpcHandover.Q(de.Name) + ",\"kind\":" + NpcHandover.Q(TextManager.Instance.GetLocalizedEnemyName(de.MobileEnemy.ID)) + ",\"id\":" + de.MobileEnemy.ID + ",\"who\":" + NpcHandover.Q(a) + "}");
                }
                // #endregion
                // Reason: both sides of one fight (and each of several allies) were noted apart - one brawl filled the
                // journal with six "is fighting" lines. A pair is told once while it is fresh, whichever side is seen first.
                if (!FreshFight(a, foe))
                    continue;
                Note(t, Cap(a) + " is fighting " + foe + " in the streets of " + town + ".", false, b.transform.position);
            }
        }

        /// <summary>Any foe that dies in town (called for every death, near the player or not).</summary>
        public static void OnDeath(EnemyDeath death)
        {
            string town;
            TownState t = Here(out town);
            GameManager gm = GameManager.Instance;
            if (t == null || death == null || gm.PlayerObject == null)
                return;
            DaggerfallEntityBehaviour b = death.GetComponent<DaggerfallEntityBehaviour>();
            if (b == null || b.Entity == null)
                return;
            EnemySenses senses = b.GetComponent<EnemySenses>();
            DaggerfallEntityBehaviour by = senses != null ? senses.Target : null;
            float d = Vector3.Distance(gm.PlayerObject.transform.position, death.transform.position);
            // Reason: the foe's last target is who it was fighting - the one who most likely struck it down.
            string killer = by == gm.PlayerEntityBehaviour || (by == null && d <= PlayerKillRange) ? "the stranger" : by != null ? Who(by) : "someone unseen";
            string text = Cap(Who(b)) + " was killed in the streets of " + town + " by " + killer + ".";
            Note(t, text, true, death.transform.position);
            NpcTownClean.Note(t, Cap(Who(b)));
        }

        /// <summary>False when the same two sides (either way round) were already noted fighting in the fresh window.</summary>
        static bool FreshFight(string a, string foe)
        {
            int now = NpcProfileStore.CurrentMinute();
            string one = Cap(a) + " is fighting " + foe + Streets, two = Cap(foe) + " is fighting " + a + Streets;
            return !fresh.Exists(s => !s.Death && now - s.Minute <= FreshMinutes && (s.Text.StartsWith(one) || s.Text.StartsWith(two)));
        }

        /// <summary>Street violence happened in this town within the last hours.</summary>
        public static bool Recent(string town)
        {
            if (town != freshTown)
                return false;
            int now = NpcProfileStore.CurrentMinute();
            return fresh.Exists(s => now - s.Minute <= FreshMinutes);
        }

        static string killingsKey = "";
        static int killingsLately;

        /// <summary>Drop the KillingsLately memo so a test (or rewrite) that keeps journal length can re-scan.</summary>
        public static void ForgetKillingsCache()
        {
            killingsKey = "";
            killingsLately = 0;
        }

        /// <summary>Killings in this town's streets today or yesterday, from the journal (so it outlives a load); cached
        /// per town, day, journal length and last line because routines ask for every person every hour.</summary>
        public static int KillingsLately(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            if (t == null)
                return 0;
            int today = NpcProfileStore.CurrentDay();
            // Reason: same Count after Remove+Add of a rewritten kill left a stale cache and KeptIn never lifted.
            string last = t.Journal.Count > 0 ? t.Journal[t.Journal.Count - 1] : "";
            string key = region + "|" + town + "|" + today + "|" + t.Journal.Count + "|" + last;
            if (key == killingsKey)
                return killingsLately;
            int n = 0;
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                int day = DayOf(t.Journal[i]);
                if (day >= 0 && day < today - 1)
                    break;
                if (t.Journal[i].Contains(Killed))
                    n++;
            }
            killingsKey = key;
            killingsLately = n;
            return n;
        }

        /// <summary>Most recent street-killing day in this town's journal, or -1.</summary>
        public static int LatestKillDay(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            if (t == null || t.Journal == null)
                return -1;
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                if (t.Journal[i] != null && t.Journal[i].Contains(Killed))
                {
                    int day = DayOf(t.Journal[i]);
                    if (day >= 0)
                        return day;
                }
            }
            return -1;
        }

        static readonly HashSet<string> Common = new HashSet<string> { "killed", "streets", "street", "fighting", "stranger", "someone", "unseen", "with", "from", "this", "that" };

        /// <summary>
        /// True when a sentence about a fight or killing matches street violence on the town's journal (shares the foe or
        /// victim, e.g. "knight", "thief"). Reason: the truth checks only backed events about a named townsperson, so
        /// "a Knight of the watch was slain by a Thief" was cut as made up and the NPC was left saying the streets were quiet.
        /// </summary>
        public static bool Backs(TownState town, string lower)
        {
            if (town == null || string.IsNullOrEmpty(lower))
                return false;
            string place = town.Town.ToLowerInvariant();
            int since = NpcProfileStore.CurrentDay() - DaysTalkedOf;
            for (int i = town.Journal.Count - 1; i >= 0 && DayOf(town.Journal[i]) >= since; i--)
            {
                string e = town.Journal[i];
                if (!e.Contains(Streets))
                    continue;
                foreach (string w in System.Text.RegularExpressions.Regex.Split(e.Substring(e.IndexOf('|') + 1).ToLowerInvariant(), "[^a-z]+"))
                    if (w.Length >= 4 && !Common.Contains(w) && !place.Contains(w) && lower.Contains(w))
                        return true;
            }
            return false;
        }

        /// <summary>Prompt lines: the fighting and killing the NPC saw or heard of in the last hours.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            int now = NpcProfileStore.CurrentMinute();
            var lines = new List<string>();
            var seen = new HashSet<string>();
            bool eyewitness = false;
            if (p.Town == freshTown)
                foreach (Seen s in fresh)
                    if (now - s.Minute <= FreshMinutes && seen.Add(s.Text))
                    {
                        lines.Add(s.Text + " (" + Ago(now - s.Minute) + ")");
                        eyewitness |= SawIt(p, s.Text);
                    }
            int fromFresh = lines.Count;
            // Reason: the fresh list lives only in memory for 4 hours and is cleared on load, and by the next morning the
            // town's newest events and journal lines (harvests, sales, trips) have pushed the killing out of the prompt -
            // so everyone but the witnesses said nothing had happened. Killings stay talked of for days from the journal.
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            int today = NpcProfileStore.CurrentDay(), older = 0;
            for (int i = t.Journal.Count - 1; i >= 0 && older < MaxOlder; i--)
            {
                string e = t.Journal[i];
                int day = DayOf(e);
                if (day < today - DaysTalkedOf)
                    break;
                string text = e.Substring(e.IndexOf('|') + 1);
                if (!text.Contains(Killed) || !seen.Add(text))
                    continue;
                lines.Add(text + " (" + (day >= today ? "earlier today" : day == today - 1 ? "yesterday" : (today - day) + " days ago") + ")");
                eyewitness |= SawIt(p, text);
                older++;
            }
            // #region agent log
            NpcHandover.Dbg("H127", lines.Count > 0 ? "violence in prompt" : "violence not in prompt", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"town\":" + NpcHandover.Q(p.Town) + ",\"fresh\":" + fromFresh + ",\"fromJournal\":" + older + ",\"today\":" + today + ",\"eyewitness\":" + NpcHandover.B(eyewitness) + "}");
            // #endregion
            if (lines.Count == 0)
                return;
            // Reason: only people who stood in sight of it may claim to have seen it; the rest know it as town talk.
            sb.Append("VIOLENCE IN THE STREETS of ").Append(p.Town).Append(fromFresh > 0 ? " today" : " lately")
              .Append(LeadPhrase(eyewitness))
              .Append("Never say nothing happened, and add nothing these lines do not say (no other victims, places or culprits); ")
              .Append("speak of it as fits who you are (afraid, angry, grieving, wanting the watch to act):\n");
            foreach (string l in lines)
                sb.Append("- ").Append(l).Append('\n');
        }

        /// <summary>F5/R7: eyewitnesses get "you saw it"; everyone else heard of it in town.</summary>
        public static string LeadPhrase(bool eyewitness)
        {
            return eyewitness
                ? " - real; you saw it with your own eyes. "
                : " - real; you did not see it yourself, you heard of it in town (say so). ";
        }

        /// <summary>H257: witness vs town-talk lead wording.</summary>
        public static string TestWitnessWording()
        {
            string saw = LeadPhrase(true), heard = LeadPhrase(false);
            bool ok = saw.IndexOf("you saw it with your own eyes", System.StringComparison.Ordinal) >= 0 &&
                      heard.IndexOf("heard of it in town", System.StringComparison.Ordinal) >= 0 &&
                      heard.IndexOf("you saw it with your own eyes", System.StringComparison.Ordinal) < 0;
            string result = "sawOk=" + (saw.IndexOf("own eyes", System.StringComparison.Ordinal) >= 0) +
                   " heardOk=" + (heard.IndexOf("heard of it in town", System.StringComparison.Ordinal) >= 0) +
                   " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "wit_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>The day number in a "day|text" journal entry (-1 when it has none).</summary>
        static int DayOf(string entry)
        {
            int bar = entry.IndexOf('|'), day;
            return bar > 0 && int.TryParse(entry.Substring(0, bar), out day) ? day : -1;
        }

        static void Note(TownState t, string text, bool death, Vector3 at)
        {
            if (freshTown != t.Town)
            {
                fresh.Clear();
                freshTown = t.Town;
            }
            fresh.Add(new Seen { Minute = NpcProfileStore.CurrentMinute(), Text = text, Death = death });
            if (fresh.Count > MaxFresh)
                fresh.RemoveAt(0);
            // #region agent log
            NpcHandover.Dbg("H127", death ? "street death" : "street fight", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"text\":" + NpcHandover.Q(text) + "}");
            // #endregion
            if (!death)
            {
                NpcWorldStore.Record(t, text);
                return;
            }
            // Reason: "killed" in the town events is what moves the council to pay for more of the watch (NpcCouncil).
            NpcWorldStore.AddEvent(t, text);
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            NpcSimStore.Remember(ts, "violence", text);
            Witness(t, text, at);
            NpcWorldStore.Save();
        }

        /// <summary>
        /// Townsfolk in the street who could see the spot: they remember it, grow warier, and the lesson stays with them.
        /// Reason: witnesses were drawn at random from the whole town, so people indoors or away "saw it with their own eyes".
        /// </summary>
        static void Witness(TownState t, string text, Vector3 at)
        {
            var names = new List<string>();
            foreach (NpcProfile w in Onlookers(t, at))
            {
                if (names.Count >= Witnesses)
                    break;
                LifeState l = NpcSimStore.Life(w);
                NpcProfileStore.AddMemory(w, SawPrefix + text);
                bool brave = l.Courage >= 60;
                // Reason: T3.06 - street lessons change traits only through Shape (capped step).
                if (brave)
                {
                    NpcTraits.Shape(w, "caution", FearStep, null);
                    NpcTraits.Shape(w, "courage", 1, "Blood was spilled in our streets - the town needs more of the watch, and people willing to stand with it.");
                }
                else
                    NpcTraits.Shape(w, "caution", FearStep, "Our streets can turn deadly without warning - I keep close to home after dark.");
                NpcFeelings.Feel(w, 0, brave ? 10 : 0, brave ? 0 : 15, 0, 0, "killing in the streets");
                names.Add(w.Name);
            }
            // #region agent log
            NpcHandover.Dbg("H127", "street witnesses", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"who\":" + NpcHandover.Q(string.Join(", ", names.ToArray())) + "}");
            // #endregion
            NpcSimStore.MarkDirty();
            // Reason: full profiles Save here hitch ~4s on a street death (same as MoveIn); SlowTick SaveIfDirty.
            NpcProfileStore.MarkDirty();
        }

        /// <summary>R3 chord: Onlookers never includes a civilian farther than WitnessRange; LOS+range match.</summary>
        public static string TestOnlookers()
        {
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            GameObject po = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
            if (gps == null || !gps.CurrentLocation.Loaded || po == null)
                return "onlookers ok=False where=noLoc";
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            Vector3 at = po.transform.position;
            List<NpcProfile> got = Onlookers(t, at);
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            int expect = 0, wrongFar = 0, mismatch = 0, civ = 0;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || NpcPartnerBody.IsBody(npc))
                    continue;
                civ++;
                float d = Vector3.Distance(go.transform.position, at);
                bool los = !Physics.Linecast(go.transform.position + Vector3.up * 0.8f, at + Vector3.up * 0.8f, mask);
                NpcProfile p = NpcProfileStore.GetOrCreate(NpcTarget.FromMobile(npc));
                bool should = d <= WitnessRange && los && p != null && p.Town == t.Town &&
                              SocietySim.CanAct(p) && p.Status != "with_player";
                bool inGot = p != null && got.Contains(p);
                if (should) expect++;
                if (d > WitnessRange && inGot) wrongFar++;
                if (should != inGot)
                    mismatch++;
            }
            bool ok = wrongFar == 0 && mismatch == 0;
            string line = "onlookers civ=" + civ + " expect=" + expect + " got=" + got.Count +
                          " wrongFar=" + wrongFar + " mismatch=" + mismatch + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(
                    UnityEngine.Application.persistentDataPath, "NpcMinds");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "witness_test.txt"), line);
            }
            catch { }
            return line;
        }

        /// <summary>Street walkers (not the watch) within sight range of the spot with a clear line to it, nearest first.</summary>
        static List<NpcProfile> Onlookers(TownState t, Vector3 at)
        {
            var near = new List<KeyValuePair<float, MobilePersonNPC>>();
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || NpcPartnerBody.IsBody(npc))
                    continue;
                float d = Vector3.Distance(go.transform.position, at);
                // #region agent log
                {
                    RaycastHit dh;
                    bool blocked = Physics.Linecast(go.transform.position + Vector3.up * 0.8f, at + Vector3.up * 0.8f, out dh, mask);
                    NpcHandover.Dbg("H133", "onlooker", "{\"npc\":" + NpcHandover.Q(npc.NameNPC) + ",\"d\":" + (int)d + ",\"blocked\":" + NpcHandover.B(blocked) + ",\"hit\":" + NpcHandover.Q(blocked ? dh.collider.name : "") + "}");
                }
                // #endregion
                if (d <= WitnessRange && !Physics.Linecast(go.transform.position + Vector3.up * 0.8f, at + Vector3.up * 0.8f, mask))
                    near.Add(new KeyValuePair<float, MobilePersonNPC>(d, npc));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            var folk = new List<NpcProfile>();
            foreach (var n in near)
            {
                NpcProfile p = NpcProfileStore.GetOrCreate(NpcTarget.FromMobile(n.Value));
                if (p != null && p.Town == t.Town && SocietySim.CanAct(p) && p.Status != "with_player" && !folk.Contains(p))
                    folk.Add(p);
                // #region agent log
                NpcHandover.Dbg("H133", "onlooker profile", "{\"npc\":" + NpcHandover.Q(p == null ? "null" : p.Name) + ",\"town\":" + NpcHandover.Q(p == null ? "" : p.Town) + ",\"status\":" + NpcHandover.Q(p == null ? "" : p.Status) + ",\"canAct\":" + NpcHandover.B(p != null && SocietySim.CanAct(p)) + "}");
                // #endregion
            }
            return folk;
        }

        /// <summary>True when this person holds the eyewitness memory of that street entry.</summary>
        static bool SawIt(NpcProfile p, string text)
        {
            foreach (string m in p.Memories)
                if (m.StartsWith(SawPrefix, System.StringComparison.Ordinal))
                {
                    // Reason: memories are clipped to 160 letters, so compare the start of the entry only.
                    string rest = m.Substring(SawPrefix.Length);
                    if (text.StartsWith(rest.Substring(0, Mathf.Min(rest.Length, 60)), System.StringComparison.Ordinal))
                        return true;
                }
            return false;
        }

        static TownState Here(out string town)
        {
            town = "";
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded || gm.PlayerEnterExit == null || gm.PlayerEnterExit.IsPlayerInsideDungeon)
                return null;
            town = gps.CurrentLocation.Name;
            return NpcWorldStore.Town(gps.CurrentRegionName, town);
        }

        static string Who(DaggerfallEntityBehaviour b)
        {
            if (b == null || b.Entity == null)
                return "someone";
            if (b == GameManager.Instance.PlayerEntityBehaviour)
                return "the stranger";
            EnemyEntity e = b.Entity as EnemyEntity;
            if (e == null)
                return string.IsNullOrEmpty(b.Entity.Name) ? "someone" : b.Entity.Name;
            if (e.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch)
                return "the city watch";
            string kind = TextManager.Instance.GetLocalizedEnemyName(e.MobileEnemy.ID);
            // Reason: other mods' allies carry a career as their name ("Knight" on a Guard) - the street journal then
            // read "killed by Knight" as if Knight were a person. Only a full name ("First Last") counts as a name.
            string name = string.IsNullOrEmpty(e.Name) || e.Name.Trim().IndexOf(' ') < 0 ? kind : e.Name;
            // #region agent log
            if (name != kind)
                NpcHandover.Dbg("H137", "who name differs", "{\"name\":" + NpcHandover.Q("[" + name + "]") + ",\"kind\":" + NpcHandover.Q("[" + kind + "]") + ",\"team\":" + NpcHandover.Q(e.Team.ToString()) + "}");
            // #endregion
            string a = name == kind ? ("AEIOU".IndexOf(char.ToUpperInvariant(name[0])) >= 0 ? "an " : "a ") + name : name;
            return e.Team == MobileTeams.PlayerAlly ? a + " fighting for the stranger" : a;
        }

        static string Cap(string s)
        {
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        static string Ago(int minutes)
        {
            return minutes < 10 ? "just now" : minutes < 60 ? minutes + " minutes ago" : (minutes / 60) + " hour" + (minutes >= 120 ? "s" : "") + " ago";
        }
    }
}
