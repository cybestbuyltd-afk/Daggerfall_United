// NPC Minds - what an NPC claims becomes true. The AI lists each concrete claim of its reply ("claims"), and each
// one is made real in the world before the player reads it: a person in need gets a real quest with a reward, an item
// they sell is put in their stock, prices really change, a relative becomes a real person, their past becomes a fixed
// fact, news from another town is known there, a threat to the town becomes a real crisis, and a death, kidnapping
// or arrest really happens (within the settings and never to someone the player is bound to).
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FullSerializer;
using UnityEngine;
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
    public static class NpcClaims
    {
        const int MaxPerReply = 4;
        const int MaxPast = 10;
        const int PriceDays = 5, DiscountOpinion = 40;

        static readonly Regex Kin = new Regex(@"\b(brother|sister|father|mother|son|daughter|cousin|uncle|aunt|husband|wife|grandfather|grandmother|nephew|niece)\b", RegexOptions.IgnoreCase);
        static readonly Regex Male = new Regex(@"\b(brother|father|son|uncle|husband|grandfather|nephew)\b", RegexOptions.IgnoreCase);
        static readonly Regex Jobs = new Regex(@"\b(guard|smith|blacksmith|farmer|merchant|priest|fisher|hunter|miner|mage|soldier|sailor|innkeeper|baker|knight|scholar|healer|thief|labourer|carpenter|tailor)\b", RegexOptions.IgnoreCase);

        /// <summary>Prompt: the claims field, and the NPC's fixed past.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p.Past.Count > 0)
                sb.Append("Your own past (fixed facts you told before - never contradict them): ").Append(string.Join("; ", p.Past.ToArray())).Append(".\n");
            if (NpcMindsConfig.Settings.StrictTruth)
                return;
            sb.Append("claims: list every concrete thing you state that the game must make true, one object each ")
              .Append("{\"kind\":\"...\",\"who\":\"\",\"what\":\"\",\"where\":\"\",\"when\":\"\"}. Kinds: help (someone needs help: who, what), ")
              .Append("goods (an item you have for sale: what, e.g. \"elven longsword\"), price (your prices: what \"up\" or \"down\"), ")
              .Append("kin (a relative: who = full name, what = relation and work), past (a fact of your own past: what), ")
              .Append("elsewhere (an event in another real town: where, what), threat (a fear of trouble coming: what = fire, plague or famine - only a rumour), ")
              .Append("event (something that happened in this town: what). ")
              .Append("Never claim a death, kidnapping, arrest or disappearance - only the game decides those. Empty list if nothing.\n");
        }

        /// <summary>H259: StrictTruth blocks Apply so invented claims never enter the world.</summary>
        public static string TestStrictGate(NpcProfile p)
        {
            if (p == null)
                return "need npc";
            bool prev = NpcMindsConfig.Settings.StrictTruth;
            NpcMindsConfig.Settings.StrictTruth = true;
            int pastBefore = p.Past != null ? p.Past.Count : 0;
            var notes = new List<string>();
            var r = new NpcReply();
            r.Claims = new List<string[]>();
            r.Claims.Add(new string[] { "past", "", "I once slew a dragon alone", "", "" });
            Apply(p, r, notes);
            bool blocked = (p.Past == null || p.Past.Count == pastBefore) && notes.Count == 0;
            NpcMindsConfig.Settings.StrictTruth = prev;
            bool defOn = new NpcMindsSettings().StrictTruth;
            bool ok = blocked && defOn;
            NpcHandover.Dbg("H259", "strict truth gate", "{\"blocked\":" + NpcHandover.B(blocked) +
                ",\"defOn\":" + NpcHandover.B(defOn) + ",\"live\":" + NpcHandover.B(prev) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "blocked=" + blocked + " defOn=" + defOn + " live=" + prev + " ok=" + ok;
        }

        /// <summary>Makes the reply's claims real. Adds lines for the player to the notes.</summary>
        public static void Apply(NpcProfile p, NpcReply r, List<string> notes)
        {
            // Reason: StrictTruth forbids inventing outcomes - never apply AI claims into the world.
            if (NpcMindsConfig.Settings.StrictTruth)
                return;
            if (p == null || r == null || r.Claims == null)
                return;
            int done = 0;
            foreach (string[] c in r.Claims)
            {
                if (done >= MaxPerReply || c == null || c.Length < 5 || string.IsNullOrEmpty(c[0]))
                    continue;
                string note = One(p, r, c[0].Trim().ToLowerInvariant(), c[1].Trim(), c[2].Trim(), c[3].Trim(), c[4].Trim());
                if (note == null)
                    continue;
                done++;
                if (note.Length > 0 && !notes.Contains(note))
                    notes.Add(note);
            }
            if (done > 0)
            {
                NpcProfileStore.MarkDirty(); // Reason: claim batch must not dump Profiles mid-talk/chord.
                NpcWorldStore.MarkDirty();
            }
        }

        static string One(NpcProfile p, NpcReply r, string kind, string who, string what, string where, string when)
        {
            switch (kind)
            {
                case "help": return Help(p, who, what, where);
                case "goods": return Goods(p, what);
                case "price": return Price(p, what);
                case "kin": return MakeKin(p, who, what);
                case "past": return Past(p, what);
                case "elsewhere": return Elsewhere(p, where, what);
                case "threat": return Threat(p, what, where);
                case "event":
                    // Reason: an event that names a death, theft or attack stands only if the game has it on record.
                    if (what.Length == 0 || (NpcTruth.Happened.IsMatch(what) && !NpcTruth.Recorded(p, what, false))) return null;
                    NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), NpcProfileStore.Clip(what, 200) + " (told by " + p.Name + ")");
                    return "";
                case "sight": if (string.IsNullOrEmpty(r.Sight)) r.Sight = what; return "";
                case "trip": if (string.IsNullOrEmpty(r.Trip)) r.Trip = where.Length > 0 ? where : what; return "";
                case "death": case "kidnap": case "arrest": case "missing":
                    // Reason: AI words never kill, jail or take anyone - such claims are dropped unread.
                    // #region agent log
                    NpcHandover.Dbg("H16", "claim dropped", "{\"kind\":" + NpcHandover.Q(kind) + ",\"who\":" + NpcHandover.Q(who) + "}");
                    // #endregion
                    return null;
                default: return null;
            }
        }

        /// <summary>Someone needs help: a real need that becomes a quest with a reward when they ask the player.</summary>
        static string Help(NpcProfile p, string who, string what, string where)
        {
            if (what.Length == 0)
                return null;
            NpcProfile needy = Person(p, who, what) ?? p;
            string text = needy == p && who.Length > 0 && !Is(who, p) ? "On behalf of " + who + ": " + what : what;
            string questKind = "bounty", foe = "Rogue";
            bool theft = Regex.IsMatch(what, @"\b(steal\w*|stole|thie(f|ves)|robb\w*)\b", RegexOptions.IgnoreCase);
            if (!theft && Regex.IsMatch(what, @"\b(lost|find|retrieve|recover|stolen|took|heirloom|ring|amulet|dagger|locket|keepsake)\b", RegexOptions.IgnoreCase))
            {
                questKind = "retrieve";
                foe = "Skeletal_warrior";
            }
            if (Regex.IsMatch(what, @"\b(rats?|spiders?)\b.*\b(house|home|cellar|attic|shop|basement)\b", RegexOptions.IgnoreCase))
            {
                questKind = "clear_house";
                foe = Regex.IsMatch(what, @"\bspiders?\b", RegexOptions.IgnoreCase) ? "Spider" : "Giant_rat";
            }
            else if (Regex.IsMatch(what, @"\b(steal\w*|stole|thie(f|ves)|robb\w*)\b", RegexOptions.IgnoreCase))
                foe = "Thief";
            else
            {
                MobileTypes type; string label; int count;
                if (NpcSightings.Creature(what, out type, out label, out count))
                    foe = QuestFoe(type);
            }
            if (NpcNeeds.Has(needy))
                return "";
            NpcNeeds.Set(needy, questKind, foe, text);
            NpcWorldStore.Record(NpcWorldStore.Town(needy.Region, needy.Town), needy.Name + " needs help: " + NpcProfileStore.Clip(text, 160));
            return needy == p ? "" : "(" + needy.Name + " really needs help - ask them about it.)";
        }

        /// <summary>Gossip says this person is in trouble: the trouble is real, told in their own need. Returns a line, or empty.</summary>
        public static string NeedFor(NpcProfile teller, NpcProfile who, string sentence)
        {
            if (who == null || NpcNeeds.Has(who) || who.Status != "home")
                return "";
            string text = who == teller ? NpcProfileStore.Clip(sentence.Trim(), 180)
                        : "What " + teller.Name + " told the stranger about you is true: " + NpcProfileStore.Clip(sentence.Trim(), 160);
            string note = Help(teller, who.Name, text, "");
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            return note ?? "";
        }

        /// <summary>An item they say they sell is really in their stock.</summary>
        static readonly string[] Materials = { "Iron", "Steel", "Silver", "Elven", "Dwarven", "Mithril", "Adamantium", "Ebony", "Orcish", "Daedric" };
        static readonly Regex ArmsTrade = new Regex(@"\b(smith|armou?rer|weapon|merchant|trader|guard|soldier|knight|mercenary|fighter|warrior|pawn)", RegexOptions.IgnoreCase);
        static readonly Regex PotionTrade = new Regex(@"\b(alchemist|healer|priest|mage|apothecary|herbalist|merchant|trader)", RegexOptions.IgnoreCase);

        /// <summary>
        /// The goods a claim may add, fitted to the NPC's trade and the world's level: arms only for arms trades,
        /// potions only for healers and the like, and no material finer than the player's level allows. Null if it does not fit.
        /// </summary>
        static string FitGoods(NpcProfile p, string kind)
        {
            string job = p.Occupation ?? "";
            if (kind.StartsWith("weapon") || kind.StartsWith("armor"))
            {
                if (!ArmsTrade.IsMatch(job))
                    return null;
                string[] k = kind.Split(':');
                if (k.Length == 3)
                {
                    int idx = System.Array.IndexOf(Materials, k[2]);
                    // Reason: the vanilla loot tables only reach finer metals as the player grows; a level-3 town holds no Daedric.
                    int max = UnityEngine.Mathf.Clamp(2 + GameManager.Instance.PlayerEntity.Level / 4, 2, Materials.Length - 1);
                    if (idx > max)
                        kind = k[0] + ":" + k[1] + ":" + Materials[max];
                }
                return kind;
            }
            if (kind == "potion" && !PotionTrade.IsMatch(job))
                return null;
            if (kind == "loot")
                return null;
            return kind;
        }

        static string Goods(NpcProfile p, string what)
        {
            string kind = ItemKind(what);
            if (kind == null)
                return null;
            string fit = FitGoods(p, kind);
            // #region agent log
            NpcHandover.Dbg("H16", "goods claim", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"job\":" + NpcHandover.Q(p.Occupation) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"fit\":" + NpcHandover.Q(fit) + "}");
            // #endregion
            if (fit == null)
                return null;
            kind = fit;
            if (!p.Goods.Contains(kind))
                p.Goods.Insert(0, kind);
            return "";
        }

        static string Price(NpcProfile p, string what)
        {
            bool up = Regex.IsMatch(what, @"\b(up|higher|rise|rising|more|dear|expensive)\b", RegexOptions.IgnoreCase);
            bool down = Regex.IsMatch(what, @"\b(down|lower|cheap|cheaper|sale|discount|less)\b", RegexOptions.IgnoreCase);
            // Reason: a discount is a gift; words alone must not hand it to anyone who asks.
            if (up == down || (down && p.Disposition < DiscountOpinion))
                return null;
            p.PriceShift = up ? 1.25f : 0.8f;
            p.PriceUntilDay = NpcWorldStore.Today() + PriceDays;
            return "";
        }

        /// <summary>The price change they spoke of, while it lasts.</summary>
        public static float PriceFactor(NpcProfile p)
        {
            if (p == null || p.PriceUntilDay < 0 || NpcWorldStore.Today() > p.PriceUntilDay)
                return 1f;
            return p.PriceShift;
        }

        static string MakeKin(NpcProfile p, string who, string what)
        {
            Match rel = Kin.Match(what + " " + who);
            if (!rel.Success)
                return null;
            string relLower = rel.Value.ToLowerInvariant();
            bool known = p.Relations.Exists(x => x.StartsWith("family") && x.Contains(relLower));
            bool fresh;
            NpcProfile kin = KinOf(p, rel.Value, who, out fresh);
            if (kin == null)
                return null;
            Match job = Jobs.Match(what);
            if (job.Success && string.IsNullOrEmpty(kin.Occupation))
                kin.Occupation = job.Value.ToLowerInvariant();
            // Reason: "my late father" may describe a relative new to the story - but words never kill a relative who already lived.
            if (!known && fresh && Regex.IsMatch(what, @"\b(dead|died|late|passed)\b", RegexOptions.IgnoreCase))
                kin.Status = "dead";
            return "";
        }

        /// <summary>The relative, made real: same family name, same town, family on both sides.</summary>
        static NpcProfile KinOf(NpcProfile p, string relation, string who, out bool fresh)
        {
            fresh = false;
            string rel = relation.ToLowerInvariant();
            foreach (string r in p.Relations)
                if (r.StartsWith("family") && r.Contains(rel))
                    return NpcProfileStore.FindByName(p.Region, p.Town, r.Substring(r.IndexOf(':') + 1).Trim());
            string[] mine = p.Name.Split(' ');
            string name = who;
            if (name.Split(' ').Length < 2)
            {
                string first = name.Length > 0 ? name : DaggerfallUnity.Instance.NameHelper.FullName(NameHelper.BankTypes.Breton,
                    Male.IsMatch(rel) ? DaggerfallWorkshop.Game.Entity.Genders.Male : DaggerfallWorkshop.Game.Entity.Genders.Female).Split(' ')[0];
                name = first + " " + mine[mine.Length - 1];
            }
            // Reason: words make a NEW relative real; someone who already lives here keeps their own life, sex and race.
            fresh = NpcProfileStore.FindByName(p.Region, p.Town, name) == null;
            NpcProfile kin = NpcNamedPeople.Ensure(p.Region, p.Town, name, rel);
            if (kin == null || kin == p)
                return null;
            if (fresh)
            {
                kin.Gender = Male.IsMatch(rel) ? "Male" : "Female";
                kin.Race = p.Race;
            }
            NpcProfileStore.SetRelation(p, "family " + rel, kin.Name);
            NpcProfileStore.SetRelation(kin, "family", p.Name);
            // Reason: F-claim-ties — naming kin deepens fam TiesRich, not labels alone.
            MarkClaimKin(p, kin);
            if (fresh && (rel == "husband" || rel == "wife") && string.IsNullOrEmpty(p.Spouse) && string.IsNullOrEmpty(kin.Spouse))
            {
                p.Spouse = kin.Name;
                kin.Spouse = p.Name;
            }
            NpcProfileStore.AddMemory(kin, p.Name + " is family to me.");
            return kin;
        }

        /// <summary>F-claim-ties: claimed kin warms family TiesRich both ways (heal + KinOf).</summary>
        public static void MarkClaimKin(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null || a == b) return;
            NpcTiesRich.Shift(a, b, 6, 6, 2, 0, 20, 4, "claimed as kin");
            NpcTiesRich.Shift(b, a, 6, 6, 2, 0, 20, 4, "claimed as kin");
        }

        static string Past(NpcProfile p, string what)
        {
            if (what.Length < 6)
                return null;
            string fact = NpcProfileStore.Clip(what.TrimEnd('.'), 140);
            if (!p.Past.Contains(fact))
            {
                p.Past.Add(fact);
                if (p.Past.Count > MaxPast)
                    p.Past.RemoveAt(0);
            }
            return "";
        }

        static string Elsewhere(NpcProfile p, string where, string what)
        {
            if (where.Length == 0 || what.Length == 0)
                return null;
            NpcWorldPlaces.Place town = null;
            foreach (NpcWorldPlaces.Place t in NpcWorldPlaces.Nearest(false, int.MaxValue))
                if (t.Name.Equals(where, System.StringComparison.OrdinalIgnoreCase))
                    town = t;
            // Reason: deaths, thefts and attacks in another town cannot be checked from here, so they are never written as fact.
            if (town == null || NpcTruth.Happened.IsMatch(what))
                return null;
            string text = NpcProfileStore.Clip(what, 200) + " (so " + p.Name + " of " + p.Town + " says)";
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, town.Name), text);
            NpcWorldStore.AddNews(p.Region, town.Name, text);
            return "";
        }

        static string Threat(NpcProfile p, string what, string where)
        {
            string kind = null;
            // Reason: no raids or fighting inside towns - a threat of attack is not made real there.
            if (Regex.IsMatch(what, @"\bfire\b", RegexOptions.IgnoreCase)) kind = NpcCrisis.Fire;
            else if (Regex.IsMatch(what, @"\b(plague|sickness|disease|fever)\b", RegexOptions.IgnoreCase)) kind = NpcCrisis.Plague;
            else if (Regex.IsMatch(what, @"\b(famine|hunger|harvest|starv\w*)\b", RegexOptions.IgnoreCase)) kind = NpcCrisis.Famine;
            if (kind == null)
                return null;
            // Reason: crises start only from the town simulation; a spoken fear is a rumour, never a plague.
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            string rumour = "Rumour: " + p.Name + " fears " + (kind == NpcCrisis.Plague ? "a plague" : kind == NpcCrisis.Famine ? "a famine" : "a fire") + " may come.";
            if (t != null && !t.Journal.Exists(e => e.EndsWith(rumour)))
                NpcWorldStore.Record(t, rumour);
            // #region agent log
            NpcHandover.Dbg("H16", "threat kept as rumour", "{\"kind\":" + NpcHandover.Q(kind) + "}");
            // #endregion
            return "";
        }

        /// <summary>The townsperson a claim is about: known by name, or a story name made real.</summary>
        static NpcProfile Person(NpcProfile p, string who, string what)
        {
            if (who.Length == 0 || Is(who, p) || Regex.IsMatch(who, @"^(i|me|myself)$", RegexOptions.IgnoreCase))
                return who.Length == 0 ? null : p;
            NpcProfile o = NpcProfileStore.FindByName(p.Region, p.Town, who);
            if (o != null)
                return o;
            foreach (NpcProfile t in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (t.Name.Split(' ')[0].Equals(who, System.StringComparison.OrdinalIgnoreCase))
                    return t;
            return NpcNamedPeople.Ensure(p.Region, p.Town, who, what);
        }

        static bool Is(string who, NpcProfile p)
        {
            return who.Equals(p.Name, System.StringComparison.OrdinalIgnoreCase);
        }

        static string QuestFoe(MobileTypes t)
        {
            switch (t)
            {
                case MobileTypes.Orc: return "Orc";
                case MobileTypes.SkeletalWarrior: return "Skeletal_warrior";
                case MobileTypes.Zombie: return "Zombie";
                case MobileTypes.Ghost: return "Ghost";
                case MobileTypes.Harpy: return "Harpy";
                case MobileTypes.Werewolf: return "Werewolf";
                case MobileTypes.Wereboar: return "Wereboar";
                case MobileTypes.Spriggan: return "Spriggan";
                case MobileTypes.GrizzlyBear: return "Grizzley_bear";
                default: return "Rogue";
            }
        }

        /// <summary>The goods kind for an item named in words: "elven longsword" is that very sword.</summary>
        public static string ItemKind(string what)
        {
            if (string.IsNullOrEmpty(what))
                return null;
            string w = what.ToLowerInvariant();
            string mat = Pick(w, new[] { "iron", "steel", "silver", "elven", "dwarven", "mithril", "adamantium", "ebony", "orcish", "daedric" });
            if (w.Contains("elvish")) mat = "elven";
            string weapon = Pick2(w, new[] { "short sword", "Shortsword", "shortsword", "Shortsword", "broadsword", "Broadsword", "claymore", "Claymore",
                "katana", "Katana", "saber", "Saber", "sabre", "Saber", "longsword", "Longsword", "sword", "Longsword", "dagger", "Dagger",
                "knife", "Dagger", "tanto", "Tanto", "staff", "Staff", "mace", "Mace", "flail", "Flail", "hammer", "Warhammer",
                "war axe", "War_Axe", "axe", "Battle_Axe", "short bow", "Short_Bow", "bow", "Long_Bow" });
            if (weapon != null)
                return "weapon:" + weapon + ":" + (mat != null ? char.ToUpperInvariant(mat[0]) + mat.Substring(1) : "Steel");
            string armor = Pick2(w, new[] { "cuirass", "Cuirass", "breastplate", "Cuirass", "helmet", "Helm", "helm", "Helm", "gauntlets", "Gauntlets",
                "gloves", "Gauntlets", "greaves", "Greaves", "boots", "Boots", "tower shield", "Tower_Shield", "shield", "Kite_Shield", "buckler", "Buckler" });
            if (armor != null)
            {
                string am = mat ?? (w.Contains("leather") ? "leather" : (w.Contains("chain") ? "chain" : "steel"));
                return "armor:" + armor + ":" + char.ToUpperInvariant(am[0]) + am.Substring(1);
            }
            if (Regex.IsMatch(w, @"\b(potion|elixir|draught|tonic)")) return "potion";
            if (Regex.IsMatch(w, @"\b(book|tome|scroll)")) return "book";
            if (Regex.IsMatch(w, @"\b(gem|ruby|emerald|sapphire|diamond|amethyst|pearl)")) return "gem";
            if (Regex.IsMatch(w, @"\b(ring|amulet|necklace|bracelet|jewel)")) return "jewellery";
            if (Regex.IsMatch(w, @"\b(cloak|robe|shirt|dress|tunic|clothes|cap|hat)")) return "clothing";
            if (Regex.IsMatch(w, @"\b(herb|plant|flower|root|mushroom)")) return "plant";
            return "loot";
        }

        static string Pick(string text, string[] words)
        {
            foreach (string s in words)
                if (Regex.IsMatch(text, @"\b" + s + @"\b"))
                    return s;
            return null;
        }

        static string Pick2(string text, string[] pairs)
        {
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                if (Regex.IsMatch(text, @"\b" + pairs[i] + @"\b"))
                    return pairs[i + 1];
            return null;
        }
    }
}
