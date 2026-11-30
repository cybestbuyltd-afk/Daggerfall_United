// NPC Minds - names for people the simulation brings into the world (newcomers, merchants, rivals, recruits).
// Each new person gets a name nobody already known to the mod has, so the journal never mixes up two people.
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcNames
    {
        const int Tries = 12;
        static readonly System.Random Own = new System.Random();

        /// <summary>A Breton full name not yet borne by any known person.</summary>
        public static string Fresh(bool female)
        {
            return Fresh(female, Own);
        }

        /// <summary>A Breton full name not yet borne by any known person, drawn with the caller's dice.</summary>
        public static string Fresh(bool female, System.Random rng)
        {
            var taken = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
                taken.Add(p.Name);
            Genders g = female ? Genders.Female : Genders.Male;
            string name = "";
            // Reason: NameHelper draws from DFU's global DFRandom, which the game reseeds itself (towns, buildings) -
            // called back to back it gave eleven people the name "Elara Moorham". Seed it from our dice and put the
            // game's seed back afterwards so its own towns and buildings come out as before. The Seed property (not
            // SaveSeed, whose single slot DFU uses itself) keeps the low 32 bits, the only ones rand() reads.
            uint seed = DFRandom.Seed;
            try
            {
                for (int i = 0; i < Tries; i++)
                {
                    DFRandom.srand(rng.Next());
                    name = DaggerfallUnity.Instance.NameHelper.FullName(NameHelper.BankTypes.Breton, g);
                    if (!taken.Contains(name))
                        break;
                }
            }
            finally
            {
                DFRandom.Seed = seed;
            }
            return name;
        }

        /// <summary>Rewrites a generated bio after the person's trade or town changed; a bio the AI wrote is kept.</summary>
        public static void RefreshBio(NpcProfile p)
        {
            if (string.IsNullOrEmpty(p.Bio) || p.Bio.StartsWith(p.Name + " is a "))
                p.Bio = NpcProfileStore.OfflineBio(p);
        }
    }
}
