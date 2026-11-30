// NPC Minds - word of mouth. How the player treats someone reaches their spouse, family, sweetheart and friends:
// help a man and his wife warms to you; insult him and his brother remembers.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCircle
    {
        const int MinChange = 5, MaxShare = 6, MemoryChange = 10;

        // Reason: one remembered retelling per listener and speaker per day, so a long talk does not flood memories.
        static readonly HashSet<string> told = new HashSet<string>();
        static int toldDay = -1;

        /// <summary>True when b is a spouse, sweetheart, family member or friend of a (either direction).</summary>
        public static bool Close(NpcProfile a, NpcProfile b)
        {
            return a.Spouse == b.Name || b.Spouse == a.Name || Linked(a, b.Name) || Linked(b, a.Name);
        }

        static bool Linked(NpcProfile p, string name)
        {
            foreach (string r in p.Relations)
            {
                if ((r.StartsWith("friend: ") || r.StartsWith("family: ") || r.StartsWith("sweetheart: ") || r.StartsWith("spouse: ")) &&
                    r.EndsWith(": " + name))
                    return true;
            }
            return false;
        }

        /// <summary>Shares a third of an opinion change with p's circle. why: what happened, for their memory.</summary>
        public static void Spread(NpcProfile p, int change, string why)
        {
            if (Mathf.Abs(change) < MinChange || p == null)
                return;
            int today = NpcProfileStore.CurrentDay();
            if (today != toldDay)
            {
                told.Clear();
                toldDay = today;
            }
            int share = Mathf.Clamp(change / 3, -MaxShare, MaxShare);
            if (share == 0)
                share = change > 0 ? 1 : -1;
            string first = p.Name.Split(' ')[0];
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (o == p || o.Status == "dead" || !Close(p, o))
                    continue;
                o.Disposition = Mathf.Clamp(o.Disposition + share, -100, 100);
                if (Mathf.Abs(change) >= MemoryChange && told.Add(o.Key + "|" + p.Key))
                    NpcProfileStore.AddMemory(o, first + " told me " + (string.IsNullOrEmpty(why)
                        ? (change > 0 ? "the stranger treated them kindly." : "the stranger wronged them.") : why + "."));
            }
        }
    }
}
