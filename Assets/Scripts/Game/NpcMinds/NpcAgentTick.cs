// NPC Minds - townsfolk act on their own. Every half game hour the most troubled person in the town the player is in
// (frightened, furious, or with a real problem) does something about it: a habit that worked for them or their town,
// or - with the AI on, at most once a game hour - a new deed the AI thinks up from who they are. The deed really
// happens (NpcPlanAct judges it and applies gold, injuries, jail, grudges) and its outcome becomes a habit.
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
    public static class NpcAgentTick
    {
        const int EveryMinutes = 30, AiEveryMinutes = 60, Strong = 60, GiveUpMinutes = 2 * 1440, MaxOwnDeeds = 3;
        /// <summary>Global OwnDeeds ceiling (F-life-remote / HealAim must not flood past this).</summary>
        public static int OwnCap { get { return MaxOwnDeeds; } }
        public static bool OwnRoom()
        {
            return NpcHabits.State != null && NpcHabits.State.OwnDeeds != null &&
                   NpcHabits.State.OwnDeeds.Count < MaxOwnDeeds;
        }
        static bool asking;
        // Reason: rate-limit run-deed logs; kept outside agent-log so ship strip does not drop the field.
        static int dbgRunHour = -1;

        public static void Tick()
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AllowStories || !GameManager.HasInstance || GameManager.IsGamePaused)
                return;
            HabitState st = NpcHabits.State;
            int now = NpcProfileStore.CurrentMinute();
            RunDeeds(st, now);
            // Reason: a loaded earlier save turns the clock back - the next turn comes from the new time.
            if (st.LastAgentMinute > now)
            {
                st.LastAgentMinute = now - EveryMinutes;
                // Reason: deeds "done today" from the later timeline would block those people on that day again.
                int today = now / 1440, d;
                st.Acted.RemoveAll(a => int.TryParse(a.Substring(a.LastIndexOf('|') + 1), out d) && d > today);
            }
            if (st.LastAgentMinute >= 0 && now - st.LastAgentMinute < EveryMinutes)
                return;
            st.LastAgentMinute = now;
            NpcHabits.MarkDirty();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!gps.CurrentLocation.Loaded || st.OwnDeeds.Count >= MaxOwnDeeds || asking)
                return;
            string source, situation;
            NpcProfile p = MostTroubled(gps.CurrentRegionName, gps.CurrentLocation.Name, out source, out situation);
            if (p == null)
                return;
            ActionTemplate h = NpcHabitMatch.ForSituation(p, situation, source);
            ActivePlan plan = h != null ? NpcHabitMatch.Rebind(h, p, true) : null;
            // #region agent log
            NpcHandover.Dbg("H101", "npc acts on own", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"source\":" + NpcHandover.Q(source) + ",\"situation\":" + NpcHandover.Q(situation) +
                ",\"habit\":" + NpcHandover.Q(h != null ? h.Id + " " + h.Goal : "") + ",\"rebound\":" + NpcHandover.B(plan != null) + ",\"fear\":" + p.Fear + ",\"anger\":" + p.Anger + "}");
            // #endregion
            if (plan != null)
            {
                Begin(p, plan, source, situation);
                return;
            }
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || (st.LastAgentAiMinute >= 0 && st.LastAgentAiMinute <= now && now - st.LastAgentAiMinute < AiEveryMinutes))
                return;
            st.LastAgentAiMinute = now;
            Think(p, source, situation);
        }

        /// <summary>The one most driven to act now: strong fear or anger with a reason, or a real problem; or null.</summary>
        static NpcProfile MostTroubled(string region, string town, out string source, out string situation)
        {
            source = situation = "";
            NpcProfile best = null;
            int bestDrive = 0;
            string today = "|" + NpcProfileStore.CurrentDay();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                // Reason: one deed of their own a day - a fear that lingers must not send them out every half hour.
                if (p.Status != "home" || p.Protected || p.Occupation == "child" || NpcPlan.Of(p.Key) != null || Busy(p.Key) ||
                    NpcHabits.State.Acted.Contains(p.Key + today))
                    continue;
                int drive = 0;
                string src = "", sit = "";
                // Reason: a fear or rage with no recorded cause (older saves) is not acted on - the deed would be built on a guess.
                if (p.Fear >= Strong && p.Fear >= p.Anger && !string.IsNullOrEmpty(p.FearWhy))
                {
                    drive = p.Fear;
                    src = "feeling";
                    sit = "afraid: " + p.FearWhy;
                }
                else if (p.Anger >= Strong && !string.IsNullOrEmpty(p.AngerWhy))
                {
                    drive = p.Anger;
                    src = "feeling";
                    sit = "angry: " + p.AngerWhy;
                }
                else if (NpcNeeds.Has(p))
                {
                    drive = 50;
                    src = "need";
                    sit = "need: " + p.NeedText;
                }
                // Reason: T3.06 - courage/caution nudge who acts first on a feeling or need.
                if (drive > 0)
                {
                    LifeState life = NpcSimStore.Life(p);
                    if (life != null)
                        drive += life.Courage / 10 - life.Caution / 20;
                }
                if (drive > bestDrive)
                {
                    bestDrive = drive;
                    best = p;
                    source = src;
                    situation = NpcProfileStore.Clip(sit, 160);
                }
            }
            return best;
        }

        static bool Busy(string key)
        {
            return NpcHabits.State.OwnDeeds.Exists(d => d.OwnerKey == key);
        }

        /// <summary>True when this person is free to set out on a deed of their own now.</summary>
        public static bool CanBegin(NpcProfile p)
        {
            return p != null && p.Status == "home" && NpcPlan.Of(p.Key) == null && !Busy(p.Key) && NpcHabits.State.OwnDeeds.Count < MaxOwnDeeds;
        }

        /// <summary>F-agent-remote: one habit deed for the most troubled resident (no AI; OwnCap shared).</summary>
        public static int DayTown(string region, string town)
        {
            int done = 0;
            if (NpcHabits.State != null && OwnRoom())
            {
                string source, situation;
                NpcProfile p = MostTroubled(region, town, out source, out situation);
                if (p != null)
                {
                    ActionTemplate h = NpcHabitMatch.ForSituation(p, situation, source);
                    ActivePlan plan = h != null ? NpcHabitMatch.Rebind(h, p, true) : null;
                    if (plan != null)
                    {
                        Begin(p, plan, source, situation);
                        done = 1;
                    }
                }
            }
            // Reason: F-person-cycle — ordinary Perceive→Act→Reflect without LLM, even if habit slot is full.
            done += NpcPersonCycle.DayTown(region, town);
            return done;
        }

        /// <summary>Asks the AI what this person does about it, in deeds the game can really carry out.</summary>
        static void Think(NpcProfile p, string source, string situation)
        {
            var sb = new StringBuilder();
            sb.Append("You decide what a person in an Elder Scrolls II: Daggerfall town does next, on their own (the player is not part of it).\n");
            sb.Append(p.Name).Append(", ").Append(p.Occupation).Append(" of ").Append(p.Town).Append(", skill ").Append(p.Skill).Append("/100, ").Append(p.Gold).Append(" gold. ")
              .Append("Personality: ").Append(p.Personality).Append(". Life goal: ").Append(p.Goal).Append(".\n");
            sb.Append("Right now: ").Append(situation).Append(" (joy ").Append(p.Joy).Append(", anger ").Append(p.Anger).Append(", fear ").Append(p.Fear).Append(" of 100).\n");
            if (p.Relations.Count > 0)
                sb.Append("Relationships: ").Append(string.Join("; ", p.Relations.ToArray())).Append(".\n");
            var people = new List<string>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (o.Key != p.Key && o.Status != "dead" && people.Count < 15)
                    people.Add(o.Name + " (" + o.Occupation + ")");
            if (people.Count > 0)
                sb.Append("Townsfolk: ").Append(string.Join("; ", people.ToArray())).Append(".\n");
            List<string> places = NpcTownGuide.PlaceNames(12);
            if (places.Count > 0)
                sb.Append("Places: ").Append(string.Join("; ", places.ToArray())).Append(".\n");
            sb.Append("Steps that exist: ");
            NpcPlanAct.Rules(sb);
            sb.Append("\nPick one or two act steps a real person like them would take now - in character, believable, nothing magical. ")
              .Append("The goal must answer 'Right now' exactly as written: do not invent debts, enemies, events or people that are not stated above. ")
              .Append("name must be someone from the list, or empty. If they would do nothing, reply {\"goal\":\"\",\"steps\":[]}.\n")
              .Append("Reply with only {\"goal\":\"what they set out to do\",\"steps\":[{\"do\":\"act\",\"text\":\"...\",\"kind\":\"...\",\"name\":\"\",\"count\":0}]}.");
            var messages = new List<string[]>
            {
                new[] { "system", sb.ToString() },
                new[] { "user", "What do they do now? Reply with only the JSON object." },
            };
            asking = true;
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text =>
                {
                    asking = false;
                    ActivePlan plan = Read(text);
                    // #region agent log
                    NpcHandover.Dbg("H101", "own deed thought up", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"plan\":" + NpcHandover.Q(plan != null ? plan.Goal + " | " + NpcPlan.Steps(plan) : "") + ",\"raw\":" + NpcHandover.Q(plan == null ? NpcProfileStore.Clip(text ?? "", 300) : "") + "}");
                    // #endregion
                    if (plan != null && p.Status == "home" && NpcPlan.Of(p.Key) == null && !Busy(p.Key))
                        Begin(p, plan, source, situation);
                },
                err => { asking = false; Debug.LogWarning("NPC Minds own deed: " + err); }));
        }

        /// <summary>The AI's deed, kept only as act steps (what one person really does alone); null when nothing.</summary>
        static ActivePlan Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !NpcJsonSafe.Parse(text.Substring(a, b - a + 1), out data) || !data.IsDictionary)
                return null;
            ActivePlan plan = NpcPlan.Parse(data.AsDictionary);
            if (plan == null)
                return null;
            plan.Steps.RemoveAll(x => x.Do != NpcPlanAct.Verb || x.Text.Trim().Length < 4);
            if (plan.Steps.Count > 2)
                plan.Steps.RemoveRange(2, plan.Steps.Count - 2);
            return plan.Steps.Count > 0 && plan.Goal.Trim().Length > 0 ? plan : null;
        }

        /// <summary>They set out: the deed is real from now on, and the town sees them go.</summary>
        public static void Begin(NpcProfile p, ActivePlan plan, string source, string situation)
        {
            plan.Own = true;
            plan.OwnerComes = false;
            plan.OwnerKey = p.Key;
            plan.OwnerName = p.Name;
            plan.Region = p.Region;
            plan.Town = p.Town;
            plan.Source = source;
            plan.Situation = situation;
            plan.Goal = NpcProfileStore.Clip(plan.Goal, 80);
            plan.UntilMinute = NpcProfileStore.CurrentMinute() + GiveUpMinutes;
            NpcHabits.Started(plan, p, situation);
            var notes = new List<string>();
            foreach (PlanStep s in plan.Steps)
                NpcPlanAct.Prepare(plan, p, s, notes);
            NpcHabits.State.OwnDeeds.Add(plan);
            NpcLedger.Started(plan);
            NpcHabits.State.Acted.Add(p.Key + "|" + NpcProfileStore.CurrentDay());
            NpcProfileStore.TrimList(NpcHabits.State.Acted, 60);
            NpcProfileStore.AddMemory(p, "I decided to do something about it: " + plan.Goal + ".");
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " set out to " + plan.Goal + ".");
            NpcHabits.MarkDirty();
            // Reason: Save() of ~4MB profiles inside SlowTick agent was agent≈300ms; dirty + round-robin SaveIfDirty.
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H101", "own deed begins", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"goal\":" + NpcHandover.Q(plan.Goal) + ",\"habit\":" + NpcHandover.Q(plan.HabitId) + ",\"steps\":" + NpcHandover.Q(NpcPlan.Steps(plan)) + "}");
            // #endregion
        }

        /// <summary>Moves each own deed along; NpcPlanAct does the deed and calls Ended.</summary>
        static void RunDeeds(HabitState st, int now)
        {
            foreach (ActivePlan plan in st.OwnDeeds.ToArray())
            {
                PlanStep step = plan.Steps.Find(x => !x.Done);
                // Reason: a loaded earlier save leaves deeds begun in the later timeline - they never happened here, so
                // they go without a lesson or a feeling (Lysolda's habit took a loss from one on every load).
                if (now < plan.UntilMinute - GiveUpMinutes - 1440)
                {
                    st.OwnDeeds.Remove(plan);
                    NpcHabits.MarkDirty();
                    continue;
                }
                // Reason: an act that fell due before the deadline really happened, even when a pause or a skipped day jumps
                // the clock past it - Lysolda Buckingham's guild visit was dropped as a failure, never judged; nor may a deed
                // be dropped while its judge's answer is on the way.
                bool happening = step != null && step.Do == NpcPlanAct.Verb &&
                                 (NpcPlanAct.Pending(step) || (step.AtMinute >= 0 && step.AtMinute <= plan.UntilMinute));
                if (step == null || (now > plan.UntilMinute && !happening))
                {
                    // #region agent log
                    NpcHandover.Dbg("H145", "own deed closed by clock", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"done\":" + NpcHandover.B(step == null) + ",\"now\":" + now + ",\"until\":" + plan.UntilMinute + ",\"stepAt\":" + (step != null ? step.AtMinute : -2) + "}");
                    // #endregion
                    Close(plan, step == null, step == null ? "Done." : "They gave it up.");
                    continue;
                }
                // #region agent log
                if (now / 60 != dbgRunHour) { dbgRunHour = now / 60; NpcHandover.Dbg("H147", "run deed", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"do\":" + NpcHandover.Q(step.Do) + ",\"deeds\":" + st.OwnDeeds.Count + ",\"now\":" + now + "}"); }
                // #endregion
                if (step.Do == NpcPlanAct.Verb)
                    NpcPlanAct.Tick(plan, step);
                else
                    step.Done = true;
            }
        }

        /// <summary>One act of an own deed came out: on to the next, or the deed is over and learned from.</summary>
        public static void Ended(ActivePlan plan, PlanStep s, bool success, string hud)
        {
            s.Done = true;
            NpcPlanTrack.Log(plan, hud);
            if (success && plan.Steps.Exists(x => !x.Done))
            {
                // Reason: a first step done after a skipped clock left the second no time - Carolabyth's guild visit went
                // well and the deed was still closed as a failure one tick later; each step done earns the next its time.
                plan.UntilMinute = Mathf.Max(plan.UntilMinute, NpcProfileStore.CurrentMinute() + GiveUpMinutes);
                NpcHabits.MarkDirty();
                return;
            }
            Close(plan, success, hud);
            // Reason: what neighbours do is part of the town's life - the player hears it when they are there.
            GameManager gm = GameManager.Instance;
            if (gm.PlayerGPS.CurrentLocation.Loaded && gm.PlayerGPS.CurrentLocation.Name == plan.Town)
                NpcHud.Say("In town: " + NpcProfileStore.Clip(hud, 150), 6f);
        }

        static void Close(ActivePlan plan, bool success, string summary)
        {
            if (!NpcHabits.State.OwnDeeds.Remove(plan))
                return;
            // Reason: "completed" means its steps came off, not that the goal was reached - the record names the steps done.
            NpcLedger.Ended(plan, success ? "completed" : "failed", "Steps: " + NpcPlan.Steps(plan) + " " + summary);
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            bool reached = NpcNeeds.FromDeed(owner, plan, success);
            if (owner != null && owner.Status == "away" && (owner.AwayPlace ?? "").StartsWith("off to "))
            {
                owner.Status = "home";
                owner.AwayPlace = "";
            }
            // Reason: doing something about a fear or a rage eases it when it works and feeds it when it fails - and the
            // habit remembers how it left them, so the next choice is made by how it felt.
            if (owner != null && plan.Source == "feeling")
            {
                bool afraid = plan.Situation.StartsWith("afraid"), angry = plan.Situation.StartsWith("angry");
                if (success)
                    NpcFeelings.Feel(owner, 12, angry ? -25 : 0, afraid ? -25 : 0, -5, 0, "I did something about it and it helped");
                else
                    NpcFeelings.Feel(owner, 0, angry ? 10 : 0, afraid ? 10 : 0, 10, 0, "what I tried did not help");
            }
            // Reason: a deed's steps going well is not its goal reached - the lesson names what was really done.
            // Reason: asking at the guild about an orc came off, but the orc lives - for a need, only "solved" is a win.
            string lesson = reached ? "Did: " + NpcPlan.Steps(plan) + " (towards: " + plan.Goal + "). "
                          : success ? "Did: " + NpcPlan.Steps(plan) + ", but it did not get them to " + plan.Goal + ". "
                          : "Failed: (" + plan.Goal + "). ";
            NpcHabits.Learn(plan, reached, lesson + summary);
            NpcCrew.Ended(plan, reached, summary);
            NpcLife.GoalDeedEnded(owner, plan, reached);
            NpcReputation.FromPlan(plan, reached, summary);
            NpcOwnWordKeep.PlanEnded(plan, reached, false);
            // Reason: same as Begin — Sync Save mid-SlowTick was agent≈300ms hitch.
            NpcProfileStore.MarkDirty();
        }

        /// <summary>
        /// Someone "off to" a deed of their own (or a crew's) is not an adventurer coming home: true when it was handled.
        /// Reason: the daily sim once rolled their errand to the market as a dungeon trip - treasure, wounds, even death.
        /// </summary>
        public static bool OnErrand(NpcProfile p, int day)
        {
            if (p.Status != "away" || !(p.AwayPlace ?? "").StartsWith("off to "))
                return false;
            bool running = NpcHabits.State.OwnDeeds.Exists(d => d.OwnerKey == p.Key || d.Allies.Contains(p.Key)) || NpcPlan.Of(p.Key) != null;
            if (running)
                p.StatusUntilDay = day + 1;
            else
            {
                p.Status = "home";
                p.StatusUntilDay = -1;
                p.AwayPlace = "";
            }
            // #region agent log
            NpcHandover.Dbg("H138", "errand not an adventure", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"running\":" + NpcHandover.B(running) + ",\"day\":" + day + "}");
            // #endregion
            return true;
        }

        public static void Reset()
        {
            asking = false;
        }
    }
}
