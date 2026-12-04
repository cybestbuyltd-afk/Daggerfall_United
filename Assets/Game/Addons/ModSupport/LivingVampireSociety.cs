// Living World - vampire families. The book of bloodlines is written for the region the player is in and read
// here (Family). The pack places no vampire; one of the town's own people may be of the blood (NpcMinds.NpcBloodline).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingVampireSociety
    {
        static bool logged;

        /// <summary>A vampire house of the region, as the book has it.</summary>
        public class FamilyNow
        {
            public string Id = "", Name = "", Bloodline = "", Temperament = "", Seat = "";
            public int Secrecy, Influence;
        }

        /// <summary>The leading vampire house of the region the player is in, or null. Writes the region's page first.</summary>
        public static FamilyNow Family(string region)
        {
            try
            {
                Type type = Find("WaysideVampireSocietyMod.WaysideVampireSociety");
                object mod = Instance(type);
                GameManager game = GameManager.Instance;
                if (mod == null || game == null || game.PlayerGPS == null || game.PlayerGPS.CurrentRegionName != region)
                    return null;
                MethodInfo ensure = type.GetMethod("EnsureCurrentRegion", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (ensure != null)
                    ensure.Invoke(mod, null);
                object state = Field(type, "state", mod);
                System.Collections.IList families = state != null ? Member(state, "Families") as System.Collections.IList : null;
                if (families == null)
                    return null;
                FamilyNow best = null;
                foreach (object f in families)
                {
                    object index = Member(f, "RegionIndex");
                    if (!(index is int) || (int)index != game.PlayerGPS.CurrentRegionIndex)
                        continue;
                    object influence = Member(f, "Influence"), secrecy = Member(f, "Secrecy");
                    var now = new FamilyNow();
                    now.Id = Convert.ToString(Member(f, "Id"));
                    now.Name = Convert.ToString(Member(f, "Name"));
                    now.Bloodline = Convert.ToString(Member(f, "BloodlineName"));
                    now.Temperament = Convert.ToString(Member(f, "Temperament"));
                    now.Seat = Convert.ToString(Member(f, "PrimarySeatName"));
                    now.Influence = influence is int ? (int)influence : 0;
                    now.Secrecy = secrecy is int ? (int)secrecy : 0;
                    if (best == null || now.Influence > best.Influence)
                        best = now;
                }
                return best;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            if (Find("WaysideVampireSocietyMod.WaysideVampireSociety") == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Vampire Society: the family records are not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Vampire Society: the houses are in the book; one of the town's own may be of the blood. No vampire is placed. " + Status());
        }

        /// <summary>How many bloodlines are written down, and that placement stays off.</summary>
        public static string Status()
        {
            Type type = Find("WaysideVampireSocietyMod.WaysideVampireSociety");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "enabled=" + Bool(type, "enabled", mod) + " families=" + Families(type, mod);
        }

        static int Families(Type type, object mod)
        {
            object state = Field(type, "state", mod);
            if (state == null)
                return -1;
            object families = Member(state, "Families");
            if (families == null)
                return -1;
            PropertyInfo count = families.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(families, null);
            return n is int ? (int)n : -1;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
        }

        static object Member(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null)
                return property.GetValue(target, null);
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
        }

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static object Field(Type type, string name, object target)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
        }

        static Type Find(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(name, false);
                if (type != null)
                    return type;
            }
            return null;
        }
    }
}
