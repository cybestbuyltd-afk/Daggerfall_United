// Living World - the wars of the Bay. The provinces fall out, go to war and make peace on the map, far from the
// player: battles are fought on paper only. No army is put on the ground, no town is raided, besieged or razed,
// and no building is pulled down. What war a province is in is read here (War), and the town's own people live
// through it (NpcMinds.NpcWarTime).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingPolitics
    {
        static readonly string[] closed =
        {
            "livingChronologicalCampaigns", "buildingDestruction", "razedSettlementRuins",
            "enablePhysicalSieges", "sackBuildings", "takeCaptives", "enableMilitaryCamps",
            "travellingArmyEncounters", "townsfolkWarTalk", "warAnnouncements", "soldierChatter",
            "publishOptionalWarfareContext", "respondToRoadThreats", "townCellars", "siegeEngines",
            "incendiaryShots", "siegeLadders", "stormStrongholds",
            "survivorStories", "followableArmyColumns"
        };

        static readonly string[] paper =
        {
            "maxWarArmies", "frontArrivalChance", "razeChance", "raidFrequency", "siegeOperationFrequency",
            "invasionFrequency", "stormFrequency", "siegeFrequency", "playerTheatreBias"
        };

        static bool logged;

        /// <summary>A war a province is in.</summary>
        public class WarNow
        {
            public string Id = "", Name = "", Enemy = "", Cause = "", State = "";
            public int Battles;
        }

        /// <summary>The war this province is in now, or its truce; null when it is at peace or the wars cannot be read.</summary>
        public static WarNow War(string region)
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            object state = mod != null ? Field(type, "state", mod) : null;
            System.Collections.IList wars = state != null ? Member(state, "Wars") as System.Collections.IList : null;
            if (wars == null || string.IsNullOrEmpty(region))
                return null;
            WarNow truce = null;
            foreach (object w in wars)
            {
                string a = Convert.ToString(Member(w, "NameA")), b = Convert.ToString(Member(w, "NameB"));
                string st = Convert.ToString(Member(w, "State"));
                bool first = a.IndexOf(region, StringComparison.OrdinalIgnoreCase) >= 0, second = b.IndexOf(region, StringComparison.OrdinalIgnoreCase) >= 0;
                if ((!first && !second) || (st != "War" && st != "Truce"))
                    continue;
                var war = new WarNow();
                war.Id = Convert.ToString(Member(w, "Id"));
                war.Name = Convert.ToString(Member(w, "Name"));
                war.Enemy = first ? b : a;
                war.Cause = Convert.ToString(Member(w, "Cause"));
                war.State = st;
                object battles = Member(w, "Battles");
                war.Battles = battles is int ? (int)battles : 0;
                if (st == "War")
                    return war;
                truce = war;
            }
            return truce;
        }

        /// <summary>Test only: asks the pack to declare a war on the player's province. Returns what it answered.</summary>
        public static string TestDeclare(string region)
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            // Reason: the pack's own "player province" pick answered with a war between two other provinces, so the
            // attacker is named: the province the player stands in.
            MethodInfo declare = type != null ? type.GetMethod("TryDeclareWar", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
            if (mod == null || declare == null)
                return "cannot";
            try
            {
                ulong now = DaggerfallWorkshop.DaggerfallUnity.Instance.WorldTime.Now.ToSeconds();
                return Convert.ToString(declare.Invoke(mod, new object[] { null, now, region, null }));
            }
            catch (Exception e)
            {
                return "failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message);
            }
        }

        /// <summary>Test only: ends every war this province is in. Returns how many were ended.</summary>
        public static int TestEnd(string region)
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            object state = mod != null ? Field(type, "state", mod) : null;
            System.Collections.IList wars = state != null ? Member(state, "Wars") as System.Collections.IList : null;
            int ended = 0;
            if (wars == null)
                return 0;
            foreach (object w in wars)
            {
                string a = Convert.ToString(Member(w, "NameA")), b = Convert.ToString(Member(w, "NameB"));
                FieldInfo st = w.GetType().GetField("State");
                if (st == null || (a.IndexOf(region, StringComparison.OrdinalIgnoreCase) < 0 && b.IndexOf(region, StringComparison.OrdinalIgnoreCase) < 0))
                    continue;
                st.SetValue(w, "Peace");
                ended++;
            }
            return ended;
        }

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Politics: the war records are not loaded.");
                }
                return;
            }
            // Reason: living wars, the hourly campaign, and every siege path read these before they place a soldier.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            SetInt(type, "armyDensity", mod, 0);
            SetInt(type, "politicalRumorFrequency", mod, 0);
            // Reason: wars are declared and fought on the map only. With no war armies allowed, no front reaching the
            // player and no raids, sieges or razings, nothing of a war is ever placed in a town or changes one.
            Set(type, "enableLivingWars", mod, true);
            Set(type, "abstractDistantWars", mod, true);
            SetInt(type, "dynamicWarFrequency", mod, 40);
            for (int i = 0; i < paper.Length; i++)
                SetInt(type, paper[i], mod, 0);
            HoldOthers(mod);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Politics: wars are fought on the map only and the town's people live through them. No army is raised. " + Status());
        }

        /// <summary>Whether a war can start, and how many armies are currently on the map.</summary>
        public static string Status()
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "wars=" + Bool(type, "enableLivingWars", mod)
                + " destruction=" + Bool(type, "buildingDestruction", mod)
                + " density=" + Int(type, "armyDensity", mod)
                + " rumors=" + Int(type, "politicalRumorFrequency", mod)
                + " armies=" + Armies(type, mod);
        }

        static int Armies(Type type, object mod)
        {
            object state = Field(type, "state", mod);
            if (state == null)
                return -1;
            object armies = Member(state, "Armies");
            if (armies == null)
                return -1;
            PropertyInfo count = armies.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(armies, null);
            return n is int ? (int)n : -1;
        }

        static void HoldOthers(object mod)
        {
            PropertyInfo gameObject = mod.GetType().GetProperty("gameObject");
            if (gameObject == null)
                return;
            object go = gameObject.GetValue(mod, null);
            if (go == null)
                return;
            MethodInfo get = go.GetType().GetMethod("GetComponents", new Type[] { typeof(Type) });
            if (get == null)
                return;
            MonoBehaviour[] parts = get.Invoke(go, new object[] { typeof(MonoBehaviour) }) as MonoBehaviour[];
            if (parts == null)
                return;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null || parts[i].GetType().Name == "WaysidePolitics")
                    continue;
                parts[i].enabled = false;
            }
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (property != null)
                return property.GetValue(null, null);
            FieldInfo field = type.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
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

        static void Set(Type type, string name, object target, bool value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(bool))
                field.SetValue(target, value);
        }

        static void SetInt(Type type, string name, object target, int value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(int))
                field.SetValue(target, value);
        }

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static int Int(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is int ? (int)value : -1;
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
