// NPC Minds - plan steps that act on other people: report someone to the watch (who really investigate), pass word
// to someone, give gold. Also repairs steps that point at a place the town does not have.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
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
    public static class NpcPlanDeeds
    {
        const int AccuseMinutes = 60, TellMinutes = 30, JailDays = 2, MaxFine = 25;
        static readonly Regex GuiltWords = new Regex(@"\b(poison\w*|stole|steal\w*|sabotag\w*|kill\w*|murder\w*|rob\w*|attack\w*|burn\w*|cheat\w*|threat\w*)\b", RegexOptions.IgnoreCase);

        static readonly Regex ReportWords = new Regex(
            @"\b(inform|tell|warn|report|alert|notify)\b[^.?!]{0,40}\b(guards?|watch|captain)\b|\b(arrest|accuse|turn\s+\w+\s+in)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex WatchPlace = new Regex(@"\b(guards?|watch|tower|barracks|garrison|station|guardhouse)\b", RegexOptions.IgnoreCase);
        static readonly Regex OpenAir = new Regex(@"\b(here|streets?|town|square|outside|road|gates?|market|farms?|fields?|woods|forest|hills|river|lake|meadows?|pastures?|countryside)\b", RegexOptions.IgnoreCase);
        /// <summary>A place out in the open (the market, the farms) that needs no building.</summary>
        public static bool Outdoors(string place)
        {
            return !WatchPlace.IsMatch(place ?? "") && OpenAir.IsMatch(place ?? "");
        }

        public static bool Handles(string verb)
        {
            return verb == "accuse" || verb == "tell" || verb == "give";
        }

        public static string Describe(PlanStep s)
        {
            switch (s.Do)
            {
                case "accuse":
                    // Reason: the player sees that the watch is on it and when to expect word, not a step that seems stuck.
                    int left = s.AtMinute - NpcProfileStore.CurrentMinute();
                    return "report " + s.Name + " to the watch" + (s.AtMinute >= 0 && left > 0 ? " (the watch looks into it - word in about " + Mathf.Max(5, left) + " min)" : "");
                case "tell": return "pass word to " + s.Name;
                case "give": return "give " + Mathf.Max(1, s.Count) + " gold" + (s.Name.Length > 0 ? " to " + s.Name : "");
                case NpcPlanAct.Verb: return NpcPlanAct.Describe(s);
                default: return s.Do;
            }
        }

        // ------------------------------------------------------------------ building the plan
        /// <summary>
        /// "Let's tell the guards about Chrystyn": the AI often writes only "guards" or an errand to a made-up watch house.
        /// The plan gets a real accusation of the person named, which the watch then investigates.
        /// </summary>
        public static void Infer(ActivePlan plan, NpcProfile owner, string words)
        {
            if (plan.Steps.Exists(s => s.Do == "accuse"))
                return;
            var text = new System.Text.StringBuilder(plan.Goal).Append(' ').Append(words);
            foreach (PlanStep s in plan.Steps)
                text.Append(' ').Append(s.Text).Append(' ').Append(s.Place);
            string all = text.ToString();
            if (!ReportWords.IsMatch(all))
                return;
            NpcProfile target = Named(owner.Region, owner.Town, all, owner.Key);
            if (target == null)
                return;
            if (!plan.Steps.Exists(s => s.Do == "fight"))
                plan.Steps.RemoveAll(s => s.Do == "guards");
            int at = plan.Steps.FindIndex(s => s.Do == "report");
            plan.Steps.Insert(at >= 0 ? at : plan.Steps.Count,
                new PlanStep { Do = "accuse", Name = target.Name, Text = NpcProfileStore.Clip(plan.Goal, 80) });
        }

        /// <summary>
        /// Steps that cannot happen as written: "talk to the guards" (nobody of that name) becomes the watch joining in,
        /// talk to someone unknown is dropped, and a go step to the building the player already stands in is dropped.
        /// </summary>
        public static void Repair(ActivePlan plan, NpcProfile owner)
        {
            string inside = InsideName();
            for (int i = plan.Steps.Count - 1; i >= 0; i--)
            {
                PlanStep s = plan.Steps[i];
                if ((s.Do == "talk" || s.Do == "tell" || s.Do == "accuse") &&
                    NpcProfileStore.FindByName(owner.Region, owner.Town, s.Name) == null && Named(owner.Region, owner.Town, s.Name, owner.Key) == null)
                {
                    if (WatchPlace.IsMatch(s.Name) && !plan.Steps.Exists(x => x.Do == "guards"))
                    {
                        s.Do = "guards";
                        s.Name = "";
                    }
                    else
                        plan.Steps.RemoveAt(i);
                }
                else if (s.Do == "go" && inside.Length > 0 && SamePlace(s.Place, inside))
                    plan.Steps.RemoveAt(i);
                else if (s.Do == "go" && i + 1 < plan.Steps.Count && NpcPlanTalk.Elsewhere(plan.Steps[i + 1], s.Place, owner))
                    plan.Steps.RemoveAt(i);
            }
        }

        /// <summary>The plan does something: not just "come along" and "report back" (that is a walk together, not a plan).</summary>
        public static bool Real(ActivePlan plan)
        {
            return plan != null && plan.Steps.Exists(s => s.Do != "report" && s.Do != "follow");
        }

        static string InsideName()
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            return pee.IsPlayerInsideBuilding && !string.IsNullOrEmpty(pee.BuildingDiscoveryData.displayName) ? pee.BuildingDiscoveryData.displayName : "";
        }

        public static bool SamePlace(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            a = a.ToLowerInvariant().Replace("the ", "").Trim();
            b = b.ToLowerInvariant().Replace("the ", "").Trim();
            return a.Length > 2 && (a.Contains(b) || b.Contains(a));
        }

        public static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, List<string> notes)
        {
            if (s.Do == NpcPlanFetch.Verb) { NpcPlanFetch.Prepare(plan, owner, s, notes); return; }
            if (s.Do == NpcPersuade.Verb) { NpcPersuade.Prepare(plan, owner, s, notes); return; }
            if (s.Do == NpcPlanBring.Verb) { NpcPlanBring.Prepare(plan, owner, s, notes); return; }
            if (s.Do == NpcPlanAct.Verb)
            {
                NpcPlanAct.Prepare(plan, owner, s, notes);
                return;
            }
            if (s.Do == "talk")
            {
                string where = PlaceTalk(plan, s);
                if (where.Length > 0)
                    notes.Add(where);
                return;
            }
            if (!Handles(s.Do))
                return;
            s.AtMinute = -1;
            if (s.Do == "give")
            {
                s.Count = Mathf.Clamp(s.Count <= 0 ? 10 : s.Count, 1, Mathf.Max(1, owner.Gold));
                return;
            }
            NpcProfile target = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name) ??
                                Named(plan.Region, plan.Town, s.Name + " " + s.Text, owner.Key);
            if (target == null)
            {
                notes.Add("Nobody called " + (s.Name.Length > 0 ? s.Name : "that") + " is known in " + plan.Town + ".");
                s.Done = s.Skipped = true;
                return;
            }
            s.Name = target.Name;
        }

        /// <summary>A go / fight / meet / errand step whose place the town does not have.</summary>
        public static void Unplaced(ActivePlan plan, PlanStep s, List<string> notes)
        {
            string wanted = s.Place;
            bool watch = WatchPlace.IsMatch(wanted);
            if (!watch && OpenAir.IsMatch(wanted))
                return;
            switch (s.Do)
            {
                case "errand":
                    if (!NpcPlanReach.ToPerson(s))
                        s.Place = watch ? "the watch patrols" : "around town";
                    break;
                case "meet":
                    string tavern;
                    s.Building = NpcRomance.FindTavern(null, out tavern);
                    s.Place = tavern;
                    // Reason: "meet at Gothway Garden" in Gothway Garden read "There is no Gothway Garden in Gothway Garden", and
                    // "meet at the Woodwing Graveyard" read "There is no The Woodwing Graveyard" though it is a real graveyard nearby.
                    string outside = NpcWorldPlaces.OutsideTown(wanted, plan.Town);
                    notes.Add(string.Equals(wanted.Trim(), plan.Town, System.StringComparison.OrdinalIgnoreCase)
                        ? "You meet at " + tavern + " in " + plan.Town + "."
                        : outside != null ? outside.TrimEnd('.') + " - you meet at " + tavern + " in town instead."
                        : "There is no " + NpcPlanWatch.NoThe(wanted) + " in " + plan.Town + " - you meet at " + tavern + " instead.");
                    break;
                case "go":
                    s.Done = s.Skipped = true;
                    // Reason: "go to Barborya Wicksly" names a person, not a place - "There is no Barborya Wicksly" was false.
                    if (NpcProfileStore.FindByName(plan.Region, plan.Town, wanted) != null)
                        break;
                    // Reason: a real dungeon of the region is outside town, not missing - "There is no Privateer's Hold" was false.
                    notes.Add(watch ? "There is no guard tower in " + plan.Town + " - the watch patrols the streets."
                                    : NpcWorldPlaces.OutsideTown(wanted, plan.Town) ?? "There is no " + NpcPlanWatch.NoThe(wanted) + " in " + plan.Town + ".");
                    break;
                default:
                    s.Place = "";
                    break;
            }
        }

        // ------------------------------------------------------------------ running

        public static void Tick(ActivePlan plan, PlanStep s)
        {
            if (s.Do == NpcPlanFetch.Verb) { NpcPlanFetch.Tick(plan, s); return; }
            if (s.Do == NpcPlanBring.Verb) { NpcPlanBring.Tick(plan, s); return; }
            if (s.Do == NpcPlanAct.Verb)
            {
                NpcPlanAct.Tick(plan, s);
                return;
            }
            if (!Handles(s.Do))
                return;
            int now = NpcProfileStore.CurrentMinute();
            if (s.AtMinute < 0)
            {
                s.AtMinute = now + (s.Do == "accuse" ? AccuseMinutes : s.Do == "tell" ? TellMinutes : 0);
                NpcWorldStore.MarkDirty();
            }
            // Reason: with the owner beside the player and the watch standing right there, they tell them now -
            // nobody needs to go looking for a patrol.
            if (s.Do == "accuse" && plan.OwnerComes && now < s.AtMinute && GuardsNear(15f) > 0)
                s.AtMinute = now;
            // Reason: a member of the watch is the watch - reporting to them is done the moment they agree.
            NpcProfile owner0 = s.Do == "accuse" && now < s.AtMinute ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
            if (owner0 != null && owner0.Occupation == "guard")
                s.AtMinute = now;
            if (now < s.AtMinute)
                return;
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
            string hud;
            switch (s.Do)
            {
                case "accuse": hud = Accuse(plan, owner, s, town); break;
                case "tell": hud = NpcPlanReach.Tell(plan, s, town); break;
                default: hud = Give(plan, owner, s, town); break;
            }
            NpcProfileStore.MarkDirty();
            NpcPlan.Complete(plan, s, hud);
        }

        static string Accuse(ActivePlan plan, NpcProfile owner, PlanStep s, TownState town)
        {
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            string by = plan.OwnerComes ? "You and " + plan.OwnerName : plan.OwnerName;
            string text;
            if (t == null || t.Status == "dead" || t.Status == "away" || t.Status == "exiled" || t.Status == "jailed")
                text = NpcPlanTrack.Failed(s, by + " told the watch about " + s.Name + ", but " + s.Name + " is not in town to be questioned.");
            else if (t.Protected)
                text = by + " told the watch about " + t.Name + ". The watch will keep an eye on " + t.Name + ", but will not lay hands on them.";
            else if ((text = NpcFalseWitness.Check(plan.Region, plan.Town, t, town)) != null)
                text = by + " reported " + t.Name + " to the watch. " + text;
            else
            {
                bool provoked;
                int proof = Proof(t, town, out provoked);
                if (proof >= 1)
                    NpcFalseWitness.Remember(plan.Region, plan.Town, t);
                if (proof >= 3)
                {
                    NpcPartnerBody.EndOuting(t, null);
                    t.Status = "jailed";
                    t.StatusUntilDay = NpcProfileStore.CurrentDay() + JailDays;
                    t.Disposition = Mathf.Clamp(t.Disposition - 30, -100, 100);
                    NpcProfileStore.AddMemory(t, "The stranger set the watch on me and I was thrown in jail.");
                    NpcFeelings.Feel(t, 0, 50, 10, 20, 0, "the stranger had me jailed");
                    text = by + " reported " + t.Name + " to the watch. The watch found proof and threw " + t.Name + " in jail for " + JailDays + " days.";
                }
                else if (proof >= 1)
                {
                    int fine = Mathf.Min(MaxFine, Mathf.Max(0, t.Gold));
                    t.Gold -= fine;
                    t.Disposition = Mathf.Clamp(t.Disposition - 15, -100, 100);
                    NpcProfileStore.AddMemory(t, "The stranger reported me to the watch. I was fined " + fine + " gold.");
                    NpcFeelings.Feel(t, 0, 35, 10, 0, 0, "the stranger reported me to the watch");
                    text = by + " reported " + t.Name + " to the watch. The watch fined " + t.Name + " " + fine + " gold and warned them" +
                           (provoked ? " - but " + t.Name + " told them the stranger threatened them first." : ".");
                }
                else
                {
                    t.Disposition = Mathf.Clamp(t.Disposition - 20, -100, 100);
                    NpcProfileStore.AddMemory(t, "The stranger set the watch on me for nothing.");
                    NpcWorldStore.AddGossip(town, "The stranger set the watch on " + t.Name + " for nothing.", -4);
                    text = by + " reported " + t.Name + " to the watch. The watch questioned " + t.Name + " and found nothing against them.";
                }
            }
            if (owner != null)
                NpcProfileStore.AddMemory(owner, "I went to the watch about " + s.Name + ".");
            NpcWorldStore.Record(town, text);
            NpcNotes.Add("Watch", s.Name + ", " + plan.Town, text);
            return text;
        }

        /// <summary>What the watch can find: harm the person really did, crimes on record, their trade.</summary>
        static int Proof(NpcProfile t, TownState town, out bool provoked)
        {
            string mem = string.Join(" ", t.Memories.ToArray()).ToLowerInvariant();
            // Reason: "feels threatened by the accusations" is not the player threatening them.
            provoked = mem.Contains("threatened me") || mem.Contains("stranger threatened") || mem.Contains("insulted me");
            bool harmed = mem.Contains("beating") || mem.Contains("fought them") || mem.Contains("attacked the stranger");
            bool crimes = false;
            string name = t.Name.ToLowerInvariant();
            foreach (string e in town.Journal)
            {
                string l = e.ToLowerInvariant();
                // Reason: the watch acts on the record, not on what someone told (T1.20).
                if (!l.Contains(name) || NpcTruth.IsReport(e))
                    continue;
                if (l.Contains("came to blows with the stranger") || l.Contains("attacks the stranger"))
                    harmed = true;
                if (l.Contains("caught stealing") || l.Contains(" stole ") || l.Contains("robbed") || l.Contains("murdered"))
                    crimes = true;
            }
            // Reason: the player standing witness ("I saw him poison the potions") and a town that believes it are
            // evidence too - enough for a fine; jail still needs harm or crimes on record.
            int witness = 0, believe = 0, doubt = 0;
            foreach (TalkTopic topic in town.Talk)
            {
                if (topic.Claim == null || !topic.Claim.ToLowerInvariant().Contains(name) || !GuiltWords.IsMatch(topic.Claim))
                    continue;
                witness = 1;
                foreach (string v in topic.Views)
                {
                    if (v.Contains("|believe|")) believe++;
                    else if (v.Contains("|doubt|")) doubt++;
                }
            }
            int told = witness + (believe > doubt ? 1 : 0);
            return (harmed ? 2 : 0) + (crimes ? 2 : 0) + (t.Occupation == "thief" ? 1 : 0) + told - (provoked ? 1 : 0);
        }

        static string Give(ActivePlan plan, NpcProfile owner, PlanStep s, TownState town)
        {
            if (owner == null || owner.Gold <= 0)
                return NpcPlanTrack.Failed(s, plan.OwnerName + " has no gold left to give.");
            NpcProfile t = s.Name.Length > 0 ? NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name) : null;
            if (s.Name.Length > 0 && t == null)   // Reason: gold for someone nobody knows goes to nobody, never to the stranger.
                return NpcPlanTrack.Failed(s, "Nobody here is called " + s.Name + ".");
            int gold = Mathf.Min(Mathf.Max(1, s.Count), owner.Gold);
            owner.Gold -= gold;
            if (t != null) t.Gold += gold;
            else GameManager.Instance.PlayerEntity.GoldPieces += gold;
            string text = plan.OwnerName + " gave " + gold + " gold to " + (t != null ? t.Name : "the stranger") + ".";
            NpcWorldStore.Record(town, text);
            return text;
        }

        /// <summary>
        /// Gives a "talk to X" step a real place to find X. Reason: street folk wander and are re-rolled by the game, so
        /// "talk to Uthistyr" could never be done. People who live or work in a building are found there; street folk wait
        /// where the plan's go step leads (or a tavern) and are shown there. Returns a line for the player, or empty.
        /// </summary>
        public static string PlaceTalk(ActivePlan plan, PlanStep s)
        {
            if (s.Building != 0)
                return "";
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            if (t == null)
                return "";
            s.Name = t.Name;
            int own = BuildingOf(t);
            string name = "";
            if (own != 0)
            {
                s.Building = own;
                try { name = GameManager.Instance.TalkManager.GetBuildingNameForBuildingKey(own); }
                catch (System.Exception) { name = ""; }
            }
            else
            {
                // Reason: street folk have no home; once one plan (or the finder) has put them somewhere, every
                // other plan sends the player there too, so one person is never marked in two places.
                PlanStep other = PlacedElsewhere(s);
                int sought = NpcPeopleFinder.SoughtBuildingOf(t.Key);
                PlanStep go = plan.Steps.Find(x => x.Do == "go" && x.Building != 0 && plan.Steps.IndexOf(x) < plan.Steps.IndexOf(s));
                if (other != null)
                {
                    s.Building = other.Building;
                    name = other.Place;
                }
                else if (sought != 0)
                {
                    s.Building = sought;
                    try { name = GameManager.Instance.TalkManager.GetBuildingNameForBuildingKey(sought); }
                    catch (System.Exception) { name = ""; }
                }
                else if (NpcRomance.EnsureHome(t) && t.HomeKey != 0)
                {
                    s.Building = t.HomeKey;
                    name = t.HomeName;
                }
                else if (go != null)
                {
                    s.Building = go.Building;
                    name = go.Place;
                }
                else
                    s.Building = NpcRomance.FindTavern(null, out name);
            }
            if (s.Building == 0)
                return "";
            s.Place = string.IsNullOrEmpty(name) ? "their place" : name;
            NpcWorldStore.MarkDirty();
            return t.Name + " can be found at " + s.Place + ".";
        }

        /// <summary>Another open talk step, in any plan, that already placed the same person in a building.</summary>
        public static PlanStep PlacedElsewhere(PlanStep s)
        {
            foreach (ActivePlan plan in NpcPlan.All)
                foreach (PlanStep x in plan.Steps)
                    if (x != s && !x.Done && x.Do == "talk" && x.Building != 0 && x.Name == s.Name)
                        return x;
            return null;
        }

        /// <summary>Gives a street person's talk step the place an earlier plan chose for them. True when it changed.</summary>
        public static bool SamePlace(ActivePlan plan, PlanStep s)
        {
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            PlanStep other = t != null && BuildingOf(t) == 0 ? PlacedElsewhere(s) : null;
            if (other == null || other.Building == s.Building || s.Building == 0)
                return false;
            s.Building = other.Building;
            s.Place = other.Place;
            NpcWorldStore.MarkDirty();
            return true;
        }

        /// <summary>The building a person works in (WorkKey), else the staff hall in their key, or 0 for outdoor / street folk.</summary>
        public static int BuildingOf(NpcProfile p)
        {
            if (p == null)
                return 0;
            if (p.WorkKey != 0)
                return p.WorkKey;
            string[] parts = (p.Key ?? "").Split('|');
            int key;
            return parts.Length >= 4 && int.TryParse(parts[2], out key) ? key : 0;
        }

        /// <summary>Street folk the player has to talk to for a plan, waiting inside this building.</summary>
        public static List<NpcProfile> TalkTargetsAt(int building)
        {
            var found = new List<NpcProfile>();
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s == null || s.Do != "talk" || s.Building != building)
                    continue;
                NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
                if (t != null && !found.Contains(t) && BuildingOf(t) == 0 && t.Status != "dead" && t.Status != "away" && t.Status != "jailed" && t.Status != "exiled")
                    found.Add(t);
            }
            return found;
        }

        /// <summary>City watch near the player: patrolling guards on the street and watch soldiers.</summary>
        public static int GuardsNear(float meters)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerObject == null || gm.PlayerEnterExit.IsPlayerInside)
                return 0;
            Vector3 at = gm.PlayerObject.transform.position;
            int n = 0;
            foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy || Vector3.Distance(go.transform.position, at) > meters)
                    continue;
                MobilePersonNPC m = go.GetComponent<MobilePersonNPC>();
                if (m != null && m.IsGuard)
                    n++;
            }
            foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyObjects())
            {
                if (go == null || !go.activeInHierarchy || Vector3.Distance(go.transform.position, at) > meters)
                    continue;
                DaggerfallWorkshop.Game.Entity.DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallWorkshop.Game.Entity.DaggerfallEntityBehaviour>();
                DaggerfallWorkshop.Game.Entity.EnemyEntity e = b != null ? b.Entity as DaggerfallWorkshop.Game.Entity.EnemyEntity : null;
                if (e != null && e.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch)
                    n++;
            }
            return n;
        }

        /// <summary>A known person of the town whose full name, or first name, is in the text.</summary>
        public static NpcProfile Named(string region, string town, string text, string skipKey)
        {
            return NpcPlanTalk.Named(region, town, text, skipKey);
        }
    }
}
