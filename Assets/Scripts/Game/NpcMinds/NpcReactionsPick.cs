// NPC Minds - who joins a fight the player picked: a defender close to the offended one, or a mob of those who like the player least.
using System.Collections.Generic;

namespace NpcMinds
{
    public static partial class NpcReactions
    {
        /// <summary>Warmest close brawler; otherwise the toughest neighbour who dislikes the player.</summary>
        static NpcProfile FindDefender(NpcProfile p)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            // Reason: F-defend-close — RelationTo first family/friend missed warmer later close rows.
            NpcProfile close = NpcDefendPick.Among(p, folk, null);
            if (close != null)
                return close;
            return NpcDefendPick.ToughFallback(p, folk);
        }

        /// <summary>The offended NPC (if able) and the townsfolk who like the player least.</summary>
        static List<NpcProfile> MobMembers(NpcProfile p)
        {
            var mob = new List<NpcProfile>();
            if (CanBrawl(p))
                mob.Add(p);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            folk.Sort((a, b) => a.Disposition.CompareTo(b.Disposition));
            foreach (NpcProfile o in folk)
            {
                if (mob.Count >= MobSize)
                    break;
                if (o.Key != p.Key && CanBrawl(o) && o.Disposition < 20)
                    mob.Add(o);
            }
            return mob;
        }

        static bool CanBrawl(NpcProfile o)
        {
            return o != null && !o.Protected && SocietySim.CanAct(o) && o.Key != NpcWorldStore.World.CompanionKey;
        }
    }
}
