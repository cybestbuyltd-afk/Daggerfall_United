// NPC Minds - F-witch-foe: witch accusation prefers coldest labeled foe first.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-witch-foe: who the accuser names (heal + SocietyDrama.Suspicion).</summary>
    public static class NpcWitchFoe
    {
        /// <summary>Coldest enemy/rival, else odd marks, else coldest home (WitchPick).</summary>
        public static NpcProfile Accused(NpcProfile accuser, List<NpcProfile> folk, System.Random rng)
        {
            if (accuser == null || folk == null) return null;
            // Reason: F-witch-foe — RelationTo first enemy ignored colder labeled foes.
            NpcProfile foe = NpcFoePick.Among(accuser, folk, rng);
            if (foe != null)
                return foe;
            var odd = folk.FindAll(o => o != null && o != accuser && o.Status == "home" &&
                                        ((o.Secret != null && o.Secret.Contains("magic")) || o.Occupation == "herbalist" || o.Occupation == "alchemist" ||
                                         (o.Personality != null && (o.Personality.Contains("melancholy") || o.Personality.Contains("quiet")))));
            if (odd.Count > 0)
                return NpcWitchPick.AmongOdd(accuser, odd, rng);
            var home = folk.FindAll(o => o != null && o != accuser && o.Status == "home");
            return NpcWitchPick.AmongOdd(accuser, home, rng);
        }
    }
}
