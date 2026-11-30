// NPC Minds - F-person-self / D18: structured SelfImage claims on LifeState (seed, stance, Truth).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSelfImage
    {
        public const string Protector = "protector of kin";
        public const string Private = "keeps to myself";
        public const string Provider = "provider for the house";

        /// <summary>Seed one lasting claim from occupation / drives when empty.</summary>
        public static void Ensure(NpcProfile p)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null)
                l.SelfImage = new List<string>();
            if (l.SelfImage.Count > 0)
                return;
            string claim = Provider;
            int str = 40;
            string job = (p.Occupation ?? "").ToLowerInvariant();
            if (job.Contains("guard") || job.Contains("priest") || job.Contains("healer"))
            {
                claim = Protector;
                str = 55;
            }
            else if (job.Contains("thief") || job.Contains("assassin") || l.Sociability < 35)
            {
                claim = Private;
                str = 50;
            }
            if (!string.IsNullOrEmpty(l.DriveValue) &&
                l.DriveValue.IndexOf("family", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                claim = Protector;
                str = Mathf.Max(str, 60);
            }
            if (!string.IsNullOrEmpty(l.DriveValue) &&
                l.DriveValue.IndexOf("alone", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                claim = Private;
                str = Mathf.Max(str, 55);
            }
            Set(p, claim, str);
        }

        public static void Set(NpcProfile p, string claim, int strength)
        {
            if (p == null || string.IsNullOrEmpty(claim))
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null)
                l.SelfImage = new List<string>();
            l.SelfImage.Clear();
            l.SelfImage.Add(claim + "|" + Mathf.Clamp(strength, 1, 100) + "|" + NpcWorldStore.Today());
        }

        /// <summary>F-cycle-self: real PersonCycle deeds reshape SelfImage (D18 slow layer).</summary>
        public static void FromDeed(NpcProfile p, string deed)
        {
            if (p == null || string.IsNullOrEmpty(deed))
                return;
            string want = null;
            int bump = 0;
            if (deed == "tended_kin" || deed == "shared_food")
            {
                want = Protector;
                bump = 6;
            }
            else if (deed == "got_advice" || deed == "found_food")
            {
                want = Provider;
                bump = 4;
            }
            else if (deed == "kept_watch")
            {
                want = Private;
                bump = 5;
            }
            else if (deed == "broke_vow")
            {
                // Reason: CONNECT §23 — failing a kin vow weakens the protector self-image.
                Ensure(p);
                int cur = Strength(p, "protector");
                if (cur > 0)
                    Set(p, Protector, Mathf.Clamp(cur - 8, 1, 100));
                return;
            }
            else
                return;
            Ensure(p);
            // Reason: match claim text loosely ("protector of kin" via "protector").
            string part = want.Split(' ')[0];
            int cur2 = Strength(p, part);
            Set(p, want, Mathf.Clamp(Mathf.Max(cur2, 30) + bump, 1, 100));
        }

        public static int Strength(NpcProfile p, string claimPart)
        {
            if (p == null || string.IsNullOrEmpty(claimPart))
                return 0;
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null)
                return 0;
            for (int i = 0; i < l.SelfImage.Count; i++)
            {
                string row = l.SelfImage[i];
                if (row == null) continue;
                string[] parts = row.Split('|');
                if (parts.Length < 2) continue;
                if (parts[0].IndexOf(claimPart, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                int s;
                if (int.TryParse(parts[1], out s))
                    return s;
            }
            return 0;
        }

        /// <summary>How they meet a kin crisis: ask_help / keep_private / seek_advice.</summary>
        public static string ChooseKinStance(NpcProfile p)
        {
            Ensure(p);
            int care = Strength(p, "protector");
            int provide = Strength(p, "provider");
            int alone = Strength(p, "keeps to myself") + Strength(p, "alone");
            LifeState life = NpcSimStore.Life(p);
            // Reason: D18 Values — live DriveValue must steer kin stance, not only seed SelfImage once.
            bool familyDrive = false, aloneDrive = false;
            if (!string.IsNullOrEmpty(life.DriveValue))
            {
                string dv = life.DriveValue;
                familyDrive = dv.IndexOf("family", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              dv.IndexOf("kin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              dv.IndexOf("protect", StringComparison.OrdinalIgnoreCase) >= 0;
                aloneDrive = dv.IndexOf("alone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             dv.IndexOf("privacy", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (!string.IsNullOrEmpty(life.DriveFear) &&
                life.DriveFear.IndexOf("alone", StringComparison.OrdinalIgnoreCase) >= 0)
                familyDrive = true;
            // Reason: D18 Values — DriveAim must steer choose, not only seed Goal text.
            if (!string.IsNullOrEmpty(life.DriveAim))
            {
                string da = life.DriveAim;
                if (da.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    da.IndexOf("protect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    da.IndexOf("family", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    da.IndexOf("kin", StringComparison.OrdinalIgnoreCase) >= 0)
                    familyDrive = true;
                if (da.IndexOf("alone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    da.IndexOf("privacy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    da.IndexOf("solitude", StringComparison.OrdinalIgnoreCase) >= 0)
                    aloneDrive = true;
            }
            if (familyDrive && !aloneDrive)
                return "ask_help";
            if (aloneDrive && !familyDrive)
                return "keep_private";
            // Reason: D18 Personality — high Empathy/Loyalty must open care even when SelfImage is private.
            if (life.Empathy >= 70 && !aloneDrive)
                return "ask_help";
            if (life.Loyalty >= 70 && !aloneDrive)
                return "ask_help";
            if (life.Generosity >= 70 && !aloneDrive)
                return "ask_help";
            // Reason: D18 Personality — high Honesty opens kin trouble rather than hiding it.
            if (life.Honesty >= 70 && !aloneDrive)
                return "ask_help";
            // Reason: D18 Personality — high Ambition will not leave a kin crisis private (standing).
            if (life.Ambition >= 70 && !aloneDrive)
                return "ask_help";
            // Reason: D18 Personality — low Patience rushes into open care instead of quiet watch.
            if (life.Patience > 0 && life.Patience < 35 && !aloneDrive)
                return "ask_help";
            if (life.Sociability > 0 && life.Sociability <= 25 && !familyDrive)
                return "keep_private";
            // Reason: D18 Personality — low Courage keeps kin trouble private unless drives/empathy already opened care.
            if (life.Courage > 0 && life.Courage < 35 && !familyDrive &&
                life.Empathy < 70 && life.Loyalty < 70 && life.Generosity < 70 &&
                life.Honesty < 70 && life.Ambition < 70)
                return "keep_private";
            // Reason: D18 Personality — high Caution keeps kin trouble quiet before counsel or open care.
            if (life.Caution >= 70 && !familyDrive &&
                life.Empathy < 70 && life.Loyalty < 70 && life.Generosity < 70 &&
                life.Honesty < 70 && life.Ambition < 70)
                return "keep_private";
            // Reason: D18 Personality — high Curiosity weighs counsel before open care or private watch.
            if (life.Curiosity >= 70 && !aloneDrive &&
                life.Empathy < 70 && life.Loyalty < 70 && life.Generosity < 70 &&
                life.Honesty < 70 && life.Ambition < 70)
                return "seek_advice";
            // Reason: protector asks openly; private keeps quiet; provider seeks measured advice.
            if (care >= alone + 15 && care >= provide)
                return "ask_help";
            if (alone >= care + 15 && alone >= provide)
                return "keep_private";
            return "seek_advice";
        }

        /// <summary>Bias for AgentTick/habits: positive favors care_kin / ask neighbour.</summary>
        public static int Bias(NpcProfile p, string action)
        {
            Ensure(p);
            if (string.IsNullOrEmpty(action))
                return 0;
            string a = action.ToLowerInvariant();
            int care = Strength(p, "protector") + Strength(p, "provider") / 2;
            int alone = Strength(p, "keeps to myself");
            if (a.Contains("care") || a.Contains("kin") || a.Contains("help") || a.Contains("ask"))
                return care - alone / 2;
            if (a.Contains("hide") || a.Contains("ignore") || a.Contains("alone"))
                return alone - care / 2;
            return 0;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Ensure(p);
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null || l.SelfImage.Count == 0)
                return;
            string[] parts = l.SelfImage[0].Split('|');
            if (parts.Length < 1 || string.IsNullOrEmpty(parts[0]))
                return;
            sb.Append("How you see yourself: ").Append(parts[0])
              .Append(". Let that shape what you ask for and what you refuse.\n");
        }

        public static string Truth(NpcProfile p, string playerLine)
        {
            Ensure(p);
            LifeState l = NpcSimStore.Life(p);
            if (l.SelfImage == null || l.SelfImage.Count == 0)
                return "";
            string[] parts = l.SelfImage[0].Split('|');
            if (parts.Length < 1 || string.IsNullOrEmpty(parts[0]))
                return "";
            return "\n(The truth the game knows: you see yourself as '" + parts[0] +
                   "'. Do not claim a contradictory self-image. " + NpcBrain.GameTag + ")";
        }
    }
}
