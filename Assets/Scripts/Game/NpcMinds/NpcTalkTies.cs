// NPC Minds - F-talk-ties: talk-named bonds deepen TiesRich.
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-talk-ties: RelationKind from dialogue warms or cools TiesRich both ways.</summary>
    public static class NpcTalkTies
    {
        public static void Apply(NpcProfile a, NpcProfile b, string kind)
        {
            if (a == null || b == null || a == b || string.IsNullOrEmpty(kind)) return;
            string k = kind.Trim().ToLowerInvariant();
            // Reason: F-talk-ties — naming a bond in talk must change feeling, not labels alone.
            if (k == "friend")
            {
                NpcTiesRich.Shift(a, b, 8, 10, 2, 0, 0, 1, "named friend in talk");
                NpcTiesRich.Shift(b, a, 8, 10, 2, 0, 0, 1, "named friend in talk");
            }
            else if (k == "rival")
            {
                NpcTiesRich.Shift(a, b, -6, -5, 0, 8, 0, 0, "named rival in talk");
                NpcTiesRich.Shift(b, a, -6, -5, 0, 8, 0, 0, "named rival in talk");
            }
            else if (k == "enemy")
            {
                NpcTiesRich.Shift(a, b, -12, -14, -3, 18, 0, 0, "named enemy in talk");
                NpcTiesRich.Shift(b, a, -12, -14, -3, 18, 0, 0, "named enemy in talk");
            }
            else if (k == "sweetheart")
            {
                NpcTiesRich.Shift(a, b, 10, 8, 4, 0, 8, 4, "named sweetheart in talk");
                NpcTiesRich.Shift(b, a, 10, 8, 4, 0, 8, 4, "named sweetheart in talk");
            }
            else if (k == "debtor")
            {
                NpcTiesRich.Shift(b, a, 4, 8, 1, 0, 0, 6, "named debtor in talk");
                NpcTiesRich.Shift(a, b, 2, 3, 1, 0, 0, 2, "I named them debtor");
            }
        }
    }
}
