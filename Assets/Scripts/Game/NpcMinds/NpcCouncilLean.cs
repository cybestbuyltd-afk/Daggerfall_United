// NPC Minds - council vote leans that need TiesRich (permit / ransom / tax).
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCouncilLean
    {
        /// <summary>F-permit-trust: raw lean for a building permit (heal + Stance).</summary>
        public static int Permit(NpcProfile voter, NpcProfile owner)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int s = (vl != null ? vl.Ambition / 3 : 0) + 15;
            if (owner == null) return s;
            if (Close(voter, owner.Name)) s += 35;
            if (Foe(voter, owner.Name)) s -= 45;
            s += NpcTiesRich.BallotLean(voter, owner);
            if (vl != null && owner.Occupation == voter.Occupation && vl.Generosity < 40) s -= 15;
            return s;
        }

        /// <summary>F-ransom-trust: raw lean to free a captive (heal + Stance).</summary>
        public static int Ransom(NpcProfile voter, NpcProfile captive, TownSim ts, int cost)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int s = (vl != null ? vl.Empathy / 2 + vl.Loyalty / 3 : 0);
            if (captive != null)
            {
                if (Close(voter, captive.Name)) s += 35;
                s += NpcTiesRich.BallotLean(voter, captive);
            }
            if (vl != null && vl.Generosity < 30) s -= 15;
            if (ts != null && ts.Purse < cost * 2) s -= 15;
            return s;
        }

        /// <summary>F-works-proposer: BallotLean tip toward the motion's proposer.</summary>
        public static int WorksProposer(NpcProfile voter, CouncilMotion m)
        {
            if (voter == null || m == null || string.IsNullOrEmpty(m.ByKey) || m.ByKey == voter.Key)
                return 0;
            NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
            return by == null ? 0 : NpcTiesRich.BallotLean(voter, by);
        }

        /// <summary>F-citizen-trust: empathy/need lean plus TiesRich toward petitioner.</summary>
        public static int Citizen(NpcProfile voter, CouncilMotion m, TownSim ts)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int s = (vl != null ? vl.Empathy / 2 + vl.Loyalty / 4 : 0) + 10;
            if (vl != null && vl.Generosity < 30) s -= 15;
            if (ts != null && m != null && ts.Purse < m.Cost * 2 && m.Cost > 0) s -= 15;
            if (m != null && m.Why != null &&
                (m.Why.Contains("hungry") || m.Why.Contains("killing") || m.Why.Contains("dirt")))
                s += 20;
            if (m != null && !string.IsNullOrEmpty(m.ByKey) && voter != null && m.ByKey != voter.Key)
            {
                NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
                if (by != null) s += NpcTiesRich.BallotLean(voter, by);
            }
            return s;
        }

        /// <summary>F-festival-trust: sociability lean plus TiesRich toward honoree/proposer.</summary>
        public static int Festival(NpcProfile voter, CouncilMotion m, TownSim ts)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int s = vl != null ? vl.Sociability / 2 + vl.Loyalty / 3 : 0;
            if (m != null && m.Why != null && voter != null && m.Why.Contains(voter.Name)) s += 30;
            if (vl != null && vl.Generosity < 30) s -= 15;
            if (ts != null && ts.Purse < 100) s -= 20;
            if (m != null && !string.IsNullOrEmpty(m.ByKey) && voter != null && m.ByKey != voter.Key)
            {
                NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
                if (by != null) s += NpcTiesRich.BallotLean(voter, by);
            }
            return s;
        }

        /// <summary>F-guards-trust: caution lean plus TiesRich toward the motion proposer.</summary>
        public static int Guards(NpcProfile voter, CouncilMotion m)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int s = vl != null ? vl.Caution / 2 + vl.Empathy / 4 : 0;
            if (vl != null && vl.Generosity < 30) s -= 10;
            if (voter != null && voter.Memories != null &&
                voter.Memories.Exists(x => x != null && (x.Contains("stole") || x.Contains("robbed"))))
                s += 25;
            if (vl != null && NpcLessonChoice.WantsWatch(vl)) s += 20;
            if (m != null && !string.IsNullOrEmpty(m.ByKey) && voter != null && m.ByKey != voter.Key)
            {
                NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
                if (by != null) s += NpcTiesRich.BallotLean(voter, by);
            }
            return s;
        }

        /// <summary>F-tax-trust: raise/cut lean plus TiesRich toward the proposer.</summary>
        public static int Tax(NpcProfile voter, CouncilMotion m, TownSim ts)
        {
            LifeState vl = NpcSimStore.Life(voter);
            int to;
            bool raise = m != null && ts != null && int.TryParse(m.Target, out to) && to > ts.TaxPercent;
            int s;
            if (raise)
                s = 20 + (vl != null ? vl.Caution / 3 - vl.Generosity / 6 : 0) -
                    (voter != null ? Mathf.Min(25, voter.Gold / 20) : 0);
            else
                s = 25 + (vl != null ? vl.Generosity / 4 : 0) +
                    (voter != null ? Mathf.Min(20, voter.Gold / 30) : 0);
            if (m != null && !string.IsNullOrEmpty(m.ByKey) && voter != null && m.ByKey != voter.Key)
            {
                NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
                if (by != null) s += NpcTiesRich.BallotLean(voter, by);
            }
            return s;
        }

        static bool Close(NpcProfile p, string name)
        {
            return p.Spouse == name || Tied(p, name, "friend", "family", "sweetheart", "parent", "child", "sibling");
        }

        static bool Foe(NpcProfile p, string name)
        {
            return Tied(p, name, "enemy", "rival");
        }

        static bool Tied(NpcProfile p, string name, params string[] kinds)
        {
            if (p == null || p.Relations == null) return false;
            foreach (string r in p.Relations)
                foreach (string k in kinds)
                    if (r.Equals(k + ": " + name, System.StringComparison.OrdinalIgnoreCase))
                        return true;
            return false;
        }
    }
}
