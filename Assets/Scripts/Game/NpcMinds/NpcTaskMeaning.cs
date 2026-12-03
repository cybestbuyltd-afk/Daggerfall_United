// NPC Minds - fetch hand-ins the AI judged. The word check before the reply misses many ways of saying "here are your
// herbs"; when the AI that wrote the reply judged that the player really handed over requested things (meaning.gets_item),
// the pack decides after the reply what really moves - only what the player carries, one of each thing still owed.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static partial class NpcPlanFetch
    {
        /// <summary>Moves one of each target the player really carries from the pack to the NPC, and marks it delivered.</summary>
        static List<int[]> TakeOwed(NpcProfile p, PlanStep s, List<int[]> targets)
        {
            var pe = GameManager.Instance.PlayerEntity;
            var given = new List<int[]>();
            foreach (int[] t in targets)
            {
                var item = pe.Items.GetItem((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]);
                if (item == null)
                    continue;
                pe.Items.RemoveOne(item);
                NpcHeld.Receive(p, t[0], t[1]);
                given.Add(t);
            }
            if (given.Count > 0)
            {
                var done = Delivered(s);
                foreach (int[] t in given)
                    done.Add(t[0] + ":" + t[1]);
                s.Title = string.Join(",", done.ToArray());
                NpcProfileStore.AddMemory(p, "The stranger really gave me " + Names(given) + " for our deal.");
                NpcTreatment.Note(p, NpcTreatment.Deal, 6, "handed over " + Names(given) + " as you had agreed");
            }
            return given;
        }

        /// <summary>
        /// After the reply, when the word check did not settle a hand-in: the AI judged the player handed over requested
        /// things, so those the player really carries move now. Returns the talk-window line, or "" (nothing moved -
        /// the general handover check then corrects any false thanks).
        /// </summary>
        static string JudgedHandIn(NpcProfile p)
        {
            NpcMeaning m = NpcMeaning.Now;
            PlanStep s = NpcMeaning.Judged && m.GetsItem.Length > 0 ? OpenFor(p) : null;
            if (s == null)
                return "";
            List<int[]> owed = Outstanding(s);
            List<int[]> targets = owed.FindAll(t => Names(m.GetsItem, t));
            if (targets.Count == 0 && AllWords.IsMatch(m.GetsItem))
                targets = owed;
            // Reason: the general handover may have staged the same owed thing from the player's words before the reply;
            // it goes through this deal instead, so it leaves the pack once and counts toward the task.
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem staged = NpcHandover.FindCarried(LastPlayerLine(p));
            int[] stagedOwed = staged != null ? owed.Find(t => t[0] == (int)staged.ItemGroup && t[1] == staged.TemplateIndex) : null;
            if (stagedOwed != null)
            {
                NpcHandover.Unstage();
                if (!targets.Contains(stagedOwed))
                    targets.Add(stagedOwed);
            }
            List<int[]> given = targets.Count > 0 ? TakeOwed(p, s, targets) : new List<int[]>();
            // #region agent log
            NpcHandover.Dbg("H48", "fetch hand-in judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"getsItem\":" + NpcHandover.Q(m.GetsItem) + ",\"targets\":" + targets.Count +
                ",\"staged\":" + NpcHandover.B(stagedOwed != null) + ",\"given\":" + NpcHandover.Q(Names(given)) + "}");
            // #endregion
            if (given.Count == 0)
                return "";
            handledKey = p.Key;
            List<int[]> left = Outstanding(s);
            if (left.Count > 0)
            {
                NpcProfileStore.AddChat(p, "Game note", "The stranger handed over " + Names(given) + ". Still needed: " + Names(left) + ".");
                return "(You hand over " + Names(given) + ". " + p.Name + " still waits for: " + Names(left) + ".)";
            }
            string reward = Finish(p, NpcPlan.Of(p.Key), s);
            return "(You hand over " + Names(given) + ". That is everything " + p.Name + " asked for." + reward + ")";
        }

        static string LastPlayerLine(NpcProfile p)
        {
            string line = p.Chat.FindLast(c => c.StartsWith("Player:"));
            return line != null ? line.Substring(7) : "";
        }
    }
}
