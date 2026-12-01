// NPC Minds - people a plan brings into the world keep a purpose and a life. Helpers fetched on an errand go and
// really do what they were brought for (a deed the game judges, with real gold, wounds and grudges); new faces
// among them become real townsfolk with a home, a trade, a friend in the one who brought them and the memory of
// why they came; townsfolk who helped go back to their day remembering it. Fighters only walk beside the player
// while a fight, a quest or a walk together is still ahead. A step that can no longer happen (the person to talk
// to is dead, jailed or gone) is passed by with the reason, instead of waiting out the plan.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcCrew
    {
        public const string Source = "crew";
        const int NewcomerSkill = 45;

        /// <summary>A fight, a quest or a walk together is still ahead - only then do helpers walk beside the player.</summary>
        public static bool NeedsFighters(ActivePlan plan)
        {
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && (s.Do == "fight" || s.Do == "quest" || s.Do == "go"))
                    return true;
            return false;
        }

        /// <summary>
        /// The people fetched on an errand set out to do what they were brought for. Reason: they were spawned next
        /// to the player and stood there until the plan ended, then vanished - nobody ever did the deed.
        /// </summary>
        public static void SetToWork(ActivePlan plan, NpcProfile owner, string place, PlanStep errand)
        {
            if (owner == null || plan.Allies.Count == 0 || NeedsFighters(plan))
                return;
            string goal = NpcProfileStore.Clip(Reason(errand, plan), 80);
            var crew = new List<NpcProfile>();
            foreach (string entry in plan.Allies)
            {
                NpcProfile p = Person(plan, entry, place, goal);
                if (p != null && !crew.Contains(p))
                    crew.Add(p);
            }
            if (crew.Count == 0)
                return;
            plan.Allies.Clear();
            NpcProfile lead = crew[0];
            var deed = new ActivePlan { Goal = goal, AfterKey = owner.Key };
            deed.Steps.Add(new PlanStep { Do = NpcPlanAct.Verb, Kind = KindOf(goal), Text = goal });
            foreach (NpcProfile c in crew)
            {
                deed.Allies.Add(c.Key);
                string others = Names(crew, c);
                NpcProfileStore.AddMemory(c, owner.Name + " fetched me from " + place + " to " + goal + ", and I went to do it" + (others.Length > 0 ? " with " + others : "") + ".");
                Befriend(c, owner.Name);
                if (c == lead)
                    continue;
                c.Status = "away";
                c.AwayPlace = "off to " + goal + " with " + lead.Name;
                c.StatusUntilDay = NpcProfileStore.CurrentDay() + 2;
            }
            string all = Names(crew, null);
            NpcProfileStore.AddMemory(owner, "I brought " + all + " from " + place + "; they went to " + goal + ".");
            NpcPlanTrack.Log(plan, all + " set off to " + goal + ".");
            NpcAgentTick.Begin(lead, deed, Source, "brought by " + owner.Name + " from " + place + (crew.Count > 1 ? ", together with " + Names(crew, lead) : ""));
            // #region agent log
            NpcHandover.Dbg("H103", "crew sets to work", "{\"owner\":" + NpcHandover.Q(owner.Name) + ",\"crew\":" + NpcHandover.Q(all) + ",\"goal\":" + NpcHandover.Q(goal) + "}");
            // #endregion
        }

        /// <summary>The crew's deed is over: they come back to their lives, and the one who fetched them hears how it went.</summary>
        public static void Ended(ActivePlan deed, bool success, string summary)
        {
            if (deed.Source != Source)
                return;
            var crew = new List<NpcProfile>();
            foreach (string key in deed.Allies)
            {
                NpcProfile c = NpcProfileStore.FindByKey(key);
                if (c != null)
                    crew.Add(c);
            }
            string what = NpcProfileStore.Clip(summary, 140);
            foreach (NpcProfile c in crew)
            {
                if (c.Status == "away" && (c.AwayPlace ?? "").StartsWith("off to "))
                {
                    c.Status = "home";
                    c.AwayPlace = "";
                    c.StatusUntilDay = -1;
                }
                if (c.Key != deed.OwnerKey)
                    NpcProfileStore.AddMemory(c, (success ? "We did it: " : "We tried and failed: ") + deed.Goal + ".");
                if (success)
                    NpcFeelings.Feel(c, 10, 0, -5, 0, 0, "we did what we set out to do");
                foreach (NpcProfile other in crew)
                    if (other != c)
                        Befriend(c, other.Name);
            }
            NpcProfile owner = NpcProfileStore.FindByKey(deed.AfterKey);
            if (owner != null)
            {
                NpcProfileStore.AddMemory(owner, "The people I brought (" + Names(crew, null) + ") came back: " + what);
                NpcFeelings.Feel(owner, success ? 8 : 0, 0, success ? -10 : 5, success ? 0 : 5, 0, success ? "the people I fetched got it done" : "the people I fetched could not do it");
            }
            // #region agent log
            NpcHandover.Dbg("H103", "crew is back", "{\"goal\":" + NpcHandover.Q(deed.Goal) + ",\"success\":" + NpcHandover.B(success) + ",\"crew\":" + crew.Count + "}");
            // #endregion
        }

        /// <summary>New faces who really fought or walked beside the player stay on as townsfolk; the entry gets their key.</summary>
        // Reason: keyless helpers were named in the outcome and then vanished - credit for people who never existed after.
        public static void Welcome(ActivePlan plan)
        {
            if (!plan.Steps.Exists(s => s.Done && !s.Skipped && (s.Do == "fight" || s.Do == "quest" || s.Do == "go")))
                return;
            for (int i = 0; i < plan.Allies.Count; i++)
            {
                string[] parts = Parts(plan.Allies[i]);
                if (parts.Length > 3 && parts[3].Length > 0)
                    continue;
                NpcProfile p = Person(plan, plan.Allies[i], parts[0].StartsWith("Watchman ") ? "the city watch" : "", NpcProfileStore.Clip(plan.Goal, 80));
                if (p == null)
                    continue;
                NpcProfileStore.AddMemory(p, "I fought beside the stranger for " + plan.OwnerName + " (" + NpcProfileStore.Clip(plan.Goal, 80) + ") and stayed on in " + plan.Town + ".");
                Befriend(p, plan.OwnerName);
                plan.Allies[i] = parts[0] + "|" + (parts.Length > 1 ? parts[1] : "Warrior") + "|" + (parts.Length > 2 ? parts[2] : "Male") + "|" + p.Key;
            }
        }

        /// <summary>Names of the helpers who are real people of the town.</summary>
        public static string[] Credited(ActivePlan plan)
        {
            var names = new List<string>();
            foreach (string a in plan.Allies)
            {
                string[] parts = Parts(a);
                if (parts.Length > 3 && parts[3].Length > 0)
                    names.Add(parts[0]);
            }
            return names.ToArray();
        }

        /// <summary>Splits a helper entry; the key is everything after the third bar.</summary>
        // Reason: profile keys hold bars themselves ("Region|Town|street|Name") - a plain Split cut the key to "Region".
        public static string[] Parts(string entry)
        {
            return (entry ?? "").Split(new[] { '|' }, 4);
        }

        /// <summary>
        /// The real person behind a helper entry ("Name|Type|Gender|Key"). A townsperson is themselves; a new face gets
        /// a lasting life here: a home, a trade that fits who was sent for, and where they came from.
        /// </summary>
        static NpcProfile Person(ActivePlan plan, string entry, string place, string why)
        {
            string[] parts = Parts(entry);
            if (parts.Length > 3 && parts[3].Length > 0)
                return NpcProfileStore.FindByKey(parts[3]);
            string label = parts[0];
            bool watch = label.StartsWith("Watchman ");
            string name = watch ? label.Substring("Watchman ".Length) : label;
            if (name.Trim().Length == 0)
                return null;
            NpcProfile p = NpcProfileStore.FindByName(plan.Region, plan.Town, name);
            if (p != null)
                return p;
            var target = new NpcTarget
            {
                Key = plan.Region + "|" + plan.Town + "|street|" + name, Name = name, Race = "Breton",
                Gender = parts.Length > 2 ? parts[2] : "Male", Role = "Commoner", Place = plan.Town, Town = plan.Town, Region = plan.Region,
            };
            p = NpcProfileStore.GetOrCreate(target);
            string type = parts.Length > 1 ? parts[1] : "Warrior";
            p.Occupation = watch || type == "Knight" ? "guard" : type == "Mage" ? "guild member" : "adventurer";
            // Reason: the bio was written for a random trade before this one was set - a watchman read "adventurer".
            p.Bio = NpcProfileStore.OfflineBio(p);
            p.Skill = System.Math.Max(p.Skill, NewcomerSkill);
            p.Status = "home";
            p.Origin = place;
            p.CameFor = why;
            p.ArrivedDay = NpcProfileStore.CurrentDay();
            NpcRomance.EnsureHome(p);
            if (place.Length > 0)
                NpcProfileStore.AddMemory(p, "I am one of the people of " + place + " in " + plan.Town + ".");
            NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town), name + (place.Length > 0 ? " of " + place : "") + " came to help " + plan.OwnerName + ".");
            return p;
        }

        /// <summary>Talking to someone who cannot be talked to any more is passed by, with the reason. True when it was.</summary>
        public static bool Blocked(ActivePlan plan, PlanStep s)
        {
            if (s.Do != "talk" || s.Name.Length == 0)
                return false;
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            string why = t != null ? Unreachable(t, plan) : null;
            if (why == null)
                return false;
            s.Done = true;
            string line = NpcPlanTrack.Failed(s, t.Name + why + " - talking to them cannot happen now.");
            NpcPlanTrack.Log(plan, line);
            NpcHud.Say(line, 5f);
            NpcWorldStore.Save();
            return true;
        }

        /// <summary>Why the person cannot be reached during this plan (" is dead", " is in jail"...), or null.</summary>
        public static string Unreachable(NpcProfile t, ActivePlan plan)
        {
            switch (t.Status)
            {
                case "dead": return " is dead";
                case "jailed": return " is in jail";
                case "exiled": return " was driven out of town";
                case "kidnapped": return " has been taken";
                case "hiding": return " is in hiding";
                case "away":
                    // Reason: someone back before the plan runs out is waited for; only a longer absence ends the step.
                    if (t.StatusUntilDay >= 0 && t.StatusUntilDay * 1440 <= plan.UntilMinute)
                        return null;
                    return " is away" + (string.IsNullOrEmpty(t.AwayPlace) ? "" : " (" + t.AwayPlace + ")");
                default: return null;
            }
        }

        /// <summary>Prompt line: where a newcomer came from and why, so they never forget how they got here.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (string.IsNullOrEmpty(p.Origin))
                return;
            sb.Append("How you came here: you are from ").Append(p.Origin).Append(" and came ").Append(NpcDays.Spoken(p.ArrivedDay))
              .Append(p.CameFor.Length > 0 ? " to " + p.CameFor : "").Append(". You live in ").Append(p.Town).Append(" now.\n");
        }

        /// <summary>Bio rows: what they are doing right now and why - their plan, their own deed, where they came from.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            rows.Add("");
            rows.Add("Now:");
            rows.Add("- " + StatusWords(p) + "; at this hour they would usually be " + NpcRoutine.Where(p, NpcRoutine.Hour()) + ".");
            ActivePlan plan = NpcPlan.Of(p.Key);
            if (plan != null)
            {
                PlanStep next = NpcPlan.Next(plan);
                rows.Add("- Plan with you: " + NpcProfileStore.Clip(plan.Goal, 60) + (next != null ? ". Next: " + NpcProfileStore.Clip(NpcPlan.Describe(next), 60) : "") +
                         (plan.Waiting ? " (waits for another plan)" : ""));
            }
            ActivePlan own = NpcHabits.State.OwnDeeds.Find(d => d.OwnerKey == p.Key || d.Allies.Contains(p.Key));
            if (own != null)
                rows.Add("- Own deed: " + NpcProfileStore.Clip(own.Goal, 60) + (own.Situation.Length > 0 ? " (" + NpcProfileStore.Clip(own.Situation, 60) + ")" : ""));
            if (!string.IsNullOrEmpty(p.Origin))
                rows.Add("- Came from " + p.Origin + " " + NpcDays.Spoken(p.ArrivedDay) + (p.CameFor.Length > 0 ? " to " + NpcProfileStore.Clip(p.CameFor, 50) : ""));
            if (NpcNeeds.Has(p))
                rows.Add("- Worried about: " + NpcProfileStore.Clip(p.NeedText, 70));
        }

        static string StatusWords(NpcProfile p)
        {
            switch (p.Status)
            {
                case "home": return "in town";
                case "with_player": return "with you" + (string.IsNullOrEmpty(p.AwayPlace) ? "" : " (" + p.AwayPlace + ")");
                default:
                    return p.Status + (string.IsNullOrEmpty(p.AwayPlace) ? "" : " - " + p.AwayPlace) +
                           (p.StatusUntilDay >= 0 && p.StatusUntilDay < 100000 ? " (until " + NpcDays.Date(p.StatusUntilDay) + ")" : "");
            }
        }

        /// <summary>F-crew-ties: shared-deed friendship warms TiesRich (heal + Ended/Send).</summary>
        public static void MarkCrewFriend(NpcProfile p, NpcProfile other)
        {
            if (p == null || other == null || p == other) return;
            if (!p.Relations.Exists(r => r.EndsWith(": " + other.Name, System.StringComparison.OrdinalIgnoreCase)))
                NpcProfileStore.SetRelation(p, "friend", other.Name);
            // Reason: F-crew-ties — working a deed together deepens trust, not labels alone.
            NpcTiesRich.Shift(p, other, 6, 8, 2, 0, 0, 1, "we worked together");
        }

        /// <summary>A friendship from a shared deed - never over a family tie, a love or an open grudge.</summary>
        static void Befriend(NpcProfile p, string other)
        {
            if (p == null || string.IsNullOrEmpty(other)) return;
            NpcProfile o = NpcProfileStore.FindByName(p.Region, p.Town, other);
            if (o != null)
            {
                MarkCrewFriend(p, o);
                return;
            }
            if (!p.Relations.Exists(r => r.EndsWith(": " + other, System.StringComparison.OrdinalIgnoreCase)))
                NpcProfileStore.SetRelation(p, "friend", other);
        }

        /// <summary>
        /// What the helpers were fetched for: the purpose in the errand ("ask for 2 builders to mend the mill roof" ->
        /// "mend the mill roof"), else the plan goal. Reason: the crew's deed repeated the owner's goal ("help Gondyctor
        /// with his troubles"), so the people brought to mend a roof set off to do something nobody asked of them.
        /// </summary>
        public static string Reason(PlanStep errand, ActivePlan plan)
        {
            string why = Purpose(errand != null ? errand.Text : "");
            if (why.Length == 0)
                why = Purpose(plan.Goal);
            return why.Length > 0 ? why : plan.Goal;
        }

        /// <summary>"ask for 2 labourers to mend the roof" -> "mend the roof"; "seek labourers for house repair" ->
        /// "help with house repair"; "" when the text names no purpose for the people sent for.</summary>
        static string Purpose(string text)
        {
            Match m = SentFor.Match((text ?? "").Trim().TrimEnd('.'));
            if (!m.Success)
                return "";
            string why = m.Groups[3].Value.Trim();
            string first = why.Split(' ')[0].ToLowerInvariant();
            bool forWhom = m.Groups[2].Value.ToLowerInvariant() == "for";
            // Reason: "bring builders to the mill" names a place, not a purpose.
            if (!forWhom)
                return Determiners.Contains(first) ? "" : why;
            // "a healer for my mother" -> "help my mother", not "help with my mother".
            return (People.Contains(first) ? "help " : "help with ") + why;
        }

        static readonly HashSet<string> People = new HashSet<string> { "my", "his", "her", "their", "your", "our", "me", "him", "them", "us" };

        static readonly Regex SentFor = new Regex(@"\b(ask(?:ing)?\s+for|seek(?:ing)?|find(?:ing)?|fetch(?:ing)?|bring(?:ing)?|gather(?:ing)?|hir(?:e|ing)|get(?:ting)?|call(?:ing)?\s+on|request(?:ing)?|recruit(?:ing)?|send(?:ing)?\s+for)\s+(?:[\w']+\s+){1,4}?(to|for)\s+(\w[\w' ]{3,})$", RegexOptions.IgnoreCase);
        static readonly HashSet<string> Determiners = new HashSet<string> { "the", "a", "an", "my", "his", "her", "their", "your", "our", "its", "this", "that", "me", "him", "them", "us" };

        static string KindOf(string goal)
        {
            string g = (goal ?? "").ToLowerInvariant();
            return g.Contains("build") || g.Contains("mend") || g.Contains("repair") ? "build" : "help";
        }

        static string Names(List<NpcProfile> crew, NpcProfile except)
        {
            var names = new List<string>();
            foreach (NpcProfile c in crew)
                if (c != except)
                    names.Add(c.Name);
            return string.Join(", ", names.ToArray());
        }
    }
}
