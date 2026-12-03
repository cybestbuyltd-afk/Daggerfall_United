// NPC Minds - a person does what they promised the player. The day after somebody promised to bring a plant
// ("I'll bring you clover tomorrow", "I'll have some herbs ready"), they go and gather it: the real item is put in
// their goods and set aside for the player. The next prompts tell them it is ready, and handing over a promised thing
// needs no special friendship. A promised thing of another kind is set aside only if they already own one.
// Truth: the item exists in their goods before they may say it is ready; the handover itself is the game's (NpcGoods).
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOwnWordDeed
    {
        const int MinEnergy = 20, GatherCost = 10;
        static readonly Regex AnyHerb = new Regex(@"\b(herbs?|plants?|flowers?|leaves|greens)\b", RegexOptions.IgnoreCase);

        /// <summary>Once a day, for one open promise of theirs: gather or set aside the promised thing.</summary>
        public static void Day(NpcProfile p, NpcPromise pr, int today)
        {
            if (p == null || pr == null || pr.Done || pr.By != "npc" || today <= pr.Day)
                return;
            if (ReadyIndex(p, pr) >= 0)
                return;
            pr.Ready = "";
            // Reason: a thing they already own and named is simply kept for the player - nothing is made from nothing.
            int own = NpcGoods.Find(p, pr.Text);
            if (own >= 0)
            {
                pr.Ready = NpcGoods.NameOf(NpcGoods.Pin(p.Goods[own]));
                p.Goods[own] = NpcGoods.Pin(p.Goods[own]);
                NpcProfileStore.MarkDirty();
                return;
            }
            int[] plant = Plant(p, pr.Text);
            LifeState l = NpcSimStore.Life(p);
            // Reason: gathering is a day's deed of an able grown person who is at home in town - not of the sick, jailed or away.
            if (plant == null || p.Status != "home" || NpcLifeStage.IsChild(p) || l.Energy < MinEnergy)
                return;
            string name = NpcMaterials.Name(plant);
            p.Goods.Insert(0, "item:" + plant[0] + ":" + plant[1]);
            pr.Ready = name;
            l.Energy = Mathf.Max(0, l.Energy - GatherCost);
            NpcProfileStore.AddMemory(p, "I gathered " + name + " for the stranger, as I promised.");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>The plant the promise names, a common one for plain "herbs", or null when it is about no plant.</summary>
        static int[] Plant(NpcProfile p, string text)
        {
            string w = (text ?? "").ToLowerInvariant();
            foreach (int[] t in NpcMaterials.Plants())
            {
                string plain = NpcMaterials.Plain(t);
                if (plain.Length >= 3 && (w.Contains(plain) || (plain.EndsWith("s") && w.Contains(plain.Substring(0, plain.Length - 1)))))
                    return t;
            }
            if (!AnyHerb.IsMatch(w))
                return null;
            // Reason: which common plant "some herbs" turns out to be is theirs to choose - the same one for the same promise.
            List<int[]> common = NpcMaterials.Plants(true);
            return common.Count > 0 ? common[Mathf.Abs((p.Key + text).GetHashCode()) % common.Count] : null;
        }

        /// <summary>Where in their goods the thing set aside for this promise lies, or -1 (sold, eaten, never gathered).</summary>
        static int ReadyIndex(NpcProfile p, NpcPromise pr)
        {
            if (string.IsNullOrEmpty(pr.Ready))
                return -1;
            for (int i = 0; i < p.Goods.Count; i++)
                if (p.Goods[i] != null && p.Goods[i].Contains(":") && NpcGoods.NameOf(p.Goods[i]) == pr.Ready)
                    return i;
            return -1;
        }

        /// <summary>The goods index of a promised thing that lies ready (the one the words name, else the first), or -1.</summary>
        public static int ReadyAt(NpcProfile p, string words)
        {
            if (p == null || p.Promises == null)
                return -1;
            int first = -1;
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done || pr.By != "npc")
                    continue;
                int at = ReadyIndex(p, pr);
                if (at < 0)
                    continue;
                if (!string.IsNullOrEmpty(words) && NpcGoods.Shared(words, pr.Ready) > 0)
                    return at;
                if (first < 0)
                    first = at;
            }
            return string.IsNullOrEmpty(words) ? first : -1;
        }

        /// <summary>They hold a promised thing ready - handing it over is keeping their word, not a favour.</summary>
        public static bool Owes(NpcProfile p)
        {
            // Reason: when the AI judged the turn it must have said the person hands something over now.
            return ReadyAt(p, "") >= 0 && (!NpcMeaning.Judged || NpcMeaning.Now.GivesItem.Length > 0);
        }

        /// <summary>Prompt lines: what lies ready for the player, and how to hand it over.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p.Promises == null)
                return;
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done && pr.By == "npc" && ReadyIndex(p, pr) >= 0)
                    sb.Append("You HAVE READY what you promised the player (").Append(pr.Text).Append("): ").Append(pr.Ready)
                      .Append(". It is in your hands. When they are with you, give it now: action \"give_item\" and meaning.npc_hands_item \"")
                      .Append(pr.Ready).Append("\". It was promised, so it is given, not sold.\n");
        }

        /// <summary>Test help: when the person talked to gave no word in the live talk, one is spoken for them (said and recorded the real way).</summary>
        public static string TestEnsurePromise()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            if (p.Promises.Exists(x => !x.Done && x.By == "npc"))
                return "their own live promise stands";
            string say = "Very well, you have my word - I'll bring you a handful of clover tomorrow.";
            NpcProfileStore.AddChat(p, p.Name, say);
            NpcLongMemory.Apply(p, new NpcReply { FromAi = true, Say = say });
            return "no live promise, so one was spoken for them: " + say;
        }

        /// <summary>Test help ("-talkshot"): a day passes for the promises of the person talked to. Returns what they hold ready.</summary>
        public static string TestDayPasses()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            int today = NpcProfileStore.CurrentDay() + 1;
            var sb = new StringBuilder();
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done || pr.By != "npc")
                    continue;
                Day(p, pr, today);
                sb.Append(" [").Append(pr.Text).Append(" -> ").Append(string.IsNullOrEmpty(pr.Ready) ? "nothing to gather" : "ready: " + pr.Ready).Append("]");
            }
            var prompt = new StringBuilder();
            Describe(prompt, p);
            return (sb.Length > 0 ? sb.ToString() : " (no open promise)") + " | prompt: " + prompt.ToString().Replace('\n', ' ');
        }

        /// <summary>Test help: how the promises of the person talked to stand, and whether the player carries the thing.</summary>
        public static string TestState(string thing)
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            var sb = new StringBuilder();
            foreach (NpcPromise pr in p.Promises)
                if (pr.By == "npc")
                    sb.Append(" [").Append(pr.Text).Append(": ").Append(pr.Done ? pr.Outcome : "open").Append("]");
            var carried = NpcHandover.FindCarried(thing);
            sb.Append("; the player carries ").Append(carried != null ? carried.LongName : "no " + thing)
              .Append("; judged: ").Append(NpcMeaning.LastSeen).Append("; reliable ").Append(NpcSimStore.Life(p).Reliable);
            return sb.ToString();
        }
    }
}
