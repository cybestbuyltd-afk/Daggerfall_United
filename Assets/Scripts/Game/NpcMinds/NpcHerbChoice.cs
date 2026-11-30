// NPC Minds - the herbs an NPC asks for are the herbs the task asks for. Daggerfall has no lavender or ginseng, so the
// real plants are chosen the moment herbs come up in talk: the NPC is told to name exactly those, and the herb task
// that follows uses the same ones - words and task never disagree.
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcHerbChoice
    {
        const int Kinds = 2;
        static readonly Regex HerbTalk = new Regex(@"\b(herb\w*|plants?|flowers?|ingredients?|reagents?|potions?|remed(y|ies)|tonics?|salves?|elixirs?|brew\w*)\b", RegexOptions.IgnoreCase);

        static readonly Regex MaterialTalk = new Regex(@"\b(materials?|ingredients?|components?|need|bring|fetch|find|get|where|craft\w*|make|forge|create|gems?|gemstones?|metals?|them|those|ok(ay)?|yes|sure|deal|agreed?)\b", RegexOptions.IgnoreCase);

        static readonly Regex Accepting = new Regex(@"\b(yes|yeah|sure|ok(ay)?|aye|deal|agreed|bring|fetch|gather|find|get|i'?ll|i\s+will)\b", RegexOptions.IgnoreCase);
        static readonly Regex Wanted = new Regex(@"\b(craft\w*|make|forge|create|bring|fetch|need|materials?|ingredients?|components?)\b", RegexOptions.IgnoreCase);

        static readonly Regex Plain = new Regex(@"\b(herb\w*|plants?|flowers?|ingredients?|reagents?)\b", RegexOptions.IgnoreCase);

        // npc key -> chosen plants as "group:template,..." and their pack names
        static readonly Dictionary<string, string[]> chosen = new Dictionary<string, string[]>();

        /// <summary>The prompt truth naming the real plants to ask for, while herbs are being talked about, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || NpcPlanFetch.OpenFor(p) != null)
                return "";
            string talk = NpcCraft.Recent(p) + " " + playerLine;
            // Reason: "what do you need to craft me a ring" / "where can I find them" after the NPC spoke of gems and silver.
            bool materials = MaterialTalk.IsMatch(playerLine) && Wanted.IsMatch(talk) && NpcMaterials.Speaks(talk);
            if (!materials && (!HerbTalk.IsMatch(playerLine) || (!NpcRemedy.IsHealer(p) && !Plain.IsMatch(playerLine))))
                return "";
            string[] c = Choose(p, talk, Kinds);
            if (materials)
                return "\n(The truth the game knows: the real things to ask the stranger for are exactly: " + c[1] +
                       ". Name only these. Only if they clearly agree to fetch them (then set meaning.deal) does the game place them out in the open near this town and mark the spot - " +
                       "never send them to another town, a dungeon or a shop for them. " + NpcBrain.GameTag + ")";
            return "\n(The truth the game knows: if you ask the stranger to bring herbs or plants, ask for exactly these real Daggerfall plants: " +
                   c[1] + " - name them plainly in your reply. They grow out in the open near this town; only once the stranger clearly agrees (then set meaning.deal) does the game " +
                   "mark the spot on their map. Never name lavender, ginseng or any other plant - they do not grow here. " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// The plants for this NPC's herb task: real plants the words name first, then the ones already chosen in talk,
        /// then common ones. Returns { kinds "group:template,...", names "A, B" }.
        /// </summary>
        public static string[] Choose(NpcProfile p, string words, int want)
        {
            string key = p != null ? p.Key : "";
            string[] before;
            chosen.TryGetValue(key, out before);
            var picked = new List<string>();
            var names = new List<string>();
            var plainPicked = new HashSet<string>();
            string w = (words ?? "").ToLowerInvariant();
            var earlier = new List<int[]>();
            if (before != null)
                foreach (string k in before[0].Split(','))
                    if (Parse(k) != null)
                        earlier.Add(Parse(k));
            // Reason: gems, metals, creature parts the talk asks for come first - a gem request never becomes herbs.
            foreach (int[] t in NpcMaterials.Named(w, want, earlier))
                Add(picked, names, t);
            bool materials = picked.Count > 0;
            foreach (int[] t in NpcMaterials.Plants())
            {
                string n = NpcMaterials.Name(t);
                // Reason: the pack name ends in "(northern)" / "(southern)"; the AI says only "root tendrils".
                int paren = n.IndexOf(" (");
                string plain = (paren > 0 ? n.Substring(0, paren) : n).ToLowerInvariant();
                bool said = w.Contains(plain) || (plain.EndsWith("s") && w.Contains(plain.Substring(0, plain.Length - 1)));
                if (picked.Count < want && said && plainPicked.Add(plain))
                    Add(picked, names, t);
            }
            // Reason: earlier herbs fill in only for a herb talk - never pad a gem-and-silver order with plants.
            foreach (int[] t in earlier)
            {
                string k = t[0] + ":" + t[1];
                if (picked.Count < want && !picked.Contains(k) && (!materials || !NpcMaterials.IsPlant(t)))
                    Add(picked, names, t);
            }
            List<int[]> common = NpcMaterials.Plants(true);
            for (int guard = 0; !materials && picked.Count < want && guard < 40; guard++)
            {
                int[] t = common[UnityEngine.Random.Range(0, common.Count)];
                if (!picked.Contains(t[0] + ":" + t[1]))
                    Add(picked, names, t);
            }
            var result = new[] { string.Join(",", picked.ToArray()), string.Join(", ", names.ToArray()) };
            if (key.Length > 0)
                chosen[key] = result;
            return result;
        }

        /// <summary>
        /// The "find and bring" task for the real things this NPC was told to ask for, when the talk was about them, or null.
        /// The plan's words keep the promise ("make you a health potion") so the right thing is made on hand-in.
        /// </summary>
        public static ActivePlan FetchPlan(NpcProfile p, string words)
        {
            if (p == null)
                return null;
            string deal;
            bool judged = dealt.TryGetValue(p.Key, out deal);
            dealt.Remove(p.Key);
            string[] c;
            if (!chosen.TryGetValue(p.Key, out c) || string.IsNullOrEmpty(c[0]))
                return null;
            string talk = (NpcCraft.Recent(p) + " " + words + " " + (deal ?? "")).ToLowerInvariant();
            // Reason: a judged turn reaches the planner only with a deal both agreed; the yes-words decide only unjudged turns.
            bool accepted = judged ? deal.Length > 0 : Accepting.IsMatch(words ?? "");
            // #region agent log
            NpcHandover.Dbg("H48", "herb fetch accepted", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"judged\":" + NpcHandover.B(judged) + ",\"deal\":" + NpcHandover.Q(deal) +
                ",\"accepted\":" + NpcHandover.B(accepted) + "}");
            // #endregion
            if (!accepted || (!HerbTalk.IsMatch(talk) && !NpcMaterials.Speaks(talk)))
                return null;
            bool named = false;
            foreach (string n in c[1].Split(','))
            {
                int paren = n.IndexOf(" (");
                named |= talk.Contains((paren > 0 ? n.Substring(0, paren) : n).Trim().ToLowerInvariant());
            }
            if (!named)
                return null;
            var plan = new ActivePlan
            {
                Goal = "bring " + p.Name + " " + c[1],
                Outcome = p.Name + " makes what was promised: " + NpcProfileStore.Clip(words, 160),
            };
            plan.Steps.Add(new PlanStep { Do = NpcPlanFetch.Verb, Who = c[1], Text = c[1], Kind = c[0], Count = c[0].Split(',').Length });
            // #region agent log
            NpcHandover.Dbg("H17", "fetch plan from chosen items", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"items\":" + NpcHandover.Q(c[1]) + "}");
            // #endregion
            return plan;
        }

        /// <summary>The herb task started: the choice is spent.</summary>
        public static void Used(NpcProfile p)
        {
            if (p != null)
                chosen.Remove(p.Key);
        }

        public static void Reset()
        {
            chosen.Clear();
            dealt.Clear();
        }

        // Reason: the planner answers after the reply was applied, when the meaning is gone; the deal judged when it
        // was asked waits here (npc key -> deal, "" = judged, nothing agreed). No entry: unjudged, the words decide.
        static readonly Dictionary<string, string> dealt = new Dictionary<string, string>();

        /// <summary>Keeps this turn's judged deal for the planner's answer. Called when the planner is asked.</summary>
        public static void Heard(NpcProfile p)
        {
            if (p == null)
                return;
            if (NpcMeaning.Judged)
                dealt[p.Key] = NpcMeaning.Now.Deal ?? "";
            else
                dealt.Remove(p.Key);
        }

        static void Add(List<string> picked, List<string> names, int[] t)
        {
            picked.Add(t[0] + ":" + t[1]);
            names.Add(NpcMaterials.Name(t));
        }

        static int[] Parse(string k)
        {
            string[] f = (k ?? "").Split(':');
            int g, i;
            return f.Length == 2 && int.TryParse(f[0], out g) && int.TryParse(f[1], out i) ? new[] { g, i } : null;
        }
    }
}
