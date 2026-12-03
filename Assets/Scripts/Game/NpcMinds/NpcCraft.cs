// NPC Minds - people really make what they promised. When a task brings someone the things they asked for so they can
// make something ("bring me herbs so I can brew a tonic", "a candle to make you a charm"), the game makes that real
// item: it goes to the player when it was promised to them, otherwise into the maker's own goods, to keep or sell.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcCraft
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        public const string MadePrefix = "I crafted ";
        const int DealLines = 12;

        static readonly Regex Make = new Regex(@"\b((make|makes|making)(?!\s+(sure|certain|it\b|do\b|way|my\s+way|your\s+way|haste|amends|peace|time|a\s+living|a\s+deal|camp|ready|me\s+(happy|sad|glad|wonder|think|feel)))|craft\w*|forg(e|es|ing)|brew\w*|mix(es|ing)?|prepar(e|es|ing)|creat(e|es|ing)|build|sew\w*|stitch\w*|weav\w*|carv\w*|fashion\w*|enchant\w*|cook\w*|bak(e|es|ing)|fletch\w*|distil\w*|concoct\w*|tan|tanning)\b", I);
        static readonly Regex ForPlayer = new Regex(@"\b((make|forge|brew|craft|sew|build|fashion|prepare|mix|create|carve|bake|cook|weave|enchant)\s+(you|one\s+for\s+you)|for\s+you\b|for\s+your|yours\b|your\s+reward|you('ll|\s+will)?\s+(get|have|receive|can\s+have)|give\s+(it|them|one)\s+to\s+you|in\s+return)", I);
        static readonly Regex PotionWords = new Regex(@"\b(potions?|elixirs?|tonics?|draughts?|salves?|remed(y|ies)|poultices?|philt(er|re)s?|antidotes?)\b", I);

        static readonly DaggerfallWorkshop.Game.Items.ItemGroups[] Groups =
        {
            DaggerfallWorkshop.Game.Items.ItemGroups.Weapons, DaggerfallWorkshop.Game.Items.ItemGroups.Armor,
            DaggerfallWorkshop.Game.Items.ItemGroups.MensClothing, DaggerfallWorkshop.Game.Items.ItemGroups.WomensClothing,
            DaggerfallWorkshop.Game.Items.ItemGroups.Jewellery, DaggerfallWorkshop.Game.Items.ItemGroups.UselessItems2,
            DaggerfallWorkshop.Game.Items.ItemGroups.ReligiousItems, DaggerfallWorkshop.Game.Items.ItemGroups.Gems,
        };
        static List<KeyValuePair<string, int[]>> names;   // lower-case item name -> { group, template index }

        /// <summary>"Can you make me...?": the prompt truth that making is real, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !Make.IsMatch(playerLine))
                return "";
            return "\n(The truth the game knows: you can really make it if the stranger brings what you need - ask only for real " +
                   "things (herbs or plants from the wild, or something sold in this town). When they hand them over the game makes " +
                   "the item for real: it goes to them if you promised it to them, else into your goods. Name the item plainly. " + NpcBrain.GameTag + ")";
        }

        /// <summary>The last lines of talk with this NPC, for the words of a deal.</summary>
        public static string Recent(NpcProfile p)
        {
            int from = Mathf.Max(0, p.Chat.Count - DealLines);
            return string.Join(" ", p.Chat.GetRange(from, p.Chat.Count - from).ToArray());
        }

        /// <summary>
        /// A deal for things to make something with is done: the real item is made. deal = why they wanted the things,
        /// materials = what was brought. Returns a line for the player ("" or starting with a space).
        /// </summary>
        public static string Made(NpcProfile p, string deal, string materials)
        {
            if (p == null || string.IsNullOrEmpty(deal))
                return "";
            Match m = Make.Match(deal);
            if (!m.Success)
                return "";
            // Reason: the product is named after the making word ("forge you a sword from the iron"), never the materials.
            string tail = deal.Substring(m.Index);
            string kind;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item;
            try { item = Product(tail, materials ?? "", out kind); }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds craft: " + ex.Message);
                return "";
            }
            if (item == null)
                return "";
            string name = item.LongName;
            // Reason: the deal's own words record what was promised earlier; the judged reply can only add that the NPC hands it over now.
            bool handsNow = NpcMeaning.Judged && NpcGoods.Shared(NpcMeaning.Now.GivesItem, name) > 0;
            bool theirs = handsNow || ForPlayer.IsMatch(tail);
            if (handsNow)
                NpcMeaning.Now.GivesItem = "";
            // #region agent log
            if (NpcMeaning.Judged)
                NpcHandover.Dbg("H47", "crafted judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(name) + ",\"handsNow\":" + NpcHandover.B(handsNow) + "}");
            // #endregion
            if (theirs)
            {
                GameManager.Instance.PlayerEntity.Items.AddItem(item);
                NpcOwnWordKeep.Gave(p, name);
            }
            else
                p.Goods.Insert(0, kind);
            UseUp(p, materials);
            NpcProfileStore.AddMemory(p, MadePrefix + name + " from the " + NpcProfileStore.Clip(materials, 80) + " the stranger brought" +
                                         (theirs ? " and gave it to them, as I promised." : "; it is in my goods now, to keep or sell."));
            NpcProfileStore.AddChat(p, "Game note", p.Name + " really made " + name + (theirs ? " and gave it to the stranger." : " and keeps it in their goods."));
            // #region agent log
            NpcHandover.Dbg("H39", "crafted", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(name) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"theirs\":" + NpcHandover.B(theirs) + "}");
            // #endregion
            return theirs ? " " + p.Name + " makes you " + name + " - it is in your pack."
                          : " " + p.Name + " makes " + name + " from them and keeps it in " + (p.Gender == "Female" ? "her" : "his") + " goods.";
        }

        /// <summary>The materials are used up: one held item they name goes.</summary>
        static void UseUp(NpcProfile p, string materials)
        {
            string mat = (materials ?? "").ToLowerInvariant();
            for (int i = 0; i < p.Held.Count; i++)
                foreach (string w in NpcHeld.NameOf(p.Held[i]).ToLowerInvariant().Split(' '))
                    if (w.Length > 3 && mat.Contains(w))
                    {
                        p.Held.RemoveAt(i);
                        return;
                    }
        }

        /// <summary>The real item the words name first (a potion by the effect it names), with its goods kind, or null.</summary>
        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Product(string tail, string materials, out string kind)
        {
            kind = null;
            string t = tail.ToLowerInvariant(), mat = materials.ToLowerInvariant();
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            var clothes = pe.Gender == DaggerfallWorkshop.Game.Entity.Genders.Female
                ? DaggerfallWorkshop.Game.Items.ItemGroups.MensClothing : DaggerfallWorkshop.Game.Items.ItemGroups.WomensClothing;
            int[] best = null;
            int bestAt = int.MaxValue, bestLen = 0;
            foreach (KeyValuePair<string, int[]> n in Names())
            {
                if (n.Value[0] == (int)clothes || mat.Contains(n.Key))
                    continue;
                Match m = Regex.Match(t, @"\b" + Regex.Escape(n.Key) + @"(e?s)?\b");
                if (m.Success && (m.Index < bestAt || (m.Index == bestAt && n.Key.Length > bestLen)))
                {
                    best = n.Value;
                    bestAt = m.Index;
                    bestLen = n.Key.Length;
                }
            }
            Match potion = PotionWords.Match(t);
            if (potion.Success && potion.Index < bestAt)
            {
                int key = PotionKey(t);
                kind = "potion:" + key;
                return key != 0 ? DaggerfallWorkshop.Game.Items.ItemBuilder.CreatePotion(key) : null;
            }
            if (best == null)
                return null;
            var group = (DaggerfallWorkshop.Game.Items.ItemGroups)best[0];
            if (group == DaggerfallWorkshop.Game.Items.ItemGroups.Weapons)
            {
                var weapon = (DaggerfallWorkshop.Game.Items.Weapons)best[1];
                var metal = Material(t + " " + mat, DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron);
                kind = "weapon:" + weapon + ":" + metal;
                return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(weapon, metal);
            }
            if (group == DaggerfallWorkshop.Game.Items.ItemGroups.Armor)
            {
                var armor = (DaggerfallWorkshop.Game.Items.Armor)best[1];
                var metal = Material(t + " " + mat, DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Leather);
                kind = "armor:" + armor + ":" + metal;
                return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateArmor(pe.Gender, pe.Race, armor, metal);
            }
            kind = "item:" + best[0] + ":" + best[1];
            return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem(group, best[1]);
        }

        /// <summary>The material the words name ("an elven sword"), or the plain one.</summary>
        static T Material<T>(string text, T plain) where T : struct
        {
            foreach (T v in System.Enum.GetValues(typeof(T)))
            {
                string n = v.ToString().ToLowerInvariant();
                if (n != "none" && !char.IsDigit(n[n.Length - 1]) && Regex.IsMatch(text, @"\b" + n + @"\b"))
                    return v;
            }
            return plain;
        }

        /// <summary>The potion recipe whose effect the words name best ("cure poison", "stamina"); healing when none do.</summary>
        static int PotionKey(string t)
        {
            var broker = GameManager.Instance.EntityEffectBroker;
            if (broker == null)
                return 0;
            int best = 0, heal = 0, bestScore = 0;
            foreach (int k in broker.GetPotionRecipeKeys())
            {
                var effect = broker.GetPotionRecipeEffect(broker.GetPotionRecipe(k));
                if (effect == null)
                    continue;
                if (effect.Key == DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.HealHealth.EffectKey && heal == 0)
                    heal = k;
                int score = 0;
                foreach (string w in (effect.Key.Replace('-', ' ') + " " + effect.DisplayName).ToLowerInvariant().Split(' ', '-', '(', ')'))
                    if (w.Length >= 4 && Regex.IsMatch(t, @"\b" + Regex.Escape(w.Substring(0, 4))))
                        score++;
                if (score > bestScore)
                {
                    best = k;
                    bestScore = score;
                }
            }
            return best != 0 ? best : heal;
        }

        static List<KeyValuePair<string, int[]>> Names()
        {
            if (names != null)
                return names;
            names = new List<KeyValuePair<string, int[]>>();
            DaggerfallWorkshop.Game.Items.ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;
            foreach (var g in Groups)
                foreach (object v in helper.GetEnumArray(g))
                {
                    int template = System.Convert.ToInt32(v);
                    DaggerfallConnect.FallExe.ItemTemplate it = helper.GetItemTemplate(template);
                    string n = (it.name ?? "").Trim().ToLowerInvariant();
                    if (n.Length >= 3)
                        names.Add(new KeyValuePair<string, int[]>(n, new[] { (int)g, template }));
                }
            // Reason: "make a cloak" names "Casual cloak" by its last word; the first item with that word stands for it.
            int full = names.Count;
            for (int i = 0; i < full; i++)
            {
                string[] w = names[i].Key.Split(' ');
                string head = w[w.Length - 1];
                if (w.Length > 1 && head.Length >= 3 && head != "water" && !names.Exists(x => x.Key == head))
                    names.Add(new KeyValuePair<string, int[]>(head, names[i].Value));
            }
            return names;
        }
    }
}
