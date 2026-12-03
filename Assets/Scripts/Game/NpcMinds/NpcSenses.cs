// NPC Minds - what an NPC can see and judge for themselves: the player's clothes, armour and weapons,
// rain on their cloak, signs of vampirism or lycanthropy, guild ranks, and the player's true record,
// which sharp-witted people use to catch lies and boasts.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcSenses
    {
        const int LieOpinion = -4, LieStanding = -2, MaxFoes = 25;

        static readonly string[] SharpWords = { "suspicious", "observant", "sarcastic", "stern", "greedy", "gruff", "proud", "sceptic", "shrewd", "clever" };
        static readonly string[] TrustingWords = { "cheerful", "dreamer", "nervous", "warm", "boastful", "naive", "kind", "gullible" };

        /// <summary>Prompt lines: how the player looks right now and what this NPC notices.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            sb.Append("How the player looks: ").Append(Outfit(pe)).Append(".\n");

            GameManager gm = GameManager.Instance;
            if (gm.WeatherManager != null && !gm.PlayerEnterExit.IsPlayerInside && (gm.WeatherManager.IsRaining || gm.WeatherManager.IsStorming))
                sb.Append("The player is soaked through by the rain.\n");
            else if (gm.WeatherManager != null && !gm.PlayerEnterExit.IsPlayerInside && gm.WeatherManager.IsSnowing)
                sb.Append("Snow clings to the player's cloak and hair.\n");

            bool sharp = IsSharp(p);
            if (gm.PlayerEffectManager != null && !pe.IsInBeastForm)
            {
                bool night = DaggerfallUnity.Instance.WorldTime.Now.IsNight;
                if (gm.PlayerEffectManager.HasVampirism() && (sharp || night || DailyRoll(p, 3)))
                    sb.Append("Something is wrong with the player: deathly pale skin, cold breath, eyes that catch the light like a cat's. " +
                              "You suspect a vampire, though you cannot be sure. React as fits you: fear, disgust, morbid curiosity, or careful silence.\n");
                else if (gm.PlayerEffectManager.HasLycanthropy() && (sharp || DailyRoll(p, 4)))
                    sb.Append("The player smells faintly of wet fur and blood, and their eyes are restless and wild. Werewolf tales come to mind.\n");
            }

            string guilds = Guilds();
            if (guilds.Length > 0)
                sb.Append("The player is known as: ").Append(guilds).Append(".\n");
            sb.Append("Your wits: ").Append(WitsText(p)).Append('\n');
        }

        /// <summary>The player's true record and how to treat boasts that do not fit it.</summary>
        public static void Truth(StringBuilder sb)
        {
            WorldState w = NpcWorldStore.World;
            sb.Append("What is truly known of the player's record (use it to judge boasts): finished ").Append(w.QuestsDone)
              .Append(" tasks, failed ").Append(w.QuestsFailed).Append(", slain ").Append(w.KillCount).Append(" foes");
            if (w.FoesSlain.Count > 0)
                sb.Append(" (among them: ").Append(string.Join(", ", NpcWorldStore.Last(w.FoesSlain, 12).ToArray())).Append(')');
            sb.Append(".\n");
            sb.Append("If the player boasts of deeds, titles, ranks or wealth that do not fit this record, nobody has heard of, or contradict what you saw, ")
              .Append("they may be lying. Sharp people catch it and say so; trusting people may believe it. When you catch a lie, set caught_lie true.\n");
        }

        public static void ApplyLie(NpcProfile p, NpcReply r)
        {
            NpcSession s = NpcSession.Current;
            if (!r.CaughtLie || (s != null && s.Profile == p && s.LieCaught))
                return;
            if (s != null && s.Profile == p)
                s.LieCaught = true;
            p.Disposition = Mathf.Clamp(p.Disposition + LieOpinion, -100, 100);
            NpcProfileStore.AddMemory(p, "I caught the stranger in a lie.");
            NpcTreatment.Note(p, NpcTreatment.Lied, -8, "lied to you and you caught it");
            NpcWorldStore.AddGossip(NpcWorldStore.Town(p.Region, p.Town), p.Name + " caught the stranger telling tall tales.", LieStanding);
        }

        /// <summary>Called on every kill so boasts can be checked against real deeds.</summary>
        public static void RecordKill(string foe)
        {
            WorldState w = NpcWorldStore.World;
            w.KillCount++;
            if (!string.IsNullOrEmpty(foe) && !w.FoesSlain.Contains(foe))
            {
                w.FoesSlain.Add(foe);
                NpcProfileStore.TrimList(w.FoesSlain, MaxFoes);
            }
        }

        public static bool IsSharp(NpcProfile p)
        {
            if (p.Occupation == "priest" || p.Occupation == "guard" || p.Occupation == "merchant")
                return true;
            return HasWord(p.Personality, SharpWords);
        }

        static bool IsTrusting(NpcProfile p)
        {
            return p.Occupation == "child" || HasWord(p.Personality, TrustingWords);
        }

        static string WitsText(NpcProfile p)
        {
            if (IsSharp(p))
                return "sharp and hard to fool - you notice lies, boasts and things that do not add up.";
            if (IsTrusting(p))
                return "trusting and easily impressed - you believe most of what you hear unless it is plainly absurd.";
            return "ordinary - you believe what sounds plausible and doubt wild claims.";
        }

        static bool HasWord(string text, string[] words)
        {
            string t = (text ?? "").ToLowerInvariant();
            foreach (string w in words)
                if (t.Contains(w))
                    return true;
            return false;
        }

        /// <summary>Same answer all day for the same person, so a suspicion does not flicker between replies.</summary>
        static bool DailyRoll(NpcProfile p, int oneIn)
        {
            int h = (p.Key.GetHashCode() ^ (NpcProfileStore.CurrentDay() * 7919)) & 0x7fffffff;
            return h % oneIn == 0;
        }

        static string Outfit(PlayerEntity pe)
        {
            var parts = new List<string>();
            DaggerfallWorkshop.Game.Items.ItemEquipTable eq = pe.ItemEquipTable;
            string chest = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.ChestArmor);
            string shirt = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.ChestClothes);
            string legs = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.LegsArmor);
            string trousers = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.LegsClothes);
            if (chest != null) parts.Add("wearing a " + chest);
            else if (shirt != null) parts.Add("dressed in a " + shirt);
            if (legs != null) parts.Add(legs);
            else if (trousers != null && chest == null) parts.Add(trousers);
            string head = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.Head);
            if (head != null) parts.Add("a " + head + " on the head");
            string cloak = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.Cloak1) ?? Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.Cloak2);
            if (cloak != null) parts.Add("a " + cloak);
            string weapon = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.RightHand);
            string off = Name(eq, DaggerfallWorkshop.Game.Items.EquipSlots.LeftHand);
            if (weapon != null) parts.Add("carrying a " + weapon);
            if (off != null) parts.Add("and a " + off);
            if (chest == null && shirt == null && legs == null && trousers == null)
                return "nearly naked - hardly a stitch of clothing";
            if (chest == null && shirt == null)
                return "bare-chested, " + string.Join(", ", parts.ToArray());
            return string.Join(", ", parts.ToArray());
        }

        static string Name(DaggerfallWorkshop.Game.Items.ItemEquipTable eq, DaggerfallWorkshop.Game.Items.EquipSlots slot)
        {
            if (eq == null)
                return null;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = eq.GetItem(slot);
            if (item == null)
                return null;
            string name = item.LongName;
            return string.IsNullOrEmpty(name) ? null : name.ToLowerInvariant();
        }

        static string Guilds()
        {
            var names = new List<string>();
            try
            {
                foreach (DaggerfallWorkshop.Game.Guilds.IGuild g in GameManager.Instance.GuildManager.GetMemberships())
                {
                    if (names.Count >= 4)
                        break;
                    string title = g.GetTitle();
                    names.Add((string.IsNullOrEmpty(title) ? "member" : title) + " of the " + g.GetGuildName());
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds guilds: " + ex.Message);
            }
            return string.Join("; ", names.ToArray());
        }
    }
}
