// NPC Minds - F-close-scan: friend/sweet/foe labels scan all rows, not RelationTo first.
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-close-scan: labeled closeness and enmity (heal + Bonds/Feed/Guard).</summary>
    public static class NpcClose
    {
        static bool HasKind(NpcProfile a, NpcProfile b, string kindPrefix)
        {
            if (a == null || b == null || a.Relations == null || string.IsNullOrEmpty(b.Name))
                return false;
            for (int i = 0; i < a.Relations.Count; i++)
            {
                string r = a.Relations[i];
                if (string.IsNullOrEmpty(r) || !r.StartsWith(kindPrefix, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                int colon = r.IndexOf(':');
                if (colon >= 0 && r.Substring(colon + 1).Trim().Equals(b.Name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>True when a lists b as friend on any row.</summary>
        public static bool Friend(NpcProfile a, NpcProfile b)
        {
            return HasKind(a, b, "friend: ");
        }

        /// <summary>True when a lists b as sweetheart on any row.</summary>
        public static bool Sweet(NpcProfile a, NpcProfile b)
        {
            return HasKind(a, b, "sweetheart: ");
        }

        /// <summary>True when a lists b as friend or sweetheart on any row.</summary>
        public static bool SoftBond(NpcProfile a, NpcProfile b)
        {
            // Reason: F-close-scan — RelationTo is first-friend only; later friend rows still count.
            return Friend(a, b) || Sweet(a, b);
        }

        /// <summary>Kin or soft bond either way.</summary>
        public static bool Is(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null) return false;
            if (NpcFamily.IsKin(a, b)) return true;
            return SoftBond(a, b) || SoftBond(b, a);
        }

        /// <summary>True when a lists b as enemy or rival on any row.</summary>
        public static bool Foe(NpcProfile a, NpcProfile b)
        {
            return HasKind(a, b, "enemy: ") || HasKind(a, b, "rival: ");
        }

        /// <summary>Friend/sweet/foe by name when the other profile is not in hand (spread beliefs).</summary>
        public static bool SoftBondName(NpcProfile a, string name)
        {
            if (a == null || string.IsNullOrEmpty(name)) return false;
            return HasKindName(a, name, "friend: ") || HasKindName(a, name, "sweetheart: ");
        }

        public static bool FoeName(NpcProfile a, string name)
        {
            if (a == null || string.IsNullOrEmpty(name)) return false;
            return HasKindName(a, name, "enemy: ") || HasKindName(a, name, "rival: ");
        }

        static bool HasKindName(NpcProfile a, string name, string kindPrefix)
        {
            if (a.Relations == null) return false;
            for (int i = 0; i < a.Relations.Count; i++)
            {
                string r = a.Relations[i];
                if (string.IsNullOrEmpty(r) || !r.StartsWith(kindPrefix, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                int colon = r.IndexOf(':');
                if (colon >= 0 && r.Substring(colon + 1).Trim().Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
