// NPC Minds - the "Life and ties" page of the character dossier: who the person is, what they are doing now,
// their family and ties, why they feel as they do, how they stand with the player, their body and means, and
// their life story. Every line is read from the saved record. A part with nothing on record says so.
// A line that starts with '#' is a heading on the page.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcMindLife
    {
        // Reason: a feeling below this is the day's noise, and its saved cause may be an old one.
        const int Felt = 10;

        public static void Fill(NpcProfile p, LifeState life, List<string> into)
        {
            if (p == null || life == null)
                return;
            int today = NpcProfileStore.CurrentDay();
            Who(p, life, into, today);
            Now(life, into);
            Family(p, life, into);
            Feelings(p, into);
            WithYou(p, into, today);
            Means(p, life, into);
            into.Add("#Life story");
            string bio = NpcKinFacts.TrueBio(p);
            Add(into, string.IsNullOrEmpty(bio) ? "No life story is written yet." : bio);
        }

        static void Who(NpcProfile p, LifeState life, List<string> into, int today)
        {
            into.Add("#Who they are");
            if (p.Age >= 0)
                Add(into, "Age: " + p.Age + (p.Age == 1 ? " year" : " years") + (NpcLifeStage.IsChild(p) ? " (a child)" : ""));
            else
                Add(into, "Age: not on record.");
            string town = Join(p.Town, p.Region, ", ");
            Add(into, "Town: " + (town.Length > 0 ? town : "not on record") + ".");
            Add(into, "Home: " + Home(p, life) + ".");
            string work = NpcWorkplace.Label(p);
            Add(into, "Workplace: " + (string.IsNullOrEmpty(work) ? "none on record" : work) + ".");
            if (!string.IsNullOrEmpty(p.Office))
                Add(into, "Post: " + p.Office + ".");
            if (!string.IsNullOrEmpty(p.Guild))
                Add(into, "Guild: " + p.Guild + ".");
            if (string.IsNullOrEmpty(p.Office) && string.IsNullOrEmpty(p.Guild))
                Add(into, "Post or guild: none.");
            Add(into, "Whereabouts: " + Whereabouts(p, today) + ".");
        }

        static string Home(NpcProfile p, LifeState life)
        {
            if (life.Home == "homeless" || life.Home == "rough")
                return "no home; sleeps rough";
            if (life.Home == "inn")
                return "no house; lodges at an inn";
            if (!string.IsNullOrEmpty(p.HomeName))
                return p.HomeName;
            // Reason: for a person of the street the saved home is only the town's name, which is no house.
            if (string.IsNullOrEmpty(p.Home) || p.Home == p.Town)
                return "the house is not on record";
            return p.Home;
        }

        static string Whereabouts(NpcProfile p, int today)
        {
            string until = "";
            if (p.StatusUntilDay > today)
            {
                int left = p.StatusUntilDay - today;
                until = " for " + left + (left == 1 ? " more day" : " more days");
            }
            switch (p.Status)
            {
                case "away": return "away" + (string.IsNullOrEmpty(p.AwayPlace) ? "" : " at " + p.AwayPlace) + until;
                case "injured": return "hurt and laid up" + until;
                case "jailed": return "in jail" + until;
                case "exiled": return "exiled from town";
                case "hiding": return "in hiding" + until;
                case "kidnapped": return "taken by kidnappers";
                case "with_player": return "travelling with you";
                case "dead": return "dead";
                default: return "in town";
            }
        }

        static void Now(LifeState life, List<string> into)
        {
            into.Add("#Right now");
            if (string.IsNullOrEmpty(life.Doing))
            {
                Add(into, "Nothing is recorded for this hour.");
                return;
            }
            string line = "Doing: " + life.Doing;
            if (!string.IsNullOrEmpty(life.Place))
                line += " (" + life.Place + ")";
            Add(into, line + ".");
            if (!string.IsNullOrEmpty(life.Why))
                Add(into, "Why: " + life.Why + ".");
        }

        static void Family(NpcProfile p, LifeState life, List<string> into)
        {
            into.Add("#Family and ties");
            int before = into.Count;
            var named = new List<string>();
            if (!string.IsNullOrEmpty(p.Spouse))
            {
                NpcProfile spouse = NpcProfileStore.FindByName(p.Region, p.Town, p.Spouse);
                Add(into, "Spouse: " + p.Spouse + (spouse != null && spouse.Status == "dead" ? " (dead)" : "") + ".");
                named.Add(p.Spouse);
            }
            if (p.Relations != null)
                foreach (string row in p.Relations)
                {
                    if (string.IsNullOrEmpty(row))
                        continue;
                    int cut = row.IndexOf(": ");
                    if (cut <= 0)
                    {
                        Add(into, Cap(row) + ".");
                        continue;
                    }
                    string name = row.Substring(cut + 2).Trim();
                    Add(into, Cap(row.Substring(0, cut)) + ": " + name + ".");
                    named.Add(name);
                }
            // Reason: a child is often written only on the parent's record, or the other way round; both are the same family.
            foreach (NpcProfile o in NpcKinFacts.Kin(p, true))
            {
                if (named.Contains(o.Name))
                    continue;
                Add(into, KinWord(p, o) + ": " + o.Name + ".");
                named.Add(o.Name);
            }
            if (life.Ties != null)
                foreach (string row in life.Ties)
                {
                    string line = Tie(p, row);
                    if (line != null)
                        Add(into, line);
                }
            if (into.Count == before)
                Add(into, "No family or tie is on record.");
        }

        static string KinWord(NpcProfile p, NpcProfile o)
        {
            if (o.Spouse == p.Name)
                return "Spouse";
            if (Names(o, "parent", p.Name))
                return "Child";
            if (Names(o, "child", p.Name))
                return "Parent";
            if (Names(o, "sibling", p.Name))
                return "Sibling";
            return "Family";
        }

        static bool Names(NpcProfile o, string kind, string name)
        {
            if (o.Relations == null)
                return false;
            string want = kind + ": " + name;
            foreach (string r in o.Relations)
                if (r != null && string.Equals(r, want, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>One tie "otherKey|affinity|trust" as a sentence; null when the other person is not found.</summary>
        static string Tie(NpcProfile p, string row)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] parts = row.Split('|');
            if (parts.Length < 3)
                return null;
            int affinity, trust;
            if (!int.TryParse(parts[parts.Length - 2], out affinity) || !int.TryParse(parts[parts.Length - 1], out trust))
                return null;
            string key = string.Join("|", parts, 0, parts.Length - 2);
            // Reason: a tie inside the same town is saved as "~|rest" to keep the save small (NpcTies.PackTarget).
            if (key.StartsWith("~|"))
                key = p.Region + "|" + p.Town + "|" + key.Substring(2);
            NpcProfile other = NpcProfileStore.FindByKey(key);
            if (other == null || string.IsNullOrEmpty(other.Name))
                return null;
            string feel = affinity >= 60 ? "Is devoted to " : affinity >= 25 ? "Likes " : affinity > -25 ? "Has no strong feeling for " :
                affinity > -60 ? "Dislikes " : "Hates ";
            string faith = trust >= 70 ? " and trusts them" : trust <= 30 ? " and does not trust them" : "";
            return feel + other.Name + faith + " (liking " + affinity + ", trust " + trust + ").";
        }

        static void Feelings(NpcProfile p, List<string> into)
        {
            into.Add("#Why they feel as they do");
            int before = into.Count;
            int top = Math.Max(Math.Max(p.Joy, p.Anger), Math.Max(Math.Max(p.Fear, p.Sadness), p.Jealousy));
            // Reason: FeelingWhy is the cause of the strongest feeling only, so it is given to that one and to no other.
            Feel(into, "Glad", p.Joy, p.Joy == top ? p.FeelingWhy : "");
            Feel(into, "Angry", p.Anger, !string.IsNullOrEmpty(p.AngerWhy) ? p.AngerWhy : p.Anger == top ? p.FeelingWhy : "");
            Feel(into, "Afraid", p.Fear, !string.IsNullOrEmpty(p.FearWhy) ? p.FearWhy : p.Fear == top ? p.FeelingWhy : "");
            Feel(into, "Sad", p.Sadness, !string.IsNullOrEmpty(p.SadWhy) ? p.SadWhy : p.Sadness == top ? p.FeelingWhy : "");
            if (p.Jealousy >= Felt)
                Add(into, "Jealous (" + p.Jealousy + ")" + (string.IsNullOrEmpty(p.JealousOf) ? ": of nobody on record." : " of " + p.JealousOf + "."));
            if (into.Count == before)
                Add(into, "No strong feeling just now.");
        }

        static void Feel(List<string> into, string word, int value, string why)
        {
            if (value < Felt)
                return;
            Add(into, word + " (" + value + "): " + (string.IsNullOrEmpty(why) ? "no cause on record." : Stop(why)));
        }

        static void WithYou(NpcProfile p, List<string> into, int today)
        {
            into.Add("#With you");
            string bond = NpcTalkFacts.Relationship(p);
            if (!string.IsNullOrEmpty(p.Bond) && p.BondSinceDay >= 0 && today >= p.BondSinceDay)
            {
                int days = today - p.BondSinceDay;
                bond += days == 0 ? ", since today" : ", for " + days + (days == 1 ? " day" : " days");
            }
            Add(into, "Bond: " + bond + ".");
            Add(into, "Times met: " + p.TimesMet + ".");
            if (!string.IsNullOrEmpty(p.Story))
                Add(into, "Your history: " + Stop(p.Story));
            int shown = 0;
            if (p.Promises != null)
                for (int i = p.Promises.Count - 1; i >= 0 && shown < 6; i--)
                {
                    NpcPromise one = p.Promises[i];
                    if (one == null || string.IsNullOrEmpty(one.Text))
                        continue;
                    Add(into, (one.By == "npc" ? "They promised you: " : "You promised them: ") + Bare(one.Text) + PromiseEnd(one, today));
                    shown++;
                }
            if (shown == 0)
                Add(into, "Promises: none on record.");
            if (!string.IsNullOrEmpty(p.NeedText))
                Add(into, "Trouble they want help with: " + Bare(p.NeedText) +
                    (string.IsNullOrEmpty(p.NeedQuest) ? "." : " (a task for it has begun)."));
            else
                Add(into, "Trouble they want help with: none on record.");
        }

        static string PromiseEnd(NpcPromise one, int today)
        {
            if (!string.IsNullOrEmpty(one.Outcome))
                return " (" + one.Outcome + ").";
            if (one.Done)
                return " (done).";
            if (one.DueDay > today)
                return " (due in " + (one.DueDay - today) + (one.DueDay - today == 1 ? " day)." : " days).");
            if (one.DueDay == today)
                return " (due today).";
            return " (open).";
        }

        static void Means(NpcProfile p, LifeState life, List<string> into)
        {
            into.Add("#Body and means");
            string ail = NpcAilment.Describe(p);
            Add(into, "Health: " + (string.IsNullOrEmpty(ail) ? "no injury or illness on record" : ail) + ".");
            Add(into, "Food at home: " + life.Food + (life.Food == 1 ? " meal." : " meals."));
            string tools = life.Tool < 0 ? "never bought any" : life.Tool == 0 ? "none that work" :
                (life.Tool >= 70 ? "good" : life.Tool >= 30 ? "worn" : "nearly broken") + " (" + life.Tool + " of 100)";
            Add(into, "Tools: " + tools + ".");
        }

        static string Join(string a, string b, string between)
        {
            if (string.IsNullOrEmpty(a))
                return b ?? "";
            return string.IsNullOrEmpty(b) ? a : a + between + b;
        }

        static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s.Substring(1);
        }

        // The words without a closing stop, so one can be set after what follows them.
        static string Bare(string s)
        {
            return (s ?? "").Trim().TrimEnd('.', ' ');
        }

        static string Stop(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0)
                return s;
            char last = s[s.Length - 1];
            return last == '.' || last == '!' || last == '?' ? s : s + ".";
        }

        static void Add(List<string> into, string line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            line = line.Replace("\r", " ").Replace("\n", " ").Trim();
            if (line.Length > 0)
                into.Add(line);
        }
    }
}
