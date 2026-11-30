// NPC Minds - F-newcomer-hire: arrivals prefer a trusted shop, not the first HasShop Find.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-newcomer-hire: which shop hires a newcomer (heal + Newcomer settle).</summary>
    public static class NpcShopHirePick
    {
        static bool JobFit(NpcProfile shop, string job)
        {
            if (string.IsNullOrEmpty(job))
                return true;
            string occ = shop.Occupation ?? "";
            string name = shop.ShopName ?? "";
            return occ.IndexOf(job, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf(job, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Among living shop owners, prefer highest HireScore for the worker (job fit tip).</summary>
        public static NpcProfile Among(NpcProfile worker, List<NpcProfile> folk, string job, System.Random rng)
        {
            if (worker == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            bool anyFit = false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x == worker || !x.HasShop || !SocietySim.CanAct(x))
                    continue;
                bool fit = JobFit(x, job);
                if (!string.IsNullOrEmpty(job) && fit)
                    anyFit = true;
            }
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x == worker || !x.HasShop || !SocietySim.CanAct(x))
                    continue;
                // Reason: F-newcomer-hire — when any job-fit shop exists, skip non-fit; else any shop.
                if (anyFit && !JobFit(x, job))
                    continue;
                // Reason: F-newcomer-hire — first Find ignored HireScore/TiesRich; warm shops hire first.
                int score = NpcBusiness.HireScore(x, worker) * 10;
                int noise = rng != null ? rng.Next(0, 5) : 0;
                int s = score + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }

        /// <summary>F-hire-hand: among free hands, prefer highest HireScore for the shop.</summary>
        public static NpcProfile AmongHands(NpcProfile shop, List<NpcProfile> folk)
        {
            if (shop == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile w = folk[i];
                if (w == null || w == shop || !SocietySim.CanAct(w) || w.HasShop ||
                    !string.IsNullOrEmpty(w.EmployerKey) || w.Occupation == "child")
                    continue;
                string job = w.Occupation ?? "";
                // Reason: F-staff-hand — StaffUp never hired guards/thieves/adventurers/priests.
                if (job == "guard" || job == "thief" || job == "adventurer" || job == "priest")
                    continue;
                // Reason: F-hire-hand — first free-hand Find ignored HireScore/TiesRich.
                int score = NpcBusiness.HireScore(shop, w);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = w;
                }
            }
            return best;
        }
    }
}
