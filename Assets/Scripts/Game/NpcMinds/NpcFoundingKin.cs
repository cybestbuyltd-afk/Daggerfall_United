// NPC Minds - the people the game stands in one house are that house's family.
// A child with no adult in their building is given to a couple in the same town who have room.
// Reason: the layout had hundreds of people and no parent, spouse or child row, so nobody was kin of anyone (D31).
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcFoundingKin
    {
        const int Room = 4;

        public static int LastCouples, LastChildren;

        /// <summary>Writes spouse, parent, child and sibling rows for this town. Safe to call again: a row already there is left.</summary>
        public static void Link(string region, string town)
        {
            LastCouples = LastChildren = 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count == 0)
                return;
            var houses = new Dictionary<int, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (!Person(p) || p.HomeKey == 0 || NpcLifeStage.IsChild(p))
                    continue;
                List<NpcProfile> list;
                if (!houses.TryGetValue(p.HomeKey, out list))
                {
                    list = new List<NpcProfile>();
                    houses[p.HomeKey] = list;
                }
                list.Add(p);
            }
            foreach (NpcProfile c in folk)
            {
                if (!Person(c) || !NpcLifeStage.IsChild(c))
                    continue;
                int building = Building(c);
                List<NpcProfile> list;
                if (building != 0 && houses.TryGetValue(building, out list))
                    list.Add(c);
            }
            foreach (List<NpcProfile> house in houses.Values)
                House(house);
            foreach (NpcProfile c in folk)
            {
                if (!Person(c) || !NpcLifeStage.IsChild(c) || HasParent(c))
                    continue;
                NpcProfile mother, father;
                CoupleWithRoom(folk, out mother, out father);
                if (mother == null && father == null)
                    break;
                Adopt(c, mother, father);
            }
            if (LastCouples > 0 || LastChildren > 0)
            {
                NpcProfileStore.MarkDirty();
                UnityEngine.Debug.Log("NPC Minds families " + town + ": " + LastCouples + " couples, " + LastChildren + " children linked to parents.");
            }
        }

        static void House(List<NpcProfile> house)
        {
            var adults = new List<NpcProfile>();
            var children = new List<NpcProfile>();
            foreach (NpcProfile p in house)
            {
                if (NpcLifeStage.IsChild(p))
                    children.Add(p);
                else
                    adults.Add(p);
            }
            int oldest = 8;
            foreach (NpcProfile c in children)
                if (c.Age > oldest)
                    oldest = c.Age;
            foreach (NpcProfile a in adults)
                EnsureAge(a, oldest + 18);
            NpcProfile woman = Single(adults, "Female");
            NpcProfile man = Single(adults, "Male");
            if (woman != null && man != null)
                Marry(woman, man);
            NpcProfile mother = woman;
            NpcProfile father = man;
            if (mother == null || father == null)
                Pair(adults, ref mother, ref father);
            foreach (NpcProfile c in children)
                if (!HasParent(c))
                    Adopt(c, mother, father);
        }

        /// <summary>A couple already married to each other, else the two singles this house can be.</summary>
        static void Pair(List<NpcProfile> adults, ref NpcProfile mother, ref NpcProfile father)
        {
            for (int i = 0; i < adults.Count; i++)
            {
                NpcProfile a = adults[i];
                if (string.IsNullOrEmpty(a.Spouse))
                    continue;
                for (int j = 0; j < adults.Count; j++)
                {
                    NpcProfile b = adults[j];
                    if (b != a && string.Equals(a.Spouse, b.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        mother = a.Gender == "Female" ? a : b;
                        father = a.Gender == "Female" ? b : a;
                        if (mother.Gender == father.Gender)
                        {
                            mother = a;
                            father = null;
                        }
                        return;
                    }
                }
            }
            if (mother == null && father == null && adults.Count == 1)
                mother = adults[0];
        }

        static NpcProfile Single(List<NpcProfile> adults, string gender)
        {
            NpcProfile best = null;
            foreach (NpcProfile a in adults)
            {
                if (a.Gender != gender || !string.IsNullOrEmpty(a.Spouse))
                    continue;
                if (best == null || a.Age > best.Age)
                    best = a;
            }
            return best;
        }

        static void Marry(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null || a == b)
                return;
            if (!string.IsNullOrEmpty(a.Spouse) || !string.IsNullOrEmpty(b.Spouse))
                return;
            a.Spouse = b.Name;
            b.Spouse = a.Name;
            NpcProfileStore.SetRelation(a, "spouse", b.Name);
            NpcProfileStore.SetRelation(b, "spouse", a.Name);
            NpcProfileStore.AddMemory(a, "I am married to " + b.Name + ".");
            NpcProfileStore.AddMemory(b, "I am married to " + a.Name + ".");
            LastCouples++;
        }

        static void Adopt(NpcProfile child, NpcProfile mother, NpcProfile father)
        {
            if (child == null || HasParent(child))
                return;
            if (mother == null && father == null)
                return;
            if (mother == child)
                mother = null;
            if (father == child)
                father = null;
            string names = "";
            if (mother != null)
            {
                NpcProfileStore.SetRelation(child, "parent", mother.Name);
                NpcProfileStore.SetRelation(mother, "child", child.Name);
                names = mother.Name;
            }
            if (father != null && father != mother)
            {
                NpcProfileStore.SetRelation(child, "parent", father.Name);
                NpcProfileStore.SetRelation(father, "child", child.Name);
                names = names.Length == 0 ? father.Name : names + " and " + father.Name;
            }
            if (names.Length == 0)
                return;
            Sibling(child, mother, father);
            if (mother != null && mother.HomeKey != 0 && (child.HomeKey == 0 || child.HomeKey == mother.HomeKey))
            {
                child.HomeKey = mother.HomeKey;
                if (!string.IsNullOrEmpty(mother.HomeName))
                    child.HomeName = mother.HomeName;
            }
            string town = string.IsNullOrEmpty(child.Town) ? "this town" : child.Town;
            child.Bio = child.Name + " is a child" + (child.Age >= 0 ? " of " + child.Age : "") + " who lives in " + town + " with " + names + ".";
            NpcProfileStore.AddMemory(child, "I live with " + names + ".");
            if (mother != null)
                NpcProfileStore.AddMemory(mother, child.Name + " is my child.");
            if (father != null && father != mother)
                NpcProfileStore.AddMemory(father, child.Name + " is my child.");
            LastChildren++;
        }

        static void Sibling(NpcProfile child, NpcProfile mother, NpcProfile father)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(child.Region, child.Town);
            if (folk == null)
                return;
            foreach (NpcProfile sib in folk)
            {
                if (sib == null || sib == child || !NpcLifeStage.IsChild(sib))
                    continue;
                if ((mother == null || !NpcFamily.IsChildOf(sib, mother)) && (father == null || !NpcFamily.IsChildOf(sib, father)))
                    continue;
                NpcProfileStore.SetRelation(child, "sibling", sib.Name);
                NpcProfileStore.SetRelation(sib, "sibling", child.Name);
            }
        }

        static void CoupleWithRoom(List<NpcProfile> folk, out NpcProfile mother, out NpcProfile father)
        {
            mother = null;
            father = null;
            int best = Room;
            foreach (NpcProfile a in folk)
            {
                if (!Person(a) || NpcLifeStage.IsChild(a) || string.IsNullOrEmpty(a.Spouse) || a.HomeKey == 0)
                    continue;
                NpcProfile b = null;
                foreach (NpcProfile o in folk)
                    if (o != a && string.Equals(o.Name, a.Spouse, StringComparison.OrdinalIgnoreCase))
                        b = o;
                if (b == null)
                    continue;
                NpcProfile woman = a.Gender == "Female" ? a : b;
                NpcProfile man = a.Gender == "Female" ? b : a;
                if (woman.Gender == man.Gender)
                    continue;
                int n = Kids(folk, woman);
                if (n < best)
                {
                    best = n;
                    mother = woman;
                    father = man;
                }
            }
            if (mother != null)
                return;
            NpcProfile w = Lone(folk, "Female");
            NpcProfile m = Lone(folk, "Male");
            if (w != null && m != null)
            {
                Marry(w, m);
                mother = w;
                father = m;
                return;
            }
            mother = w != null ? w : m;
            if (mother != null && Kids(folk, mother) >= Room)
                mother = null;
        }

        static NpcProfile Lone(List<NpcProfile> folk, string gender)
        {
            foreach (NpcProfile p in folk)
            {
                if (!Person(p) || NpcLifeStage.IsChild(p) || p.Gender != gender || p.HomeKey == 0 || !string.IsNullOrEmpty(p.Spouse))
                    continue;
                if (Kids(folk, p) == 0)
                    return p;
            }
            return null;
        }

        static int Kids(List<NpcProfile> folk, NpcProfile parent)
        {
            int n = 0;
            foreach (NpcProfile c in folk)
                if (c != null && NpcLifeStage.IsChild(c) && NpcFamily.IsChildOf(c, parent))
                    n++;
            return n;
        }

        static void EnsureAge(NpcProfile p, int min)
        {
            if (min < 28)
                min = 28;
            if (p.Age >= min)
                return;
            int h = NpcLook.FlatHash(p) & 0x7fffffff;
            int age = min + h % 10;
            if (age > 55)
                age = 55;
            p.Age = age;
            if (p.AgeDay < 0)
                p.AgeDay = NpcWorldStore.Today();
        }

        static bool HasParent(NpcProfile p)
        {
            if (p.Relations == null)
                return false;
            foreach (string r in p.Relations)
                if (r != null && r.StartsWith("parent: ", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        static int Building(NpcProfile p)
        {
            if (p.HomeKey != 0)
                return p.HomeKey;
            if (string.IsNullOrEmpty(p.Key))
                return 0;
            string[] parts = p.Key.Split('|');
            int b;
            return parts.Length >= 3 && int.TryParse(parts[2], out b) ? b : 0;
        }

        static bool Person(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled" && !p.StoryPerson && !NpcPlayerCouncil.IsPlayerKey(p.Key);
        }
    }
}
