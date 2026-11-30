// NPC Minds - directional relationships (T5.01): affinity and trust from A toward B, independent of B→A.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTies
    {
        // Reason: 12 full Region|Town|… keys × ~1500 folk ballooned Sim JSON (~600KB); 8 packed locals is enough.
        const int MaxTies = 8;

        /// <summary>How A feels toward B: affinity -100..100 and trust 0..100 (stored on A's life).</summary>
        public static void Get(NpcProfile from, NpcProfile to, out int affinity, out int trust)
        {
            affinity = 0;
            trust = 50;
            if (from == null || to == null)
                return;
            LifeState l = NpcSimStore.Life(from);
            if (l.Ties == null)
                l.Ties = new List<string>();
            string row = Find(l.Ties, from.Key, to.Key);
            if (row == null)
                return;
            // Reason: keys are "Region|Town|…" or packed "~|…"; affinity/trust are always the last two fields.
            string[] p = row.Split('|');
            if (p.Length >= 3)
            {
                int.TryParse(p[p.Length - 2], out affinity);
                int.TryParse(p[p.Length - 1], out trust);
            }
            affinity = Mathf.Clamp(affinity, -100, 100);
            trust = Mathf.Clamp(trust, 0, 100);
        }

        /// <summary>Nudge A's view of B; does not change B's view of A.</summary>
        public static void Shift(NpcProfile from, NpcProfile to, int dAff, int dTrust, string why)
        {
            if (from == null || to == null || from.Key == to.Key)
                return;
            LifeState l = NpcSimStore.Life(from);
            if (l.Ties == null)
                l.Ties = new List<string>();
            int aff, trust;
            Get(from, to, out aff, out trust);
            aff = Mathf.Clamp(aff + dAff, -100, 100);
            trust = Mathf.Clamp(trust + dTrust, 0, 100);
            RemoveMatching(l.Ties, from.Key, to.Key);
            l.Ties.Add(PackTarget(from.Key, to.Key) + "|" + aff + "|" + trust);
            while (l.Ties.Count > MaxTies)
                l.Ties.RemoveAt(0);
            NpcHandover.Dbg("H209", "tie shift", "{\"from\":" + NpcHandover.Q(from.Name) + ",\"to\":" + NpcHandover.Q(to.Name) +
                ",\"aff\":" + aff + ",\"trust\":" + trust + ",\"dAff\":" + dAff + ",\"dTrust\":" + dTrust +
                ",\"why\":" + NpcHandover.Q(NpcProfileStore.Clip(why ?? "", 80)) + "}");
        }

        /// <summary>
        /// Before Sim serialize: rewrite same-town ties as "~|…" and cap length.
        /// Reason: full keys repeated on every row were a top Sim JSON cost after the ledger trim.
        /// </summary>
        public static int CompactAll(SimState s)
        {
            if (s == null || s.People == null)
                return 0;
            int changed = 0;
            for (int i = 0; i < s.People.Count; i++)
            {
                LifeState l = s.People[i];
                if (l == null || l.Ties == null || l.Ties.Count == 0)
                    continue;
                for (int t = 0; t < l.Ties.Count; t++)
                {
                    string row = l.Ties[t];
                    if (row == null || row.StartsWith("~|"))
                        continue;
                    string[] p = row.Split('|');
                    if (p.Length < 3)
                        continue;
                    int aff, trust;
                    int.TryParse(p[p.Length - 2], out aff);
                    int.TryParse(p[p.Length - 1], out trust);
                    string[] keyParts = new string[p.Length - 2];
                    Array.Copy(p, 0, keyParts, 0, p.Length - 2);
                    string targetKey = string.Join("|", keyParts);
                    string neu = PackTarget(l.Key, targetKey) + "|" + aff + "|" + trust;
                    if (neu != row)
                    {
                        l.Ties[t] = neu;
                        changed++;
                    }
                }
                while (l.Ties.Count > MaxTies)
                {
                    l.Ties.RemoveAt(0);
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>"Region|Town|" prefix of a person key (empty when the key is too short).</summary>
        static string TownPrefix(string key)
        {
            if (string.IsNullOrEmpty(key))
                return "";
            int a = key.IndexOf('|');
            if (a < 0)
                return "";
            int b = key.IndexOf('|', a + 1);
            if (b < 0)
                return key + "|";
            return key.Substring(0, b + 1);
        }

        /// <summary>Same-town targets store "~|rest" so Sim JSON does not repeat Region|Town on every tie.</summary>
        static string PackTarget(string ownerKey, string targetKey)
        {
            if (string.IsNullOrEmpty(targetKey))
                return "";
            string pre = TownPrefix(ownerKey);
            if (pre.Length > 0 && targetKey.StartsWith(pre))
                return "~|" + targetKey.Substring(pre.Length);
            return targetKey;
        }

        static string Find(List<string> ties, string ownerKey, string targetKey)
        {
            if (ties == null || string.IsNullOrEmpty(targetKey))
                return null;
            string packed = PackTarget(ownerKey, targetKey) + "|";
            string full = targetKey + "|";
            for (int i = 0; i < ties.Count; i++)
            {
                string row = ties[i];
                if (row == null)
                    continue;
                if (row.StartsWith(packed) || row.StartsWith(full))
                    return row;
            }
            return null;
        }

        static void RemoveMatching(List<string> ties, string ownerKey, string targetKey)
        {
            string packed = PackTarget(ownerKey, targetKey) + "|";
            string full = (targetKey ?? "") + "|";
            ties.RemoveAll(r => r != null && (r.StartsWith(packed) || r.StartsWith(full)));
        }
    }
}
