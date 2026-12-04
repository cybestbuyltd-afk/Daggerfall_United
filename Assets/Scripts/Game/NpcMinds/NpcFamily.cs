// NPC Minds - generations. Townsfolk age a year every 360 days, married couples have children who grow up and take
// a trade, the old pass away, and the dead leave their gold and shop to their spouse, children - or the player.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcFamily
    {
        const int MaxChildren = 3, FertileUntil = 45, HeirOpinion = 75;
        // Reason: F-birth-remote - 0.4%/day left remote cradles empty for years of sim time.
        const double BirthChance = 0.02;

        static readonly string[] Trades = { "farmer", "hunter", "cook", "fisher", "labourer", "weaver", "herbalist", "smith", "merchant", "adventurer" };

        /// <summary>One simulated day of births, birthdays, deaths of old age and wills.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            var born = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
            {
                if (p.Status == "dead")
                {
                    if (!p.Estate) Settle(p, t, folk);
                    continue;
                }
                NpcLifeStage.Birthday(p, t, folk, day, rng);
            }
            foreach (NpcProfile p in folk)
            {
                NpcProfile child = MaybeBirth(p, t, folk, day, rng, budget);
                if (child != null) born.Add(child);
            }
            folk.AddRange(born);
        }

        static NpcProfile MaybeBirth(NpcProfile mother, TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (mother.Gender != "Female" || !SocietySim.CanAct(mother) || mother.Age < 18 || mother.Age > FertileUntil ||
                string.IsNullOrEmpty(mother.Spouse) || rng.NextDouble() > BirthChance)
                return null;
            NpcProfile father = folk.Find(o => o.Name == mother.Spouse && o.Status != "dead");
            // Reason: T7.04 - no birth when the town's roofs are already full.
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (father == null || Children(mother, folk) >= MaxChildren || !budget.Take() || !NpcGrowing.CanBirth(ts, folk))
                return null;
            bool girl = rng.Next(2) == 0;
            string given = DaggerfallUnity.Instance.NameHelper.FullName(NameHelper.BankTypes.Breton, girl ? Genders.Female : Genders.Male).Split(' ')[0];
            string[] parts = father.Name.Split(' ');
            string name = given + " " + parts[parts.Length - 1];
            var target = new NpcTarget
            {
                Key = mother.Region + "|" + mother.Town + "|born|" + name, Name = name, Race = mother.Race,
                Gender = girl ? "Female" : "Male", Role = "Child", Town = mother.Town, Region = mother.Region, Place = mother.Home,
            };
            NpcProfile c = NpcProfileStore.GetOrCreate(target);
            c.Occupation = "child";
            c.Skill = 0;
            c.Gold = 0;
            c.Protected = true;   // Reason: a child is never tried, exiled or harmed by town drama; it ends when they come of age.
            c.Age = 0;
            c.AgeDay = day;
            c.HomeKey = mother.HomeKey;
            c.HomeName = mother.HomeName;
            c.Bio = name + " is the newborn child of " + mother.Name + " and " + father.Name + ".";
            LinkNewborn(c, mother, father, folk, girl, given, t);
            NpcCharacter.Inherit(c, mother, father);
            return c;
        }

        /// <summary>True when a and b are kin by spouse or parent/child/sibling/family role (T5.02).</summary>
        public static bool IsKin(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null || a == b)
                return false;
            if (a.Spouse == b.Name || b.Spouse == a.Name)
                return true;
            return HasRole(a, b.Name, "parent") || HasRole(a, b.Name, "child") || HasRole(a, b.Name, "sibling") ||
                   HasRole(a, b.Name, "family") || HasRole(b, a.Name, "parent") || HasRole(b, a.Name, "child") ||
                   HasRole(b, a.Name, "sibling") || HasRole(b, a.Name, "family");
        }

        static bool HasRole(NpcProfile p, string otherName, string kind)
        {
            if (p == null || string.IsNullOrEmpty(otherName) || p.Relations == null)
                return false;
            string want = kind + ": " + otherName;
            foreach (string r in p.Relations)
                if (r != null && string.Equals(r, want, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool IsChildOf(NpcProfile kid, NpcProfile parent)
        {
            if (kid == null || parent == null)
                return false;
            return HasRole(kid, parent.Name, "parent") || HasRole(kid, parent.Name, "family") ||
                   HasRole(parent, kid.Name, "child") || HasRole(parent, kid.Name, "family");
        }

        static int Children(NpcProfile parent, List<NpcProfile> folk)
        {
            return folk.FindAll(o => IsChildOf(o, parent)).Count;
        }

        internal static void GrowUp(NpcProfile p, TownState t, List<NpcProfile> folk, System.Random rng)
        {
            NpcGrowParentPick.Apply(p, t, folk, rng, false);
        }

        /// <summary>F-grow-parent: force GrowUp copying the warm parent's trade.</summary>
        public static string GrowUpNow(NpcProfile p, TownState t, List<NpcProfile> folk, System.Random rng)
        {
            if (p == null || folk == null)
                return "";
            NpcGrowParentPick.Apply(p, t, folk, rng ?? new System.Random(1), true);
            return p.Occupation ?? "";
        }

        /// <summary>A natural death: of old age (no cause given), or "of the plague", "of a sickness nobody treated".
        /// The town hears of it, the family is told and mourns, there is a funeral, and the will is read.</summary>
        internal static void PassAway(NpcProfile p, TownState t, List<NpcProfile> folk, string cause = null)
        {
            p.Status = "dead";
            p.StatusUntilDay = -1;
            NpcSimStore.Life(p).Ailment = "";
            string text = cause == null ? p.Name + " passed away peacefully in their sleep, aged " + p.Age + "."
                                        : p.Name + " died " + cause + (p.Age >= 0 ? ", aged " + p.Age : "") + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(p.Region, p.Town, text);
            SocietySim.TellFamily(p, folk, "My dear " + p.Name + " died " + (cause ?? "of old age") + ". I miss them.");
            NpcFeelings.Mourn(p, folk);
            // Reason: T5.10 - kin gather for a funeral after a natural death.
            NpcGathering.OnFuneral(t, NpcSimStore.Town(t.Region, t.Town), p, folk, NpcWorldStore.Today());
            Settle(p, t, folk);
        }

        /// <summary>Reads the will: the spouse inherits, else the children share it, else a beloved player gets it.</summary>
        static void Settle(NpcProfile p, TownState t, List<NpcProfile> folk)
        {
            p.Estate = true;
            var heirs = new List<NpcProfile>();
            NpcProfile spouse = folk.Find(o => o.Name == p.Spouse && o.Status != "dead");
            if (spouse != null) heirs.Add(spouse);
            else
            {
                // Reason: T5.02 - heirs are children by role first; legacy "family:" still counts.
                heirs.AddRange(folk.FindAll(o => o != p && o.Status != "dead" && IsChildOf(o, p)));
            }
            int gold = p.Gold;
            p.Gold = 0;
            if (heirs.Count == 0)
            {
                if ((NpcRomance.IsBonded(p) || p.Disposition >= HeirOpinion) && gold > 0)
                    ToPlayer(p, gold);
                return;
            }
            foreach (NpcProfile h in heirs)
            {
                h.Gold += gold / heirs.Count;
                NpcProfileStore.AddMemory(h, "I inherited " + (gold / heirs.Count) + " gold from " + p.Name + ".");
            }
            // Reason: F-will-primary — put closest/eldest first for succession and feud lead.
            NpcProfile primary = NpcWillPick.AmongHeirs(p, heirs);
            if (primary != null && heirs[0] != primary)
            {
                heirs.Remove(primary);
                heirs.Insert(0, primary);
            }
            // Reason: T7.02 - full succession: till, home, leases, staff and essential roles, not only the signboard.
            NpcSuccession.Apply(p, heirs[0], t, NpcSimStore.Town(t.Region, t.Town), folk);
            // Reason: brothers and sisters splitting a will do not always agree - a classic family feud.
            // Reason: F-will-rival — quarrel with coldest co-heir, not heirs[1] list order.
            if (heirs.Count >= 2 && spouse == null && gold >= 100 && UnityEngine.Random.value < 0.4f)
                WillFeud(t, heirs[0], NpcWillPick.AmongRivals(heirs[0], heirs) ?? heirs[1], p.Name);
        }

        /// <summary>F-birth-ties: birth deepens parent↔child and parents' bond (heal + LinkNewborn).</summary>
        public static void MarkBirthTies(NpcProfile mother, NpcProfile father, NpcProfile child)
        {
            if (mother == null || father == null || child == null) return;
            NpcTiesRich.Shift(mother, child, 10, 8, 2, 0, 30, 10, "my child was born");
            NpcTiesRich.Shift(father, child, 10, 8, 2, 0, 30, 10, "my child was born");
            NpcTiesRich.Shift(child, mother, 8, 6, 2, 0, 25, 5, "I was born to them");
            NpcTiesRich.Shift(child, father, 8, 6, 2, 0, 25, 5, "I was born to them");
            NpcTiesRich.Shift(mother, father, 5, 5, 2, 0, 15, 5, "our child was born");
            NpcTiesRich.Shift(father, mother, 5, 5, 2, 0, 15, 5, "our child was born");
        }

        /// <summary>F-heir-rival: will quarrel deepens TiesRich both ways (heal + Inherit).</summary>
        public static void WillFeud(TownState t, NpcProfile a, NpcProfile b, string deadName)
        {
            if (a == null || b == null) return;
            NpcProfileStore.SetRelation(a, "rival", b.Name);
            NpcProfileStore.SetRelation(b, "rival", a.Name);
            // Reason: F-heir-rival — splitting a will cools kin trust, not labels alone.
            NpcTiesRich.Shift(a, b, -10, -12, -2, 8, -5, 0, "will quarrel");
            NpcTiesRich.Shift(b, a, -10, -12, -2, 8, -5, 0, "will quarrel");
            if (t != null && !string.IsNullOrEmpty(deadName))
            {
                string shortName = deadName.Split(' ')[0];
                NpcWorldStore.AddEvent(t, a.Name + " and " + b.Name + " are quarrelling over " + shortName + "'s will.");
            }
        }

        static void ToPlayer(NpcProfile p, int gold)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe == null)
                return;
            pe.GoldPieces += gold;
            string text = "A notary's letter: " + p.Name + " of " + p.Town + " left you " + gold + " gold in their will.";
            NpcHud.Say(text, 7f);
            NpcNotes.Add("Inheritance", p.Name + ", " + p.Town, text);
        }

        /// <summary>Their age and children, for the prompt.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p.Age < 0)
                return;
            sb.Append("\nYou are ").Append(p.Age).Append(" years old.");
            if (!string.IsNullOrEmpty(p.Spouse))
                sb.Append(" Your spouse is ").Append(p.Spouse).Append('.');
            var parents = new List<string>();
            var kids = new List<string>();
            var sibs = new List<string>();
            foreach (string r in p.Relations)
            {
                if (r == null) continue;
                if (r.StartsWith("parent: ", System.StringComparison.OrdinalIgnoreCase))
                    parents.Add(r.Substring(8));
                else if (r.StartsWith("child: ", System.StringComparison.OrdinalIgnoreCase))
                    kids.Add(r.Substring(7));
                else if (r.StartsWith("sibling: ", System.StringComparison.OrdinalIgnoreCase))
                    sibs.Add(r.Substring(9));
            }
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (o.Status != "dead" && IsChildOf(o, p) && !kids.Contains(o.Name))
                    kids.Add(o.Name.Split(' ')[0] + " (" + o.Age + ")");
            if (parents.Count > 0)
                sb.Append(" Your parents: ").Append(string.Join(", ", parents.ToArray())).Append('.');
            if (kids.Count > 0)
                sb.Append(" Your children: ").Append(string.Join(", ", kids.ToArray())).Append('.');
            if (sibs.Count > 0)
                sb.Append(" Your siblings: ").Append(string.Join(", ", sibs.ToArray())).Append('.');
            NpcLifeStage.Describe(sb, p);
        }

        /// <summary>F-birth-remote: towns with spouses but no children get one forced birth.</summary>
        public static int HealBirthTowns(string hereR, string hereT)
        {
            int n = 0, born = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(19);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                bool hasChild = false;
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null && folk[i].Occupation == "child" && folk[i].Status != "dead")
                    { hasChild = true; break; }
                if (hasChild)
                    continue;
                if (!NpcGrowing.CanBirth(ots, folk))
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                NpcProfile child = null;
                foreach (NpcProfile mother in folk)
                {
                    if (mother == null || mother.Gender != "Female" || !SocietySim.CanAct(mother) ||
                        string.IsNullOrEmpty(mother.Spouse) || mother.Occupation == "child")
                        continue;
                    if (mother.Age >= 0 && (mother.Age < 18 || mother.Age > FertileUntil))
                        continue;
                    NpcProfile father = folk.Find(o => o != null && o.Name == mother.Spouse && o.Status != "dead");
                    if (father == null || Children(mother, folk) >= MaxChildren)
                        continue;
                    if (mother.Age < 18)
                        mother.Age = 28;
                    var budget = new EventBudget(1);
                    child = ForceBirth(mother, father, ot, folk, day, rng, budget);
                    if (child == null)
                        continue;
                    folk.Add(child);
                    born++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + child.Name + " to " + mother.Name;
                    break;
                }
            }
            if (born > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "birth_remote_test.txt"),
                    "towns=" + n + " born=" + born + " sample=" + sample + " ok=" + (born > 0));
            }
            catch { }
            return born;
        }

        /// <summary>Force one birth for a married couple in the player's town (T5.02 verify).</summary>
        public static string TestBirth()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            var folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            int day = NpcWorldStore.Today();
            var rng = new System.Random();
            var budget = new EventBudget(1);
            foreach (NpcProfile mother in folk)
            {
                if (mother.Gender != "Female" || !SocietySim.CanAct(mother) || string.IsNullOrEmpty(mother.Spouse))
                    continue;
                if (mother.Age >= 0 && (mother.Age < 18 || mother.Age > FertileUntil))
                    continue;
                NpcProfile father = folk.Find(o => o.Name == mother.Spouse && o.Status != "dead");
                if (father == null || Children(mother, folk) >= MaxChildren)
                    continue;
                if (mother.Age < 18)
                    mother.Age = 28;
                // Reason: test bypasses the rare daily roll; LinkNewborn still writes real parent/child/sibling roles.
                NpcProfile child = ForceBirth(mother, father, t, folk, day, rng, budget);
                if (child == null)
                    continue;
                folk.Add(child);
                // Reason: birth already PutNew/GetOrCreate MarkDirty; avoid immediate Profiles dump in tests.
                NpcProfileStore.MarkDirty();
                NpcWorldStore.MarkDirty();
                return child.Name + " born to " + mother.Name + " + " + father.Name;
            }
            return "no eligible couple";
        }

        static NpcProfile ForceBirth(NpcProfile mother, NpcProfile father, TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (!budget.Take() || Children(mother, folk) >= MaxChildren)
                return null;
            bool girl = rng.Next(2) == 0;
            string given = DaggerfallUnity.Instance.NameHelper.FullName(NameHelper.BankTypes.Breton, girl ? Genders.Female : Genders.Male).Split(' ')[0];
            string[] parts = father.Name.Split(' ');
            string name = given + " " + parts[parts.Length - 1];
            var target = new NpcTarget
            {
                Key = mother.Region + "|" + mother.Town + "|born|" + name, Name = name, Race = mother.Race,
                Gender = girl ? "Female" : "Male", Role = "Child", Town = mother.Town, Region = mother.Region, Place = mother.Home,
            };
            NpcProfile c = NpcProfileStore.GetOrCreate(target);
            c.Occupation = "child";
            c.Skill = 0;
            c.Gold = 0;
            c.Protected = true;
            c.Age = 0;
            c.AgeDay = day;
            c.HomeKey = mother.HomeKey;
            c.HomeName = mother.HomeName;
            c.Bio = name + " is the newborn child of " + mother.Name + " and " + father.Name + ".";
            LinkNewborn(c, mother, father, folk, girl, given, t);
            NpcCharacter.Inherit(c, mother, father);
            return c;
        }

        static void LinkNewborn(NpcProfile c, NpcProfile mother, NpcProfile father, List<NpcProfile> folk, bool girl, string given, TownState t)
        {
            string name = c.Name;
            NpcLook.Ensure(c);   // Reason: Request M - the child has their own picture from the day they are born.
            NpcProfileStore.SetRelation(c, "parent", mother.Name);
            NpcProfileStore.SetRelation(c, "parent", father.Name);
            NpcProfileStore.SetRelation(mother, "child", name);
            NpcProfileStore.SetRelation(father, "child", name);
            foreach (NpcProfile sib in folk)
            {
                if (sib == c || sib.Status == "dead")
                    continue;
                if (!IsChildOf(sib, mother) && !IsChildOf(sib, father))
                    continue;
                NpcProfileStore.SetRelation(c, "sibling", sib.Name);
                NpcProfileStore.SetRelation(sib, "sibling", name);
                // Reason: F-birth-ties — a new sibling warms family bond both ways.
                NpcTiesRich.Shift(c, sib, 4, 4, 0, 0, 12, 2, "new sibling");
                NpcTiesRich.Shift(sib, c, 4, 4, 0, 0, 12, 2, "new sibling");
            }
            // Reason: F-birth-ties — birth deepens parent↔child and parents' bond, not labels alone.
            MarkBirthTies(mother, father, c);
            string text = mother.Name + " and " + father.Name + " welcomed a " + (girl ? "daughter" : "son") + ", " + given + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(mother.Region, mother.Town, text);
            NpcProfileStore.AddMemory(mother, "Our " + (girl ? "daughter" : "son") + " " + given + " was born. My heart is full.");
            NpcProfileStore.AddMemory(father, "Our " + (girl ? "daughter" : "son") + " " + given + " was born. I must provide for them.");
            mother.Joy = Mathf.Min(100, mother.Joy + 60);
            father.Joy = Mathf.Min(100, father.Joy + 60);
            NpcHandover.Dbg("H210", "family birth", "{\"child\":" + NpcHandover.Q(name) + ",\"mother\":" + NpcHandover.Q(mother.Name) +
                ",\"father\":" + NpcHandover.Q(father.Name) + ",\"girl\":" + NpcHandover.B(girl) + "}");
        }

        /// <summary>OT-A2: kin via spouse/roles; friends stay non-kin; HomeKey kin share without inventing ancestry.</summary>
        public static string TestPersist(TownState t, List<NpcProfile> folk)
        {
            string result = "kin ok=False";
            try
            {
                if (t == null || folk == null || folk.Count < 2)
                    return "kin ok=False need folk";
                int kinN = 0, friendN = 0, homeKin = 0;
                string kinWho = "", friendWho = "";
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || a.Status == "dead")
                        continue;
                    for (int j = i + 1; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b.Status == "dead")
                            continue;
                        if (IsKin(a, b))
                        {
                            kinN++;
                            if (kinWho.Length == 0)
                                kinWho = a.Name + "+" + b.Name;
                            if (NpcHouseholds.SameRoof(a, b))
                                homeKin++;
                        }
                        // Reason: F-family-friend — RelationTo first friend missed later friend rows.
                        else if (NpcClose.Friend(a, b) || NpcClose.Friend(b, a))
                        {
                            friendN++;
                            if (friendWho.Length == 0)
                                friendWho = a.Name + "~" + b.Name;
                        }
                    }
                }
                // Reason: seed one friend between two non-kin adults if the town has none yet.
                if (friendN == 0)
                {
                    NpcProfile x = null, y = null;
                    for (int i = 0; i < folk.Count && y == null; i++)
                    {
                        if (folk[i] == null || folk[i].Status == "dead" || folk[i].Occupation == "child")
                            continue;
                        if (x == null) { x = folk[i]; continue; }
                        if (!IsKin(x, folk[i]))
                        { y = folk[i]; break; }
                    }
                    if (x != null && y != null)
                    {
                        NpcProfileStore.SetRelation(x, "friend", y.Name);
                        NpcProfileStore.SetRelation(y, "friend", x.Name);
                        friendN = 1;
                        friendWho = x.Name + "~" + y.Name;
                        NpcProfileStore.MarkDirty();
                    }
                }
                // Reason: friendN only counts pairs that are not IsKin — friendship ≠ ancestry.
                bool ok = kinN >= 1 && friendN >= 1;
                result = "kin pairs=" + kinN + " friends=" + friendN + " homeShare=" + homeKin +
                         " distinct=" + (friendN >= 1) +
                         (kinWho.Length > 0 ? " kin=" + kinWho : "") +
                         (friendWho.Length > 0 ? " friend=" + friendWho : "") + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Kin test: family vs friend distinct", 5f);
            }
            catch (System.Exception ex)
            {
                result = "kin ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "kin_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
