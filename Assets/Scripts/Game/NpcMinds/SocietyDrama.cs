// NPC Minds - fights, theft, witch beliefs that spread until the town acts
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class SocietyDrama
    {
        public const string Witch = "witch";
        public const string SwayedBy = "The stranger told me they think ";
        const int TrialThreshold = 40;
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (folk.Count < 2)
                return;
            Fights(t, folk, day, rng, budget);
            Theft(t, folk, day, rng, budget);
            NpcMystery.MaybeMurder(t, folk, day, rng);
            Suspicion(t, folk, rng, budget);
            SpreadBeliefs(folk, rng);
            Trials(t, folk, day, rng, budget);
        }
        static void Fights(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            foreach (NpcProfile a in folk)
            {
                if (!SocietySim.CanAct(a))
                    continue;
                // Reason: F-foe-pick — coldest enemy/rival lean, not RelationTo first label.
                NpcProfile b = NpcFoePick.Among(a, folk, rng);
                // Reason: F-fight-odds — fear tips clash chance (was flat 3%).
                if (b == null || !SocietySim.CanAct(b) || rng.NextDouble() > NpcFightOdds.Chance(a, b) || !budget.Take())
                    continue;

                NpcProfile loser = a.Skill + rng.Next(0, 40) >= b.Skill + rng.Next(0, 40) ? b : a;
                NpcProfile winner = loser == a ? b : a;
                bool deadly = NpcMindsConfig.Settings.AllowDeaths && !loser.Protected && !winner.Protected && rng.NextDouble() < 0.04;
                string text;
                if (deadly)
                {
                    loser.Status = "dead";
                    loser.StatusUntilDay = -1;
                    winner.Status = "jailed";
                    winner.StatusUntilDay = day + 10;
                    text = winner.Name + " killed " + loser.Name + " in a brawl and was dragged to the jail.";
                    NpcWorldStore.AddNews(t.Region, t.Town, text);
                    SocietySim.TellFamily(loser, folk, winner.Name + " murdered my dear " + loser.Name + ".");
                    NpcFeelings.Mourn(loser, folk);
                }
                else
                    text = StreetBeat(t, winner, loser, day);
                NpcWorldStore.AddEvent(t, text);
                NpcScenes.Happened(t, NpcScenes.Fight, a, b, text);
                NpcProfileStore.AddMemory(winner, text);
                NpcProfileStore.AddMemory(loser, text);
            }
        }
        public static void MarkTheftEnemy(NpcProfile victim, NpcProfile thief) // F-drama-theft
        {
            if (victim == null || thief == null) return;
            NpcProfileStore.SetRelation(victim, "enemy", thief.Name);
            NpcTiesRich.Shift(victim, thief, -10, -15, -2, 18, 0, 0, "they stole from me");
            NpcTiesRich.Shift(thief, victim, -4, -8, 0, 6, 0, 0, "I stole from them");
        }
        /// <summary>F-witch-accuse: cleared accused marks a false accuser.</summary>
        public static void MarkFalseAccuser(NpcProfile accused, NpcProfile accuser)
        {
            if (accused == null || accuser == null) return;
            NpcProfileStore.SetRelation(accused, "enemy", accuser.Name);
            NpcTiesRich.Shift(accused, accuser, -15, -18, -5, 12, 0, 0, "false witch charge");
            NpcTiesRich.Shift(accuser, accused, -8, -10, -2, 8, 0, 0, "I accused them wrongly");
        }
        /// <summary>F-drama-fight: non-deadly street fight deepens TiesRich.</summary>
        public static string StreetBeat(TownState t, NpcProfile winner, NpcProfile loser, int day)
        {
            if (winner == null || loser == null) return "";
            if (!loser.Protected)
            {
                loser.Status = "injured";
                loser.StatusUntilDay = day + 2;
            }
            string text = winner.Name + " beat " + loser.Name + " in a street fight.";
            NpcProfileStore.SetRelation(loser, "enemy", winner.Name);
            NpcProfileStore.SetRelation(winner, "enemy", loser.Name);
            // Reason: F-drama-fight — drama fight must cool trust/raise fear like Bonds.Brawl.
            NpcTiesRich.Shift(loser, winner, -12, -10, -3, 20, 0, 0, "they beat me");
            NpcTiesRich.Shift(winner, loser, -4, -6, 0, 8, 0, 0, "I beat them");
            return text;
        }
        static void Theft(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            foreach (NpcProfile thief in folk)
            {
                if (!SocietySim.CanAct(thief))
                    continue;
                bool tempted = NpcEconomy.On ? NpcEconomy.Tempted(thief)
                             : thief.Occupation == "thief" || (thief.Gold < 10 && thief.Personality.Contains("greedy"));
                if (!tempted || rng.NextDouble() > 0.05)
                    continue;
                NpcProfile victim = NpcTheftPick.Victim(thief, folk, rng); // Reason: F-theft-pick cold TiesRich.
                if (victim == null || !budget.Take())
                    continue;

                int stolen = Mathf.Min(victim.Gold, 10 + rng.Next(0, 40));
                victim.Gold -= stolen;
                thief.Gold += stolen;
                string text;
                bool caught = rng.NextDouble() < (NpcEconomy.On ? NpcCouncil.CatchChance(t.Region, t.Town) : 0.35);
                if (caught)
                {
                    // Reason: T5.08 - caught theft opens a real case (evidence from the victim as witness).
                    TownSim ts = NpcSimStore.Town(t.Region, t.Town);
                    var wits = new List<NpcProfile> { victim };
                    CourtCase court = NpcJustice.Report(t, ts, victim, thief, "theft", wits, day);
                    if (court != null)
                    {
                        court.Evidence = Mathf.Max(court.Evidence, 65);
                        text = thief.Name + " was caught stealing from " + victim.Name + " and faces the court.";
                    }
                    else if (thief.Protected)
                    {
                        thief.Gold = Mathf.Max(0, thief.Gold - stolen * 2);
                        text = thief.Name + " was caught stealing from " + victim.Name + " and fined heavily.";
                    }
                    else
                    {
                        thief.Status = "jailed";
                        thief.StatusUntilDay = day + 3;
                        text = thief.Name + " was caught stealing from " + victim.Name + " and thrown in jail.";
                    }
                    MarkTheftEnemy(victim, thief);
                    NpcProfileStore.AddMemory(thief, text);
                    NpcScenes.Happened(t, NpcScenes.Thief, thief, victim, text);
                }
                else
                {
                    text = "Someone robbed " + victim.Name + " of " + stolen + " gold. Nobody knows who.";
                    NpcNeeds.Robbed(victim, stolen);
                    NpcMystery.FromTheft(t, thief, victim, folk, rng);
                }
                NpcWorldStore.AddEvent(t, text);
                NpcProfileStore.AddMemory(victim, text);
                NpcReputation.AfterTheft(t, thief, victim, caught, text);
            }
        }
        /// <summary>Bad luck makes a suspicious or hostile neighbour accuse someone of witchcraft.</summary>
        static void Suspicion(TownState t, List<NpcProfile> folk, System.Random rng, EventBudget budget)
        {
            if (rng.NextDouble() > 0.025 || !budget.Take())
                return;
            NpcProfile accuser = NpcAccusePick.Accuser(folk, rng); // F-accuse-pick
            if (accuser == null || !SocietySim.CanAct(accuser))
                return;
            // Reason: F-witch-foe — coldest labeled foe, else odd/home WitchPick.
            NpcProfile accused = NpcWitchFoe.Accused(accuser, folk, rng);
            if (accused == null)
                return;
            AdjustBelief(accuser, Witch, accused.Name, 45, "witness");
            string text = accuser.Name + " claims " + accused.Name + " is a witch after a run of bad luck.";
            NpcWorldStore.AddEvent(t, text);
            NpcProfileStore.AddMemory(accuser, "I am sure " + accused.Name + " is a witch.");
            NpcProfileStore.AddMemory(accused, accuser.Name + " is telling people I am a witch.");
        }
        /// <summary>Believers tell friends, family and the easily swayed; the belief weakens a little each retelling.</summary>
        static void SpreadBeliefs(List<NpcProfile> folk, System.Random rng)
        {
            var spreads = new List<string[]>();
            foreach (NpcProfile p in folk)
            {
                if (p.Status != "home")
                    continue;
                foreach (string b in p.Beliefs)
                {
                    string[] parts = b.Split('|');
                    int strength;
                    // Reason: T3.02 - strength is field 2 even when source|day follow.
                    if (parts.Length < 3 || !int.TryParse(parts[2], out strength) || strength < 30 || rng.NextDouble() > 0.3)
                        continue;
                    NpcProfile listener = NpcSpreadPick.Listener(p, folk, parts[1], rng); // F-spread-pick
                    if (listener == null)
                        continue;
                    // Reason: F-tell-close — SoftBond/Foe scan all rows (spread trust/doubt).
                    bool trusting = listener.Name == p.Spouse || NpcClose.SoftBond(listener, p) ||
                                    (listener.Personality != null && (listener.Personality.Contains("suspicious") || listener.Personality.Contains("gossip"))) ||
                                    NpcClose.FoeName(listener, parts[1]);
                    bool doubtful = listener.Name == parts[1] || NpcClose.SoftBondName(listener, parts[1]) ||
                                    (listener.Spouse != null && listener.Spouse == parts[1]);
                    if (doubtful)
                        continue;
                    int gain = trusting ? strength - 5 : strength / 2;
                    spreads.Add(new[] { listener.Key, parts[0], parts[1], gain.ToString() });
                }
            }
            foreach (string[] s in spreads)
            {
                NpcProfile listener = NpcProfileStore.FindByKey(s[0]);
                int gain = int.Parse(s[3]);
                if (listener != null && GetBelief(listener, s[1], s[2]) < gain)
                {
                    SetBelief(listener, s[1], s[2], gain, "report");
                    NpcProfileStore.AddMemory(listener, "People say " + s[2] + " is a " + s[1] + ". I believe it.");
                }
            }
        }
        /// <summary>When enough people believe the accusation the town acts: exile, burning, or acquittal.</summary>
        static void Trials(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            foreach (NpcProfile accused in folk)
            {
                if (accused.Status == "dead" || accused.Status == "exiled")
                    continue;
                List<NpcProfile> believers = folk.FindAll(o => o.Status == "home" && GetBelief(o, Witch, accused.Name) >= TrialThreshold);
                int needed = Mathf.Max(3, folk.Count / 3);
                if (believers.Count < needed || rng.NextDouble() > 0.25 || !budget.Take())
                    continue;

                string text;
                if (accused.Protected)
                {
                    text = "A crowd demanded a witch trial for " + accused.Name + ", but the authorities refused to hear it.";
                    // Reason: T3.03 - refusal is evidence; believers revise and the correction spreads.
                    CorrectBelief(t, folk, Witch, accused.Name, text, "");
                }
                else
                {
                    double roll = rng.NextDouble();
                    if (roll < 0.2)
                    {
                        text = accused.Name + " was tried as a witch and found innocent. The accusers are shamed.";
                        CorrectBelief(t, folk, Witch, accused.Name, text, "");
                        foreach (NpcProfile b in believers)
                            MarkFalseAccuser(accused, b); // Reason: F-witch-accuse TiesRich.
                    }
                    else if (roll < 0.45 && NpcMindsConfig.Settings.AllowDeaths)
                    {
                        accused.Status = "dead";
                        accused.StatusUntilDay = -1;
                        text = accused.Name + " was burned as a witch outside the town walls.";
                        ClearBeliefAbout(folk, Witch, accused.Name, 0);
                        SocietySim.TellFamily(accused, folk, "They burned " + accused.Name + " as a witch. I will never forgive them.");
                        NpcFeelings.Mourn(accused, folk);
                    }
                    else
                    {
                        accused.Status = "exiled";
                        accused.StatusUntilDay = -1;
                        text = accused.Name + " was branded a witch and driven out of town.";
                        ClearBeliefAbout(folk, Witch, accused.Name, 0);
                        SocietySim.TellFamily(accused, folk, accused.Name + " was driven out as a witch.");
                    }
                    NpcWorldStore.AddNews(t.Region, t.Town, text);
                }
                NpcWorldStore.AddEvent(t, text);
                NpcProfileStore.AddMemory(accused, text);
                // Reason: only a trial the stranger really argued about is talked of as one they took a side in.
                string swayed = SwayedBy + accused.Name + " is";
                if (folk.Exists(o => o.Memories.Exists(m => m.StartsWith(swayed, System.StringComparison.Ordinal))))
                    NpcWorldStore.AddGossip(t, "Folk argue over the side the stranger took in the trial of " + accused.Name + ".", 0);
            }
        }
        public static int GetBelief(NpcProfile p, string claim, string about)
        {
            string prefix = claim + "|" + about + "|";
            foreach (string b in p.Beliefs)
            {
                if (!b.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                // Reason: T3.02 - strength may be followed by |source|day; only the first number is confidence.
                string rest = b.Substring(prefix.Length);
                int bar = rest.IndexOf('|');
                string num = bar < 0 ? rest : rest.Substring(0, bar);
                int strength;
                if (int.TryParse(num, out strength))
                    return strength;
            }
            return 0;
        }
        /// <summary>T3.02: beliefs from reports keep source and day beside confidence.</summary>
        public static void SetBelief(NpcProfile p, string claim, string about, int strength, string source)
        {
            string prefix = claim + "|" + about + "|";
            p.Beliefs.RemoveAll(b => b.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            strength = Mathf.Clamp(strength, 0, 100);
            if (strength > 0)
            {
                string src = string.IsNullOrEmpty(source) ? "self" : source;
                p.Beliefs.Add(prefix + strength + "|" + src + "|" + NpcWorldStore.Today());
            }
            NpcProfileStore.TrimList(p.Beliefs, 6);
        }
        public static void SetBelief(NpcProfile p, string claim, string about, int strength)
        {
            SetBelief(p, claim, about, strength, "self");
        }
        public static void AdjustBelief(NpcProfile p, string claim, string about, int change)
        {
            SetBelief(p, claim, about, GetBelief(p, claim, about) + change, "self");
        }
        public static void AdjustBelief(NpcProfile p, string claim, string about, int change, string source)
        {
            SetBelief(p, claim, about, GetBelief(p, claim, about) + change, source);
        }
        /// <summary>Source of a belief line, or empty when the old three-field form is still stored.</summary>
        public static string BeliefSource(NpcProfile p, string claim, string about)
        {
            string prefix = claim + "|" + about + "|";
            foreach (string b in p.Beliefs)
            {
                if (!b.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                string[] parts = b.Split('|');
                return parts.Length >= 4 ? parts[3] : "self";
            }
            return "";
        }
        static void ClearBeliefAbout(List<NpcProfile> folk, string claim, string about, int divisor)
        {
            foreach (NpcProfile o in folk)
            {
                int s = GetBelief(o, claim, about);
                if (s > 0)
                    SetBelief(o, claim, about, divisor > 0 ? s / divisor : 0);
            }
        }
        /// <summary>Text for prompts: what this person believes, and who accuses them.</summary>
        public static List<string> Describe(NpcProfile p, List<NpcProfile> folk)
        {
            var lines = new List<string>();
            foreach (string b in p.Beliefs)
            {
                string[] parts = b.Split('|');
                // Reason: T3.02 - 3 fields legacy, 5 = claim|about|conf|source|day.
                if (parts.Length >= 3)
                {
                    string src = parts.Length >= 4 ? " from " + parts[3] : "";
                    lines.Add("You believe " + parts[1] + " is a " + parts[0] + " (certainty " + parts[2] + "/100" + src + ").");
                }
            }
            int accusers = folk.FindAll(o => GetBelief(o, Witch, p.Name) >= 30).Count;
            if (accusers > 0)
                lines.Add(accusers + " neighbour(s) accuse YOU of being a witch. You are frightened and may beg the player for help.");
            return lines;
        }
        // Reason: T3.03 - null hearers = public fact (all believers); else only hearers revise, then tell close ties.
        public static int CorrectBelief(TownState t, List<NpcProfile> folk, string claim, string about, string evidence, string ledgerId, List<NpcProfile> hearers = null)
        {
            if (folk == null || string.IsNullOrEmpty(claim) || string.IsNullOrEmpty(about))
                return 0;
            string lid = ledgerId != null ? ledgerId : "";
            var corrected = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || GetBelief(p, claim, about) <= 0)
                    continue;
                if (hearers != null && !hearers.Contains(p))
                    continue;
                SetBelief(p, claim, about, 0, "evidence");
                NpcMemory.Note(p, "I was wrong about " + about + " being a " + claim + ": " + evidence,
                    "evidence", 95, lid, t != null ? t.Town : p.Town);
                corrected.Add(p);
            }
            int spreadN = 0;
            foreach (NpcProfile c in corrected)
            {
                foreach (NpcProfile o in folk)
                {
                    if (o == null || o == c || GetBelief(o, claim, about) <= 0)
                        continue;
                    // Reason: RelationTo is first-only; scan Relations so any friend/spouse tie counts.
                    bool close = o.Name == c.Spouse || o.Spouse == c.Name ||
                                 (o.Relations != null && o.Relations.Exists(r =>
                                     r != null && (r.Equals("friend: " + c.Name, StringComparison.OrdinalIgnoreCase) ||
                                                   r.Equals("spouse: " + c.Name, StringComparison.OrdinalIgnoreCase))));
                    if (!close)
                        continue;
                    SetBelief(o, claim, about, 0, "report");
                    NpcMemory.Note(o, c.Name + " told me " + about + " is not a " + claim + ". I take it back.",
                        "report", 80, lid, t != null ? t.Town : o.Town);
                    spreadN++;
                }
            }
            if (corrected.Count > 0 && t != null)
                NpcWorldStore.Record(t, "Folk learned " + about + " is not a " + claim + ": " + evidence);
            return corrected.Count + spreadN;
        }
        /// <summary>T3.02 chord: report belief keeps source; mood word follows feelings, not AI mood text.</summary>
        public static string TestBeliefMood(List<NpcProfile> folk)
        {
            string result = "belief ok=False";
            try
            {
                NpcProfile p = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x)) : null;
                if (p == null)
                {
                    result = "belief ok=False need folk";
                    return WriteBelief(result);
                }
                SetBelief(p, Witch, "Test Accusee", 55, "report");
                bool sourced = BeliefSource(p, Witch, "Test Accusee") == "report";
                bool conf = GetBelief(p, Witch, "Test Accusee") == 55;
                string aiMood = p.Mood;
                p.Joy = 10; p.Anger = 80; p.Fear = 5; p.Sadness = 0; p.Jealousy = 0;
                p.Mood = "cheerful-from-ai";
                NpcFeelings.SyncMoodWord(p);
                bool moodFromFeel = p.Mood == "furious" || p.Mood == "angry";
                bool notAi = p.Mood != "cheerful-from-ai";
                SetBelief(p, Witch, "Test Accusee", 0);
                p.Mood = aiMood;
                bool ok = sourced && conf && moodFromFeel && notAi;
                result = "belief sourced=" + sourced + " conf=" + conf + " moodFeel=" + moodFromFeel +
                    " notAi=" + notAi + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "belief ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteBelief(result);
        }
        static string WriteBelief(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "belief_test.txt"), result);
            }
            catch { }
            return result;
        }
        /// <summary>T3.03 chord: evidence clears a false belief and the correction reaches a friend.</summary>
        public static string TestCorrect(TownState t, List<NpcProfile> folk)
        {
            string result = "correct ok=False";
            try
            {
                if (t == null || folk == null || folk.Count < 3)
                {
                    result = "correct ok=False need folk";
                    return WriteCorrect(result);
                }
                NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x));
                NpcProfile b = folk.Find(x => x != null && x != a && SocietySim.CanAct(x));
                NpcProfile friend = folk.Find(x => x != null && x != a && x != b && SocietySim.CanAct(x));
                if (a == null || b == null || friend == null)
                {
                    result = "correct ok=False need three";
                    return WriteCorrect(result);
                }
                SetBelief(a, Witch, b.Name, 70, "report");
                SetBelief(friend, Witch, b.Name, 50, "report");
                NpcProfileStore.SetRelation(friend, "friend", a.Name);
                // Reason: evidence reaches a only; friend keeps the claim until told (spread path).
                var hear = new List<NpcProfile>();
                hear.Add(a);
                int n = CorrectBelief(t, folk, Witch, b.Name, b.Name + " was proven innocent before the hall.", "E-correct", hear);
                bool cleared = GetBelief(a, Witch, b.Name) == 0 && GetBelief(friend, Witch, b.Name) == 0;
                bool noted = a.MemoryRecords != null && a.MemoryRecords.Exists(r =>
                    r != null && r.Source == "evidence" && r.Text != null && r.Text.Contains("I was wrong"));
                bool spread = friend.Memories != null && friend.Memories.Exists(m =>
                    m != null && m.Contains("I take it back"));
                bool ok = n >= 2 && cleared && noted && spread;
                result = "correct n=" + n + " cleared=" + cleared + " noted=" + noted + " spread=" + spread + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "correct ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteCorrect(result);
        }
        static string WriteCorrect(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "correct_test.txt"), result);
            } catch { }
            return result;
        }
    }
}
