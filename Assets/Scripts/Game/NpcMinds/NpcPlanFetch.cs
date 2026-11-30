// NPC Minds - fetch tasks: "bring me some herbs and I will sell you the torch for less". The PLAYER goes: real plant
// ingredients lie in a real pile out on open ground, marked with a guide marker; the player brings them back and
// hands them over, and the NPC keeps their word (a real discount on their shop prices for a week).
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static partial class NpcPlanFetch
    {
        public const string Verb = "fetch";
        const int MaxKinds = 3, FetchDays = 3, DiscountPercent = 20, DiscountDays = 7;
        const float MinMetres = 45f, MaxMetres = 90f;

        static readonly Regex PlantWords = new Regex(@"\b(herb\w*|plant\w*|flower\w*|berr(y|ies)|roots?|leaf|leaves|mushroom\w*|ingredient\w*|" +
            @"petals?|moss|weeds?|grains?|lavender|ginseng|nightshade|roses?|popp(y|ies)|aloe|clover|twigs?|branch\w*|bamboo|figs?|cactus|palm)\b", RegexOptions.IgnoreCase);
        static readonly Regex Discount = new Regex(@"\b(discount\w*|cheaper|lower\s+(the\s+)?price|less\s+gold|for\s+(only\s+)?\d+\s*(gold|coins?|septims?)|off\s+the\s+price)\b", RegexOptions.IgnoreCase);
        const int DealLines = 6;
        static readonly Regex HandWords = new Regex(@"\b(here|take|brought|bring|got|have|found|gathered|give|giving|hand\w*)\b", RegexOptions.IgnoreCase);
        // Reason: "should I bring the herbs?", "I haven't found them yet", "I'll bring them later" talk about a hand-in,
        // they are not one - the items stay in the pack unless the line plainly offers them.
        static readonly Regex NotHanding = new Regex(@"\?|\b(not|never|yet|no|where|how|should|shall|could|can|will|later|tomorrow|soon|when)\b|n't\b|\bi'll\b", RegexOptions.IgnoreCase);
        static readonly Regex PlainOffer = new Regex(@"\b(here\s+(you\s+go|they\s+are|it\s+is|are|is)|take\s+(them|it|these|this|those)|i\s+(brought|have\s+brought|got)\s+(you|them|it|the|your|what))\b", RegexOptions.IgnoreCase);

        static DaggerfallLoot pile;
        static PlanStep pileFor;
        static PlanStep toldHave;

        /// <summary>A step that asks for plants: a fetch for the player, never an errand where the NPC brings "people".</summary>
        public static bool IsPlantTask(PlanStep s)
        {
            return s != null && PlantWords.IsMatch(s.Who + " " + s.Text);
        }

        /// <summary>
        /// Rewrites a planner plan around a fetch: a plant errand becomes the player's fetch, and the steps that made
        /// no sense with it (the owner paying himself, meeting at his own shop) go.
        /// </summary>
        public static void Shape(ActivePlan plan, NpcProfile owner)
        {
            if (plan == null || owner == null)
                return;
            bool fetch = false;
            PlanStep first = null;
            // Reason: "warn Barborya" with "I'll gather my tools and herbs first" became a herb hunt and the warning was
            // lost; herbs in passing only make a fetch when the goal is about them or nothing else is to be done.
            string aim = plan.Goal + " " + plan.Outcome;
            bool aimed = PlantWords.IsMatch(aim) || NpcMaterials.Speaks(aim) ||
                         !plan.Steps.Exists(x => x.Do == "tell" || x.Do == "accuse" || x.Do == "give" || x.Do == "fight" || x.Do == "talk" || x.Do == NpcPlanAct.Verb);
            foreach (PlanStep s in plan.Steps)
            {
                // Reason: gems, metals, creature parts are found like herbs - real items, never a shop for "gemstones".
                bool things = aimed && (IsPlantTask(s) || NpcMaterials.Speaks(s.Who + " " + s.Text));
                if (s.Do == "errand" && things)
                {
                    s.Do = Verb;
                    s.Place = "";
                    s.Building = 0;
                    s.AtMinute = -1;
                }
                if (s.Do == Verb && !things && NpcPlanBring.ToRally(s))
                    continue;
                if (s.Do == Verb && !things)
                    NpcPlanBring.FromFetch(s);
                if (s.Do != Verb || s.Done || Items(s).Count > 0)
                    continue;
                // Reason: "find gemstones", then "find silver" is one list of things to bring, not two hunts.
                if (first == null)
                    first = s;
                else
                {
                    first.Who += ", " + s.Who;
                    first.Text += " " + s.Text;
                    first.Count += s.Count;
                    s.Done = true;
                    s.Do = "merged";
                }
            }
            plan.Steps.RemoveAll(s => s.Do == "merged");
            fetch = plan.Steps.Exists(s => s.Do == Verb);
            plan.Steps.RemoveAll(s => s.Do == "give" && NpcProfileStore.Clip(s.Name, 40) == owner.Name);
            string goal = (plan.Goal + " " + plan.Outcome).ToLowerInvariant();
            // Reason: the things are placed near this town - a trip elsewhere, or bringing the very thing to be made, makes no sense.
            if (fetch)
                plan.Steps.RemoveAll(s => !s.Done && (s.Do == "meet" || s.Do == "errand" || s.Do == "follow" || s.Do == "go" ||
                    (s.Do == NpcPlanBring.Verb && s.Text.Length > 2 && Regex.IsMatch(goal, @"\b(craft\w*|make|forge\w*|creat\w*|brew\w*|new)\b[^.]*\b" + Regex.Escape(s.Text.ToLowerInvariant())))));
            // #region agent log
            NpcHandover.Dbg("H17", "fetch shape", "{\"fetch\":" + NpcHandover.B(fetch) + ",\"steps\":" + NpcHandover.Q(NpcPlan.Steps(plan)) + "}");
            // #endregion
        }
        /// <summary>A saved plant errand from before fetch steps existed becomes a fetch; the owner is home again.</summary>
        public static bool Upgrade(ActivePlan plan, PlanStep s)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (s.Do == Verb && !PlantWords.IsMatch(plan.Goal ?? "") && NpcPlanBring.FromSavedFetch(plan, owner, s))
                return true;
            if (s.Do != "errand" || !IsPlantTask(s))
                return false;
            Shape(plan, owner);
            Prepare(plan, owner, s, new List<string>());
            plan.PartyAway = false;
            plan.OwnerComes = false;
            if (owner != null && owner.Status == "with_player")
            {
                owner.Status = "home";
                owner.AwayPlace = "";
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            NpcHud.Say("Plan with " + plan.OwnerName + ": " + NpcPlan.Describe(s) + ".", 6f);
            return true;
        }

        /// <summary>Picks the real items: plants named in the talk when Daggerfall has them, otherwise common ones.</summary>
        public static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, List<string> notes)
        {
            s.Do = Verb;
            if (Items(s).Count == 0)
            {
                // Reason: the things the NPC was told to name in talk are the ones the task asks for.
                int spoken = NpcMaterials.CountNamed(s.Who + " " + s.Text, MaxKinds);
                int want = Mathf.Clamp(spoken > 0 ? spoken : s.Count <= 0 ? 2 : s.Count, 1, MaxKinds);
                string[] c = NpcHerbChoice.Choose(owner, s.Who + " " + s.Text, want);
                NpcHerbChoice.Used(owner);
                s.Kind = c[0];
                s.Who = c[1];
                s.Count = s.Kind.Split(',').Length;
            }
            plan.UntilMinute = Mathf.Max(plan.UntilMinute, NpcProfileStore.CurrentMinute() + FetchDays * 1440);
            bool plants = Items(s).TrueForAll(NpcMaterials.IsPlant);
            notes.Add("Find " + s.Who + " - they " + (plants ? "grow" : "lie") + " out in the open near town, follow the marker once you are outside - and bring them to " + plan.OwnerName + ".");
            // Reason: the talk history must name the real items, or the NPC keeps asking for the things first spoken of.
            if (owner != null)
                NpcProfileStore.AddChat(owner, "Game note", "The " + (plants ? "herbs" : "things") + " to bring are " + s.Who + " (real Daggerfall " + (plants ? "plants" : "items") + ") - one of each.");
            // #region agent log
            NpcHandover.Dbg("H17", "fetch prepare", "{\"owner\":" + NpcHandover.Q(plan.OwnerName) + ",\"items\":" + NpcHandover.Q(s.Who) + ",\"kinds\":" + NpcHandover.Q(s.Kind) + "}");
            // #endregion
        }

        public static string Describe(PlanStep s, string owner)
        {
            int given = Delivered(s).Count, all = Items(s).Count;
            return "find " + (s.Who.Length > 0 ? s.Who : "the herbs") + " and bring them to " + owner +
                   (given > 0 ? " (" + given + " of " + all + " given; still needed: " + Names(Outstanding(s)) + ")" : "");
        }

        /// <summary>Keeps the pile out there and marked while the player still lacks something.</summary>
        public static void Tick(ActivePlan plan, PlanStep s)
        {
            GameManager gm = GameManager.Instance;
            string label = (Items(s).TrueForAll(NpcMaterials.IsPlant) ? "the herbs for " : "the things for ") + plan.OwnerName.Split(' ')[0];
            if (!HasAll(s) && s.Left == 1 && !InWagon(s))
            {
                Lost(plan, s);
                return;
            }
            if (HasAll(s))
            {
                // Reason: once the player held everything, losing it (sold, dropped) fails the task - Left marks "had it all".
                s.Left = 1;
                NpcWaypoint.Forget(label);
                if (toldHave != s)
                {
                    toldHave = s;
                    NpcHud.Say("You have " + Names(Outstanding(s)) + ". Bring them to " + plan.OwnerName +
                                            " - say \"here are the items you asked for\" or pick \"Give or sell an item...\".", 7f);
                }
                // Reason: the way back marks the owner where they really are - street folk walking outside, not an empty house.
                if (!gm.PlayerEnterExit.IsPlayerInside)
                    NpcJobs.MarkPerson(NpcProfileStore.FindByKey(plan.OwnerKey), gm.PlayerGPS);
                return;
            }
            if (gm.PlayerEnterExit.IsPlayerInside || !gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerGPS.CurrentLocation.Name != plan.Town)
                return;
            if (pile == null || pileFor != s)
            {
                pile = Spawn(s);
                pileFor = s;
            }
            if (pile != null && !NpcWaypoint.Has(label))
                NpcWaypoint.SetPerson(pile.transform, label, true);
        }

        /// <summary>The open fetch this NPC is waiting on, or null.</summary>
        public static PlanStep OpenFor(NpcProfile p)
        {
            ActivePlan plan = p != null ? NpcPlan.Of(p.Key) : null;
            PlanStep s = plan != null && !plan.Waiting ? NpcPlan.Next(plan) : null;
            return s != null && s.Do == Verb ? s : null;
        }

        /// <summary>Requested items still owed that the player carries now (for the give list).</summary>
        public static List<string> CarriedOwed(NpcProfile p)
        {
            var names = new List<string>();
            PlanStep s = OpenFor(p);
            if (s == null)
                return names;
            var items = GameManager.Instance.PlayerEntity.Items;
            foreach (int[] t in Outstanding(s))
                if (items.Contains((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]))
                    names.Add(NpcMaterials.Name(t));
            return names;
        }

        /// <summary>A new talk turn begins: nothing was handed over in it yet.</summary>
        public static void NewTurn()
        {
            handledKey = null;
            pendingNote = "";
        }

        /// <summary>This turn's line was a hand-in for the fetch (settled here, not by the general handover check).</summary>
        public static bool HandledNow(NpcProfile p)
        {
            return p != null && handledKey == p.Key;
        }

        /// <summary>The talk-window line for this turn's hand-in, once (after the reply: also a hand-in only the AI saw).</summary>
        public static string Note(NpcProfile p)
        {
            if (!HandledNow(p))
                return JudgedHandIn(p);
            string n = pendingNote;
            pendingNote = "";
            return n;
        }

        /// <summary>
        /// Before the AI answers: a line handing over requested items takes exactly those (one of each, only what is
        /// still owed) out of the pack, so the reply already knows what really arrived. Returns the prompt truth, or "".
        /// </summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            PlanStep s = OpenFor(p);
            if (s == null)
            {
                int purged = p.Memories.RemoveAll(m => Stale(p, m));
                // #region agent log
                if (purged > 0)
                    NpcHandover.Dbg("H22", "stale need memories purged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"purged\":" + purged + "}");
                // #endregion
            }
            string line = playerLine ?? "";
            if (s == null || !HandWords.IsMatch(line) || (NotHanding.IsMatch(line) && !PlainOffer.IsMatch(line)))
                return "";
            List<int[]> owed = Outstanding(s);
            var named = owed.FindAll(t => Names(line, t));
            bool generic = AllWords.IsMatch(line);
            if (named.Count == 0 && !generic)
                return "";
            List<int[]> targets = named.Count > 0 ? named : owed;
            List<int[]> given = TakeOwed(p, s, targets);
            handledKey = p.Key;
            ActivePlan plan = NpcPlan.Of(p.Key);
            List<int[]> left = Outstanding(s);
            // #region agent log
            NpcHandover.Dbg("H19", "fetch hand-in", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"line\":" + NpcHandover.Q(line) + ",\"named\":" + named.Count +
                ",\"generic\":" + NpcHandover.B(generic) + ",\"given\":" + NpcHandover.Q(Names(given)) + ",\"left\":" + NpcHandover.Q(Names(left)) + "}");
            // #endregion
            if (given.Count == 0)
            {
                pendingNote = "(You carry none of what " + p.Name + " asked for. Still needed: " + Names(left) + ".)";
                return "\n(The truth the game knows: if the stranger means to hand over the items you asked for, they carry none of them - nothing changed hands. " +
                       "Still needed: " + Names(left) + ". Say so plainly. " + NpcBrain.GameTag + ")";
            }
            if (left.Count > 0)
            {
                pendingNote = "(You hand over " + Names(given) + ". " + p.Name + " still waits for: " + Names(left) + ".)";
                NpcProfileStore.AddChat(p, "Game note", "The stranger handed over " + Names(given) + ". Still needed: " + Names(left) + ".");
                return "\n(The truth the game knows: the stranger really handed you " + Names(given) + " just now - you hold them. Thank them. " +
                       "You still wait for " + Names(left) + " before the deal is done; say so. " + NpcBrain.GameTag + ")";
            }
            string reward = Finish(p, plan, s);
            pendingNote = "(You hand over " + Names(given) + ". That is everything " + p.Name + " asked for." + reward + ")";
            return "\n(The truth the game knows: the stranger really handed you " + Names(given) + " just now. With that you have ALL you asked for (" + s.Who +
                   ") - the deal is DONE. Thank them warmly" + (p.Discount > 0 && reward.Contains("% off") ? " and keep your word: from now on your wares cost them " + DiscountPercent + "% less" : "") +
                   (reward.Contains(" gives you ") ? ". You have ALREADY made the remedy and handed it to them just now - say so; never say you still have to prepare it or go anywhere" : "") +
                   ". Never say you are still waiting. " + NpcBrain.GameTag + ")";
        }

        static readonly Regex AllWords = new Regex(@"\b(all|everything|them|these|those|items?|things|herbs?|plants?|flowers?|ingredients?|what\s+you\s+(asked|wanted|requested|needed)|requested|order)\b", RegexOptions.IgnoreCase);

        static string handledKey, pendingNote = "";

        static readonly Regex StaleNeed = new Regex(@"\b(still\s+)?(needs?|requires?|waiting\s+for|waits\s+for)\b[^.]*\b(finali[sz]e|complete|seal|close|herbs?)\b", RegexOptions.IgnoreCase);
        const string DoneMemory = "brought me everything I asked for";

        /// <summary>
        /// True for a note that this NPC still needs items for a herb deal that is already done (no fetch open, and
        /// the delivery is remembered) - such notes made him ask again for herbs he already got.
        /// </summary>
        public static bool Stale(NpcProfile p, string memory)
        {
            if (p == null || string.IsNullOrEmpty(memory) || memory.Contains(DoneMemory) || !StaleNeed.IsMatch(memory) || OpenFor(p) != null)
                return false;
            return p.Memories.Exists(m => m.Contains(DoneMemory));
        }

        /// <summary>All requested items are in: the step completes, the promised reward is paid, stale beliefs go.</summary>
        static string Finish(NpcProfile p, ActivePlan plan, PlanStep s)
        {
            NpcWaypoint.Forget("the herbs for " + plan.OwnerName.Split(' ')[0]);
            NpcWaypoint.Forget("the things for " + plan.OwnerName.Split(' ')[0]);
            NpcWaypoint.Forget(plan.OwnerName);
            p.Disposition = Mathf.Min(100, p.Disposition + 5);
            // Reason: earlier turns may have left "got nothing" / "still waiting for the herbs" - they are false now.
            p.Memories.RemoveAll(m => Regex.IsMatch(m, @"nothing at all|still waiting|waiting for the|eager to see the|hopes to hear about the", RegexOptions.IgnoreCase));
            NpcProfileStore.AddMemory(p, "The stranger brought me everything I asked for (" + s.Who + "). Our deal is done.");
            string reward = "";
            // Reason: only a discount promised in this deal counts - the plan's goal/outcome or the last lines of the talk.
            int from = Mathf.Max(0, p.Chat.Count - DealLines);
            string deal = plan.Goal + " " + plan.Outcome + " " + string.Join(" ", p.Chat.GetRange(from, p.Chat.Count - from).ToArray());
            if (Discount.IsMatch(deal))
            {
                p.Discount = DiscountPercent;
                p.DiscountUntilDay = NpcWorldStore.Today() + DiscountDays;
                NpcProfileStore.AddMemory(p, "I promised the stranger " + DiscountPercent + "% off my prices for a week, and I keep my word.");
                reward = " " + p.Name + " keeps the bargain: " + DiscountPercent + "% off all " + (p.Gender == "Female" ? "her" : "his") + " wares for " + DiscountDays + " days.";
            }
            reward += NpcRemedy.AfterDeal(p, plan, s.Who, deal);
            NpcProfileStore.AddChat(p, "Game note", "The stranger handed over all of " + s.Who + ". The deal is done." + reward);
            NpcPlan.Complete(plan, s, "You gave " + p.Name + " " + s.Who + "." + reward);
            // #region agent log
            NpcHandover.Dbg("H17", "fetch delivered", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"discount\":" + p.Discount + "}");
            // #endregion
            return reward;
        }


        /// <summary>Prompt words for the owner while the fetch is open.</summary>
        public static void Situation(StringBuilder sb, ActivePlan plan)
        {
            PlanStep s = NpcPlan.Next(plan);
            if (s == null || s.Do != Verb)
                return;
            List<int[]> given = Items(s).FindAll(t => Delivered(s).Contains(t[0] + ":" + t[1]));
            sb.Append("The player must bring you these real items: ").Append(s.Who).Append(" (only these - never ask for lavender, other herbs or anything else). ")
              .Append(given.Count > 0 ? "They already handed you " + Names(given) + ". Still owed: " + Names(Outstanding(s)) + ". " : "")
              .Append(HasAll(s) ? "The player carries the rest now - they only have to hand it over. " : "")
              .Append("Only a game line says what was handed over; you wait here and never go yourself. ");
        }

        /// <summary>The plan ended or was given up: its pile leaves the world and nobody its steps named stays marked.</summary>
        public static void Drop(ActivePlan plan)
        {
            NpcWaypoint.Forget("the herbs for " + plan.OwnerName.Split(' ')[0]);
            NpcWaypoint.Forget("the things for " + plan.OwnerName.Split(' ')[0]);
            foreach (PlanStep st in plan.Steps)
            {
                NpcWaypoint.Forget(st.Who);
                if (pileFor == st && pile != null)
                {
                    UnityEngine.Object.Destroy(pile.gameObject);
                    pile = null;
                    pileFor = null;
                }
            }
        }

        /// <summary>Clears the pile when a save is loaded (the plan's step objects are new).</summary>
        public static void Reset()
        {
            pile = null;
            pileFor = null;
            toldHave = null;
            NewTurn();
        }

        // ------------------------------------------------------------------ helpers

        static List<string> Delivered(PlanStep s)
        {
            var list = new List<string>();
            foreach (string k in s.Title.Split(','))
                if (k.Contains(":"))
                    list.Add(k);
            return list;
        }

        /// <summary>Requested items not handed over yet.</summary>
        static List<int[]> Outstanding(PlanStep s)
        {
            List<string> done = Delivered(s);
            return Items(s).FindAll(t => !done.Contains(t[0] + ":" + t[1]));
        }

        static string Names(List<int[]> list)
        {
            var n = new List<string>();
            foreach (int[] t in list)
                n.Add(NpcMaterials.Name(t));
            return n.Count > 0 ? string.Join(", ", n.ToArray()) : "nothing";
        }

        /// <summary>The line names this item ("root tendrils", "the pine branch", "red flower").</summary>
        static bool Names(string line, int[] t)
        {
            string n = NpcMaterials.Name(t).ToLowerInvariant();
            string l = line.ToLowerInvariant();
            if (l.Contains(n) || (n.EndsWith("s") && l.Contains(n.Substring(0, n.Length - 1))))
                return true;
            foreach (string w in n.Split(' '))
                if (w.Length > 4 && Regex.IsMatch(l, @"\b" + Regex.Escape(w.TrimEnd('s'))))
                    return true;
            return false;
        }

        /// <summary>The player carries every item still owed.</summary>
        static bool HasAll(PlanStep s)
        {
            var items = GameManager.Instance.PlayerEntity.Items;
            List<int[]> wanted = Outstanding(s);
            if (wanted.Count == 0)
                return false;
            foreach (int[] t in wanted)
                if (!items.Contains((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]))
                    return false;
            return true;
        }

        static List<int[]> Items(PlanStep s)
        {
            var list = new List<int[]>();
            foreach (string part in s.Kind.Split(','))
            {
                string[] f = part.Split(':');
                int g, i;
                if (f.Length == 2 && int.TryParse(f[0], out g) && int.TryParse(f[1], out i))
                    list.Add(new[] { g, i });
            }
            return list;
        }

        /// <summary>A pile of the missing items on open ground a short walk away (never on a roof).</summary>
        static DaggerfallLoot Spawn(PlanStep s)
        {
            GameManager gm = GameManager.Instance;
            Vector3 me = gm.PlayerObject.transform.position;
            Vector3 spot = Vector3.zero;
            bool found = false;
            for (int tries = 0; tries < 16 && !found; tries++)
            {
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(MinMetres, MaxMetres);
                RaycastHit hit;
                if (Physics.Raycast(me + new Vector3(dir.x, 80f, dir.y), Vector3.down, out hit, 200f) && hit.collider is TerrainCollider)
                {
                    spot = hit.point;
                    found = true;
                }
            }
            // #region agent log
            NpcHandover.Dbg("H23", "fetch spawn", "{\"found\":" + NpcHandover.B(found) + ",\"items\":" + NpcHandover.Q(s.Who) + ",\"dist\":" + Mathf.RoundToInt((spot - me).magnitude) + ",\"dy\":" + Mathf.RoundToInt(spot.y - me.y) + "}");
            // #endregion
            if (!found)
                return null;
            DaggerfallLoot loot = GameObjectHelper.CreateDroppedLootContainer(gm.PlayerObject, DaggerfallUnity.NextUID);
            loot.transform.position = spot;
            loot.playerOwned = false;
            foreach (int[] t in Outstanding(s))
                if (!gm.PlayerEntity.Items.Contains((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]))
                    loot.Items.AddItem(DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]));
            return loot;
        }
    }
}
