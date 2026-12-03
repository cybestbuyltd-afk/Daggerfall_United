// NPC Minds - the family a person really has on record, and nothing more (fixes.md item 3).
// Reason: nearly everybody answered "I work hard to provide for my family / my household", also people with no
// spouse, child or kin - one of them, asked "what family? you said you have no wife", fell back on "my kin and my
// community". The words came from defaults every person shared: a self-image "provider for the house", a value
// "feed my household well" / "honour my trade and kin", and starting goals about a family nobody recorded. This
// file answers one question from the records - who are this person's kin, and who depends on them - and keeps the
// life story, the goal and the secret from naming relatives that do not exist.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcKinFacts
    {
        // Reason: only a family one would have NOW (to feed, to protect, to go home to). A late father or a childhood
        // in a life story is a past the records neither hold nor deny, and stays.
        static readonly Regex FamilyWords = new Regex(
            @"\b(famil(y|ies)|households?|wi(fe|ves)|husbands?|spouses?|children|kin|kinfolk|kinsmen|little ones|loved ones|mouths to feed)\b|" +
            @"\b(my|his|her|their|our)\s+(own\s+|young\s+|little\s+)?(child|sons?|daughters?|boys?|girls?|babe|baby)\b", RegexOptions.IgnoreCase);

        static readonly string[] KinRoles = { "parent: ", "child: ", "sibling: ", "family: " };

        // Old starting goals and secret that named a family nobody recorded -> what replaces them. In
        // NpcProfileStore.Goals / Secrets they were replaced in place, so everybody else keeps the goal their key gave them.
        static readonly string[][] OldGoals =
        {
            new[] { "find out who robbed their family", RoadGoal },
            new[] { "protect their younger sibling", "see the capital with their own eyes" },
            new[] { "uncover a family secret", "learn to read and write well" },
        };
        const string OldSecret = "has a child nobody knows about", NewSecret = "once fled another town in the night";
        // Reason: "find out who robbed them on the road" told of a robbery; only the record of one (AvoidTown) may.
        const string RobbedGoal = "find out who robbed them on the road", RoadGoal = "see the roads made safe from bandits";

        /// <summary>The living kin on record: spouse and parent / child / sibling / family rows. With scan, also those whose own rows name this person.</summary>
        public static List<NpcProfile> Kin(NpcProfile p, bool scan)
        {
            var kin = new List<NpcProfile>();
            if (p == null)
                return kin;
            if (!string.IsNullOrEmpty(p.Spouse))
                Add(kin, p, NpcProfileStore.FindByName(p.Region, p.Town, p.Spouse));
            if (p.Relations != null)
                foreach (string r in p.Relations)
                {
                    if (r == null)
                        continue;
                    foreach (string role in KinRoles)
                        if (r.StartsWith(role, StringComparison.OrdinalIgnoreCase))
                            Add(kin, p, NpcProfileStore.FindByName(p.Region, p.Town, r.Substring(role.Length)));
                }
            if (scan)
                foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                    if (NpcFamily.IsKin(p, o))
                        Add(kin, p, o);
            return kin;
        }

        static void Add(List<NpcProfile> kin, NpcProfile p, NpcProfile o)
        {
            if (o != null && o != p && o.Status != "dead" && !kin.Contains(o))
                kin.Add(o);
        }

        public static bool HasKin(NpcProfile p)
        {
            return Kin(p, false).Count > 0;
        }

        /// <summary>Those who really depend on this person: a spouse, their own children, and kin under the same roof.</summary>
        public static int Dependents(NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsChild(p))
                return 0;
            int n = 0;
            foreach (NpcProfile o in Kin(p, false))
                if (p.Spouse == o.Name || o.Spouse == p.Name || NpcFamily.IsChildOf(o, p) || NpcHouseholds.SameRoof(p, o))
                    n++;
            return n;
        }

        /// <summary>The life story for the prompt, after the story, goal and secret were checked against the records.</summary>
        public static string TrueBio(NpcProfile p)
        {
            Heal(p);
            return p != null ? p.Bio : "";
        }

        /// <summary>Takes relatives nobody recorded out of the saved story, goal and secret. True when something changed.</summary>
        public static bool Heal(NpcProfile p)
        {
            if (p == null || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return false;
            if (!string.IsNullOrEmpty(p.Goal) && p.Goal.IndexOf(RobbedGoal, StringComparison.OrdinalIgnoreCase) >= 0 && string.IsNullOrEmpty(NpcSimStore.Life(p).AvoidTown))
            {
                p.Goal = RoadGoal;
                p.Bio = (p.Bio ?? "").Replace(NpcWords.Third(RobbedGoal), NpcWords.Third(RoadGoal));
                NpcProfileStore.MarkDirty();
            }
            if (Kin(p, true).Count > 0)
                return false;
            // Reason: a self-image about a family, held by a person with none, would be told to them as their own.
            bool changed = NpcSelfImage.FitRecords(p);
            if (changed)
                NpcSimStore.MarkDirty();
            foreach (string[] pair in OldGoals)
            {
                if (!string.IsNullOrEmpty(p.Goal) && p.Goal.IndexOf(pair[0], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    p.Goal = pair[1];
                    changed = true;
                }
                // Reason: the offline story repeats the goal in the third person ("they dream to ...").
                string told = NpcWords.Third(pair[0]);
                if (!string.IsNullOrEmpty(p.Bio) && p.Bio.IndexOf(told, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    p.Bio = p.Bio.Replace(told, NpcWords.Third(pair[1]));
                    changed = true;
                }
            }
            if (p.Secret == OldSecret)
            {
                p.Secret = NewSecret;
                changed = true;
            }
            if (!string.IsNullOrEmpty(p.Goal) && FamilyWords.IsMatch(p.Goal))
            {
                // Reason: a goal the AI wrote around a family that is not there; their lasting aim is their own.
                LifeState l = NpcSimStore.Life(p);
                NpcAmbition.SeedDrive(p, l);
                p.Goal = string.IsNullOrEmpty(l.DriveAim) || FamilyWords.IsMatch(l.DriveAim) ? "be known for skill at my trade" : l.DriveAim;
                changed = true;
            }
            string bio = Clean(p, p.Bio);
            if (bio != (p.Bio ?? ""))
            {
                p.Bio = bio.Length > 0 ? bio : NpcProfileStore.OfflineBio(p);
                changed = true;
            }
            if (changed)
            {
                UnityEngine.Debug.Log("NPC Minds kin: " + p.Name + " has no family on record - story and goal no longer name one.");
                NpcProfileStore.MarkDirty();
            }
            return changed;
        }

        /// <summary>Text about oneself without the sentences that speak of a family, when the records hold none.</summary>
        public static string Clean(NpcProfile p, string text)
        {
            if (string.IsNullOrEmpty(text) || p == null || !FamilyWords.IsMatch(text) || Kin(p, true).Count > 0)
                return text ?? "";
            var kept = new StringBuilder();
            foreach (string sentence in Regex.Split(text, @"(?<=[.!?])\s+"))
            {
                if (sentence.Trim().Length == 0 || FamilyWords.IsMatch(sentence))
                    continue;
                kept.Append(kept.Length > 0 ? " " : "").Append(sentence.Trim());
            }
            return kept.ToString();
        }

        /// <summary>A life story the AI wrote, without a family the records do not hold; the old story when nothing is left.</summary>
        public static string CleanBio(NpcProfile p, string fresh)
        {
            string bio = Clean(p, fresh);
            return bio.Length > 0 || p == null ? bio : p.Bio;
        }

        /// <summary>A goal or secret the AI wrote, or the old one when the new one leans on a family that is not on record.</summary>
        public static string CleanOne(NpcProfile p, string fresh, string old)
        {
            return Clean(p, fresh).Length == (fresh ?? "").Length ? fresh : old;
        }

        /// <summary>True when the text speaks of a family, household or relative (any wording).</summary>
        public static bool NamesFamily(string text)
        {
            return !string.IsNullOrEmpty(text) && FamilyWords.IsMatch(text);
        }

        /// <summary>Prompt line: what the records say about this person's family, so nobody leans on one that is not there.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null)
                return;
            if (Kin(p, true).Count == 0)
            {
                sb.Append("Your family, as it truly is: you have no spouse, no children and no kin in this town. You keep yourself and nobody depends on you. ")
                  .Append("Never say you work for, provide for, feed or protect a family, a household, a wife, a husband, children or kin - there are none. ")
                  .Append("Asked about family, say plainly that you have none here.\n");
                return;
            }
            sb.Append("Your family is only the people named in your lists. Speak of them when the talk is about them, your home, or a trouble of theirs - ")
              .Append("\"I must provide for my family\" is not an answer to other questions, and you do not say it to fill a silence.\n");
        }

        /// <summary>The instruction for the first talk, when the person writes their own story.</summary>
        public static void FirstBio(StringBuilder sb, NpcProfile p)
        {
            sb.Append("This is your first real conversation: write bio, personality, goal and secret for yourself, keeping your name, race and role. ")
              .Append("They must fit the facts above: name no spouse, child, parent, sibling or other relative who is not in your lists")
              .Append(Kin(p, true).Count == 0 ? " - you have no family on record, so your story, goal and secret are about your own life, work and wishes, not a family or household" : "")
              .Append(", and let goal and personality be your own, unlike your neighbours'.\n");
        }
    }
}
