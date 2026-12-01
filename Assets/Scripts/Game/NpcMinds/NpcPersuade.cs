// NPC Minds - speaking up for someone. Any townsperson the player talks to can be convinced to back another person's
// dream ("take Andynak on - he is ready"): the listener's own AI judges it and answers with vouch_for. A plan can send
// the player to a real place for it (a persuade step: "convince someone at The Fighters Guild"). Being backed moves the
// dream forward for real; a dreamer close enough then really tries, and the town hears how it went.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersuade
    {
        public const string Verb = "persuade";
        const int Backing = 25, MaxBacked = 95;

        static readonly System.Text.RegularExpressions.Regex Pleads = new System.Text.RegularExpressions.Regex(
            @"\b(back (him|her|them)|support|vouch|speak (up )?for|plead|recommend|take (him|her|them) on|accept (him|her|them)|hire|give (him|her|them) a chance|put in a (good )?word|ready for|deserves?|worthy)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static void Rules(StringBuilder sb)
        {
            sb.Append("vouch_for: the NAME of the person the player just truly convinced you to back or accept (in your own work or rank), else \"\". ")
              .Append("Judge honestly by who you are - a weak plea or a stranger you distrust does not convince you.\n");
        }

        /// <summary>The persuade step: the player goes to a real place and convinces whoever works there.</summary>
        public static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, List<string> notes)
        {
            string name;
            s.Building = NpcTownGuide.FindPlace(s.Place, out name);
            if (s.Building == 0)
            {
                NpcPlanDeeds.Unplaced(plan, s, notes);
                return;
            }
            s.Place = name;
            var pee = DaggerfallWorkshop.Game.GameManager.Instance.PlayerEnterExit;
            bool there = pee.IsPlayerInsideBuilding && pee.BuildingDiscoveryData.buildingKey == s.Building;
            DaggerfallWorkshop.Game.GameManager.Instance.PlayerGPS.DiscoverBuilding(s.Building);
            if (!there)
                NpcWaypoint.Set(s.Building, name, true);
            string what = s.Text.Length > 0 ? s.Text : "back " + owner.Name;
            notes.Add((there ? "You are in " + name + " already: speak with someone who works here" : "Go to " + name + " and speak with someone who works there") +
                      " for " + owner.Name + " (" + what + "). It is " + owner.Name + " who joins - you only speak up for them.");
        }

        /// <summary>Prompt words for the owner while the persuade step is open: who does what.</summary>
        public static void Situation(StringBuilder sb, ActivePlan plan)
        {
            PlanStep s = NpcPlan.Next(plan);
            if (s == null || s.Do != Verb)
                return;
            sb.Append("The player is going to ").Append(s.Place.Length > 0 ? s.Place : "the place").Append(" to speak up for YOU")
              .Append(s.Text.Length > 0 ? " (" + s.Text + ")" : "").Append(". It is you who joins or is accepted - never ask the player to join, ")
              .Append("and never ask to meet there again: it is agreed. Wait for word of how it went.\n");
        }

        public static string Describe(PlanStep s, string owner)
        {
            return "convince someone at " + (s.Place.Length > 0 ? s.Place : "the place") + " to back " + owner + (s.Text.Length > 0 ? " (" + s.Text + ")" : "");
        }

        /// <summary>
        /// Prompt words for the listener: whose dream the player may plead for here - a persuade step at this building,
        /// or anyone the player names in this line who has a dream of their own.
        /// </summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null)
                return "";
            var sb = new StringBuilder();
            int here = NpcPlanDeeds.BuildingOf(p);
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s != null && s.Do == Verb && here != 0 && s.Building == here && plan.OwnerKey != p.Key)
                    sb.Append("\n(The truth the game knows: the stranger came to convince you to back ").Append(plan.OwnerName)
                      .Append(s.Text.Length > 0 ? " - " + s.Text : "").Append(". Hear them out; if they truly convince you, set vouch_for to \"")
                      .Append(plan.OwnerName).Append("\". " + NpcBrain.GameTag + ")");
            }
            // Reason: "warn Barborya about the skeletons" named her, and a plead roll the player never made "failed".
            NpcProfile named = sb.Length > 0 || !Pleads.IsMatch(playerLine ?? "") ? null : NpcPlanDeeds.Named(p.Region, p.Town, playerLine ?? "", p.Key);
            if (sb.Length == 0 && named != null && !string.IsNullOrEmpty(named.Goal) && named.Status != "dead")
                sb.Append("\n(The truth the game knows: ").Append(named.Name).Append(" (").Append(named.Occupation).Append(") dreams to ")
                  .Append(named.Goal).Append(NpcGuildLife.IsMember(named) ? "; they really belong to " + named.Guild : "; they are NOT a member of any guild, order or temple yet - whatever rumours say")
                  .Append(". If the stranger is pleading for them and truly convinces you to back them, set vouch_for to \"")
                  .Append(named.Name).Append("\". " + NpcBrain.GameTag + ")");
            // Reason: backing someone is won by a real Speechcraft roll, not by the AI's mood.
            if (sb.Length > 0)
                sb.Append(NpcSkillCheck.Plead(p));
            return sb.ToString();
        }

        /// <summary>After the reply: the listener backs the named person - the dream really moves, a plan step completes.</summary>
        public static string Apply(NpcProfile p, NpcReply r)
        {
            if (p == null || r == null || string.IsNullOrEmpty(r.VouchFor))
                return "";
            NpcProfile who = NpcProfileStore.FindByName(p.Region, p.Town, r.VouchFor) ?? NpcPlanDeeds.Named(p.Region, p.Town, r.VouchFor, p.Key);
            if (who == null || who.Key == p.Key || string.IsNullOrEmpty(who.Goal))
                return "";
            if (NpcSkillCheck.Convinced != p.Key)
                return "(" + p.Name + " is not convinced to back " + who.Name + " yet - plead again, or win them over another way.)";
            string backKey = "back|" + p.Key + ">" + who.Key;
            if (NpcDailyCap.Spent(backKey) > 0)
                return "";
            NpcDailyCap.Spend(backKey, 1);
            int before = who.GoalProgress;
            who.GoalProgress = Mathf.Min(MaxBacked, who.GoalProgress + Backing);
            string place = NpcPeopleFinder.BuildingName(NpcPlanDeeds.BuildingOf(p), p);
            NpcProfileStore.AddMemory(who, "The stranger convinced " + p.Name + " to back me in my hope to " + NpcWords.First(who.Goal) + ".");
            NpcProfileStore.AddMemory(p, "The stranger convinced me to back " + who.Name + " (" + who.Goal + ").");
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            NpcWorldStore.Record(town, p.Name + " (" + place + ") agreed to back " + who.Name + "'s hope to " + NpcWords.Third(who.Goal) + ", convinced by the stranger.");
            bool step = false;
            foreach (ActivePlan plan in NpcPlan.All.ToArray())
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s != null && s.Do == Verb && plan.OwnerKey == who.Key && (s.Building == 0 || s.Building == NpcPlanDeeds.BuildingOf(p)))
                {
                    step = true;
                    NpcPlan.Complete(plan, s, p.Name + " will back " + who.Name + ".");
                }
            }
            // #region agent log
            NpcHandover.Dbg("H27", "vouched", "{\"by\":" + NpcHandover.Q(p.Name) + ",\"for\":" + NpcHandover.Q(who.Name) + ",\"goal\":" + NpcHandover.Q(who.Goal) + ",\"from\":" + before + ",\"to\":" + who.GoalProgress + "}");
            // #endregion
            string tried = NpcLife.TryNow(who, town, step);
            return "(" + p.Name + " is convinced and will back " + who.Name + "." + (tried.Length > 0 ? " " + tried : "") + ")";
        }
    }
}
