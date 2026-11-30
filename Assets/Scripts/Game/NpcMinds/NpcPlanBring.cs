// NPC Minds - bring tasks: "I can fetch a knife for you". When the player offers to bring someone a real kind of item
// and they do not refuse, it becomes a task like any quest: a shop in town that sells that kind is marked; once the
// player carries one, the marker moves to the person; handing it over completes it and the item is theirs to keep.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace NpcMinds
{
    public static class NpcPlanBring
    {
        public const string Verb = "bring";
        const RegexOptions I = RegexOptions.IgnoreCase;

        // Reason: "I can go and find one", "do you need me to get it for you" are offers too.
        static readonly Regex Offer = new Regex(@"\b(i\s+(can|could|will|shall|am\s+going\s+to)|let\s+me|i'?ll|(want|need|like)\s+me\s+to)\s+(go\s+(and\s+)?|come\s+and\s+)?(fetch|bring|get|buy|find|grab|fetsh)\b", I);
        static readonly Regex Refuse = new Regex(@"\b(no\s+need|no,?\s+thanks?|don'?t\s+(need|want|bother)|do\s+not\s+(need|want)|i\s+refuse|i\s+have\s+(one|my\s+own))\b", I);

        // Spoken kind -> name parts of the real items of that kind -> shops that sell it (town guide kind words).
        static readonly string[][] Kinds =
        {
            new[] { "knife|knives|dagger|daggers|shiv", "dagger|tanto", "weaponsmith pawnshop general store" },
            new[] { "sword|swords|saber|sabre|katana|blade", "sword|saber|katana|wakazashi|claymore", "weaponsmith pawnshop" },
            new[] { "axe|axes", "axe", "weaponsmith pawnshop" },
            new[] { "mace|hammer|flail|club", "mace|hammer|flail", "weaponsmith pawnshop" },
            new[] { "bow|bows", "bow", "weaponsmith pawnshop" },
            new[] { "arrow|arrows", "arrow", "weaponsmith general store" },
            new[] { "staff|staves", "staff", "weaponsmith general store" },
            new[] { "shield|buckler", "shield|buckler", "armorer pawnshop" },
            new[] { "helm|helmet", "helm", "armorer pawnshop" },
            new[] { "armour|armor|cuirass", "cuirass|armor|mail|plate", "armorer" },
            new[] { "torch|torches", "torch", "general store" },
            new[] { "lantern|lamp", "lantern", "general store" },
            new[] { "candle|candles", "candle", "general store" },
            new[] { "bandage|bandages", "bandage", "general store" },
            new[] { "cloak|cloaks", "cloak", "clothier general store" },
            new[] { "boots|shoes", "boots|shoes", "clothier" },
            new[] { "potion|potions", "potion", "alchemist" },
            new[] { "ring|rings", "ring", "jeweller pawnshop" },
            new[] { "amulet|necklace|torc", "amulet|torc|necklace", "jeweller pawnshop" },
        };

        static readonly Dictionary<string, int> wanted = new Dictionary<string, int>();   // npc key -> kind index named in talk
        static PlanStep toldHave;

        /// <summary>The kind a text names ("a knife", even "knofe"), or -1.</summary>
        public static int KindOf(string text)
        {
            if (string.IsNullOrEmpty(text))
                return -1;
            string t = text.ToLowerInvariant();
            for (int k = 0; k < Kinds.Length; k++)
                if (Regex.IsMatch(t, @"\b(" + Kinds[k][0] + @")\b"))
                    return k;
            foreach (Match m in Regex.Matches(t, @"[a-z]{4,}"))
                for (int k = 0; k < Kinds.Length; k++)
                    foreach (string w in Kinds[k][0].Split('|'))
                        if (w.Length >= 4 && w.Length == m.Value.Length && OneOff(w, m.Value))
                            return k;
            return -1;
        }

        /// <summary>Name parts of real items for a spoken word ("knife" -> dagger, tanto), or null.</summary>
        public static string[] Parts(string word)
        {
            int k = KindOf(word);
            return k >= 0 ? Kinds[k][1].Split('|') : null;
        }

        static bool OneOff(string a, string b)
        {
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i] && ++diff > 1)
                    return false;
            return diff == 1;
        }

        /// <summary>The player offered to bring this NPC an item they named (now or earlier in the talk), and they did not refuse.</summary>
        public static ActivePlan Offered(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || NpcPlan.Of(p.Key) != null)
                return null;
            int k = KindOf(playerLine);
            NpcMeaning m = NpcMeaning.Now;
            bool judged = NpcMeaning.Judged;
            bool asks = judged ? m.Player == NpcMeaning.Request || m.Player == NpcMeaning.Make || m.Player == NpcMeaning.Buy : Request.IsMatch(playerLine);
            // Reason: "bring items to create a new ring" names the ring to be made, and "can you make me a potion"
            // is what the player wants from the NPC - neither is something the NPC wants brought.
            if (k >= 0 && !MakeFor.IsMatch(playerLine) && !asks)
                wanted[p.Key] = k;
            // Reason: "where can I find her" asks a way - it is no offer to fetch anything. When judged, the player's
            // own offer counts once the NPC took it up (a deal the player proposed); without one they did not accept.
            bool words = Offer.IsMatch(playerLine) && !AskWay.IsMatch(playerLine) && !Refuse.IsMatch(r.Say ?? "");
            bool offered = judged ? m.Player == NpcMeaning.Offer && m.Deal.Length > 0 && m.DealBy != "npc" : words;
            // #region agent log
            if (offered || words)
                NpcHandover.Dbg("H48", "bring offer judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"judged\":" + NpcHandover.B(judged) + ",\"words\":" + NpcHandover.B(words) +
                    ",\"offered\":" + NpcHandover.B(offered) + ",\"deal\":" + NpcHandover.Q(m.Deal) + ",\"kind\":" + NpcHandover.B(wanted.ContainsKey(p.Key)) + "}");
            // #endregion
            if (!offered || !wanted.TryGetValue(p.Key, out k))
                return null;
            ActivePlan plan = For(p, k);
            string word = plan.Steps[0].Text;
            wanted.Remove(p.Key);
            // #region agent log
            NpcHandover.Dbg("H37", "bring task offered", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(word) + ",\"line\":" + NpcHandover.Q(playerLine) + "}");
            // #endregion
            return plan;
        }

        /// <summary>The task "bring this person a thing of kind k" (see KindOf), not started yet.</summary>
        public static ActivePlan For(NpcProfile p, int k)
        {
            string word = Kinds[k][0].Split('|')[0];
            var plan = new ActivePlan { Goal = "bring " + p.Name + " a " + word, Outcome = p.Name + " has a " + word + " of their own." };
            plan.Steps.Add(new PlanStep { Do = Verb, Who = Kinds[k][1], Text = word, Kind = Kinds[k][2] });
            return plan;
        }

        /// <summary>A fetch the AI wrote for a bought thing ("fetch a torch") becomes a bring step: the shop that sells it,
        /// then the person - a torch is never a herb hunt. True when the step was turned.</summary>
        static readonly Regex PeopleWords = new Regex(@"\b(watch\s*m[ae]n|the\s+watch|guards?|soldiers?|fighters?|warriors?|knights?|" +
            @"mercenar(y|ies)|hunters?|men|folk|friends?|helpers?|villagers?|neighbou?rs?|guild\s*mates?|townsfolk|people)\b", RegexOptions.IgnoreCase);

        /// <summary>A fetch of people ("find the watchmen and bring them") rallies helpers instead. True when it was turned.</summary>
        // Reason: "I'll fetch the watchmen" became a fetch step, no shop sells watchmen, and Prepare made it a hunt for
        // Yellow and Green Berries - the plan to fight the thieves turned into a herb errand with nobody to fight beside.
        public static bool ToRally(PlanStep s)
        {
            if (s == null || s.Done || !PeopleWords.IsMatch(s.Who + " " + s.Text) || NpcPlanFetch.IsPlantTask(s) || NpcMaterials.Speaks(s.Who + " " + s.Text))
                return false;
            Match m = PeopleWords.Match(s.Who + " " + s.Text);
            s.Do = "rally";
            s.Who = m.Value;
            if (s.Count <= 0)
                s.Count = 2;
            s.Place = "";
            s.Building = 0;
            return true;
        }

        public static bool FromFetch(PlanStep s)
        {
            if (s == null)
                return false;
            int k = KindOf(s.Who + " " + s.Text);
            // Reason: "make a healing potion" fetches herbs to brew one - that is not buying a potion; gems and silver
            // for a ring are things to find, and the ring is what gets made.
            if (k < 0 || Kinds[k][0].StartsWith("potion") || NpcMaterials.Speaks(s.Who + " " + s.Text) || MakeFor.IsMatch(s.Who + " " + s.Text))
                return false;
            s.Do = Verb;
            s.Text = Kinds[k][0].Split('|')[0];
            s.Who = Kinds[k][1];
            s.Kind = Kinds[k][2];
            s.Place = "";
            s.Building = 0;
            return true;
        }

        /// <summary>A saved "fetch a torch" that became a herb hunt turns into this shop task. True when it was turned.</summary>
        public static bool FromSavedFetch(ActivePlan plan, NpcProfile owner, PlanStep s)
        {
            // Reason: only a plain errand for a bought thing ("fetch a torch") - never herbs to make something with.
            if (s.Done || owner == null || !ErrandGoal.IsMatch(plan.Goal ?? ""))
                return false;
            string text = s.Text;
            s.Text = plan.Goal;
            if (!FromFetch(s))
            {
                s.Text = text;
                return false;
            }
            Prepare(plan, owner, s, new List<string>());
            NpcWaypoint.Forget("the herbs for " + plan.OwnerName.Split(' ')[0]);
            NpcProfileStore.MarkDirty();
            return true;
        }

        static readonly Regex ErrandGoal = new Regex(@"^\s*(fetch|bring|get|buy|find|grab)\b(?![^.]*\b(make|craft|brew|forge|sew|create|prepare|materials?|ingredients?|components?|gem\w*|metals?)\w*)", I);
        static readonly Regex Request = new Regex(@"\b(can|could|will|would)\s+(you|u)\b|\b(do|make|brew|craft|sell|give|get|fix|find)\s+(me|us)\b|\bdo\s+you\s+(have|sell|make|do)\b|\bi\s+(want|need)\b", I);
        static readonly Regex AskWay = new Regex(@"\b(where|how|when|what|which|why|who|whom)\b[^.!]*\bi\s+(can|could|will|shall|should|am\s+going\s+to)\b", I);
        static readonly Regex MakeFor = new Regex(@"\b(make|craft|forge|creat|brew|sew|materials?|ingredients?|components?)\w*", I);
        static readonly Regex WhereAsk = new Regex(@"\b(where|which\s+(shop|store)|who\s+sells|find|buy|get)\b", I);

        /// <summary>"Where can I find a torch / one?": the real shop of this town that sells that kind, for the prompt, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !WhereAsk.IsMatch(playerLine))
                return "";
            int k = MakeFor.IsMatch(playerLine) ? -1 : KindOf(playerLine);
            if (k < 0 && !wanted.TryGetValue(p.Key, out k))
            {
                ActivePlan plan = NpcPlan.Of(p.Key);
                PlanStep s = plan != null ? plan.Steps.Find(x => !x.Done && x.Do == Verb) : null;
                k = s != null ? KindOf(s.Text) : -1;
            }
            if (k < 0)
                return "";
            string name;
            int building = NpcTownGuide.FindPlace(Kinds[k][2], out name);
            string word = Kinds[k][0].Split('|')[0];
            return building != 0
                ? "\n(The truth the game knows: in this town " + name + " sells a " + word + ". Tell them that exact name and set show_way to \"" + name + "\" - it gets marked on their map. " + NpcBrain.GameTag + ")"
                : "\n(The truth the game knows: no shop in this town sells a " + word + ". Say so honestly; never point vaguely. " + NpcBrain.GameTag + ")";
        }

        public static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, List<string> notes)
        {
            string name;
            s.Building = NpcTownGuide.FindPlace(s.Kind, out name);
            s.Place = s.Building != 0 ? name : "";
            if (s.Building != 0)
                GameManager.Instance.PlayerGPS.DiscoverBuilding(s.Building);
            NoteHad(owner, s);
            notes.Add("Get a " + s.Text + (s.Place.Length > 0 ? " - " + s.Place + " sells them -" : "") + " and bring it to " + owner.Name + ".");
            // #region agent log
            NpcHandover.Dbg("H37", "bring prepared", "{\"shop\":" + NpcHandover.Q(s.Place) + ",\"parts\":" + NpcHandover.Q(s.Who) + "}");
            // #endregion
        }

        public static string Describe(PlanStep s, string owner)
        {
            return "bring " + owner + " a " + s.Text + (s.Place.Length > 0 ? " (" + s.Place + " sells them)" : "");
        }

        /// <summary>Marks the shop until the player carries one, then the person - as the way back of a quest.</summary>
        public static void Tick(ActivePlan plan, PlanStep s)
        {
            GameManager gm = GameManager.Instance;
            // Reason: the player may have handed it over before this step came up - what the person holds counts.
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            NoteHad(owner, s);
            if (owner != null)
                foreach (DaggerfallWorkshop.Game.Serialization.ItemData_v1 held in owner.Held)
                    if (held != null && Matches(held.shortName, s.Who) && !s.Had.Contains(held.uid))
                    {
                        if (s.Place.Length > 0)
                            NpcWaypoint.Forget(s.Place);
                        // #region agent log
                        NpcHandover.Dbg("H118", "bring already held", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"item\":" + NpcHandover.Q(held.shortName) + "}");
                        // #endregion
                        NpcPlan.Complete(plan, s, owner.Name + " already has the " + held.shortName + " you gave " + NpcRomance.Them(owner) + ".");
                        return;
                    }
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem have = Carried(s);
            if (have == null)
            {
                bool inShop = gm.PlayerEnterExit.IsPlayerInsideBuilding && gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey == s.Building;
                if (s.Building != 0 && !inShop && !NpcWaypoint.Has(s.Place))
                    NpcWaypoint.Set(s.Building, s.Place, true);
                return;
            }
            if (s.Place.Length > 0)
                NpcWaypoint.Forget(s.Place);
            if (toldHave != s)
            {
                toldHave = s;
                NpcHud.Say("You have " + have.LongName + ". Bring it to " + plan.OwnerName + " - say \"here, take this " + have.LongName.ToLowerInvariant() +
                           "\" or pick \"Give or sell an item...\".", 7f);
                // #region agent log
                NpcHandover.Dbg("H37", "bring carried", "{\"item\":" + NpcHandover.Q(have.LongName) + ",\"owner\":" + NpcHandover.Q(plan.OwnerName) + "}");
                // #endregion
            }
            if (!gm.PlayerEnterExit.IsPlayerInside)
                NpcJobs.MarkPerson(NpcProfileStore.FindByKey(plan.OwnerKey), gm.PlayerGPS);
        }

        /// <summary>An item really handed to the NPC: if it is what their bring task asked for, the task is done.</summary>
        public static void OnGiven(NpcProfile p, string itemName)
        {
            ActivePlan plan = p != null ? NpcPlan.Of(p.Key) : null;
            PlanStep s = plan != null && !plan.Waiting ? NpcPlan.Next(plan) : null;
            bool match = s != null && s.Do == Verb && Matches(itemName, s.Who);
            // Reason: an item handed over while an earlier step was still open was taken and then forgotten by the task.
            if (!match && plan != null)
            {
                s = plan.Steps.Find(x => !x.Done && !x.Skipped && x.Do == Verb && Matches(itemName, x.Who));
                match = s != null;
            }
            // #region agent log
            NpcHandover.Dbg("H37", "bring given", "{\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"item\":" + NpcHandover.Q(itemName) + ",\"match\":" + NpcHandover.B(match) + "}");
            // #endregion
            if (!match)
                return;
            NpcWaypoint.Forget(p.Name);
            // Reason: only the deal itself names what is made - older talk lines would make things nobody asked for.
            string made = NpcCraft.Made(p, plan.Goal + " " + plan.Outcome, itemName);
            plan.Paid |= made.Length > 0;
            NpcPlan.Complete(plan, s, "You gave " + p.Name + " the " + itemName + "." + made);
        }

        /// <summary>Records once which matching items the owner already holds, so only one handed over later counts.</summary>
        static void NoteHad(NpcProfile owner, PlanStep s)
        {
            if (owner == null || s.HadSet)
                return;
            // Reason: a knife they owned before the task is not one the player brought - counting it closed the task
            // with a gift that never happened. Older saves record this on their first tick, which errs the same way.
            s.HadSet = true;
            if (s.Had == null)
                s.Had = new List<ulong>();
            foreach (DaggerfallWorkshop.Game.Serialization.ItemData_v1 held in owner.Held)
                if (held != null && Matches(held.shortName, s.Who))
                    s.Had.Add(held.uid);
            // #region agent log
            NpcHandover.Dbg("H169", "bring had before", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"had\":" + s.Had.Count + "}");
            // #endregion
        }

        static bool Matches(string itemName, string parts)
        {
            string n = (itemName ?? "").ToLowerInvariant();
            foreach (string part in parts.Split('|'))
                if (part.Length > 0 && n.Contains(part))
                    return true;
            return false;
        }

        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Carried(PlanStep s)
        {
            DaggerfallWorkshop.Game.Items.ItemCollection items = GameManager.Instance.PlayerEntity.Items;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallWorkshop.Game.Items.DaggerfallUnityItem it = items.GetItem(i);
                if (it != null && !it.IsEquipped && !it.IsQuestItem && Matches(it.LongName, s.Who))
                    return it;
            }
            return null;
        }

        public static void Reset()
        {
            wanted.Clear();
            toldHave = null;
        }
    }
}
