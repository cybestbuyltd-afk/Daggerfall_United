// NPC Minds - what a person was told in talk shifts a belief of theirs about somebody, a little at a time.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBeliefApply
    {
        public static void Apply(NpcProfile p, NpcReply r)
        {
            if (string.IsNullOrEmpty(r.BeliefAbout) || string.IsNullOrEmpty(r.BeliefClaim) || r.BeliefChange == 0)
                return;
            string about = NpcProfileStore.Clip(r.BeliefAbout, 40);
            string claim = System.Text.RegularExpressions.Regex.Replace(NpcProfileStore.Clip(r.BeliefClaim, 20), "[^a-z ]", "").Trim();
            about = about.Replace("|", "");
            if (claim.Length == 0 || about.Length == 0 || about == p.Name)
                return;
            // Reason: words shift a belief gradually; one sentence should not convict or clear anyone.
            int shift = NpcDailyCap.Take(p, "belief", Mathf.Clamp(r.BeliefChange, -25, 25), NpcDailyCap.BeliefPerDay, false);
            if (shift != 0)
            {
                SocietyDrama.AdjustBelief(p, claim, about, shift);
                NpcProfileStore.AddMemory(p, SocietyDrama.SwayedBy + about + (shift > 0 ? " is" : " is not") + " a " + claim + ".");
            }
        }
    }
}
