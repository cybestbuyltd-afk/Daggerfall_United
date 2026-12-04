// Living World - the rival agent of the Emperor. The agent travels the Bay on the map, eats, sleeps, takes work
// and grows, but the pack places no body and asks no question at a new game. Where the agent is and what they
// carry is read here (Agent); when they reach a town, the town's own people host them (NpcMinds.NpcHeroVisit).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingHeroes
    {
        static readonly string[] closed =
        {
            "askOnFirstLoad", "witnessCanonDeeds", "creativeInterstitials", "spawnKnownLoreActors",
            "enablePhysicalAgent", "useOptionalScenery", "enableWildernessCamping", "reactToPoliticsSieges"
        };

        // Reason: these run the agent's journey on the map only - nothing of them is placed in the world.
        static readonly string[] open = { "enableNeedsSchedule", "enableHeroProgression", "enableSideWork", "livingPersistentHeroTravel" };

        /// <summary>The rival agent as the map has them now.</summary>
        public class AgentNow
        {
            public string Name = "", Activity = "", Goal = "", Life = "";
            public int MapX, MapY, Gold, Level;
        }

        /// <summary>The rival agent, or null when this game has none. The first call in a game sets the agent on their way.</summary>
        public static AgentNow Agent()
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            object state = mod != null ? Field(type, "state", mod) : null;
            if (state == null)
                return null;
            try
            {
                Type st = state.GetType();
                if (!(bool)st.GetField("AlternateAgentActive").GetValue(state))
                {
                    // Reason: the pack waits to be told who carries the Emperor's errand. The player's own quests are
                    // left as they are; a second agent simply sets out as well.
                    MethodInfo choose = type.GetMethod("SelectAlternateAgent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (choose == null)
                        return null;
                    choose.Invoke(mod, new object[] { false, false });
                    if (!(bool)st.GetField("AlternateAgentActive").GetValue(state))
                        return null;
                }
                var a = new AgentNow();
                a.Name = Convert.ToString(st.GetField("AlternateAgentName").GetValue(state));
                a.Activity = Convert.ToString(st.GetField("HeroActivity").GetValue(state));
                a.Goal = Convert.ToString(st.GetField("GoalLocationName").GetValue(state));
                a.Life = Convert.ToString(st.GetField("HeroLifeState").GetValue(state));
                a.MapX = (int)st.GetField("StrategicMapX").GetValue(state);
                a.MapY = (int)st.GetField("StrategicMapY").GetValue(state);
                a.Gold = (int)st.GetField("HeroGold").GetValue(state);
                a.Level = (int)st.GetField("HeroLevel").GetValue(state);
                return a.Name.Length > 0 ? a : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Test only: moves the agent's place on the map, as their road would.</summary>
        public static void TestMove(int dx)
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            object state = mod != null ? Field(type, "state", mod) : null;
            FieldInfo x = state != null ? state.GetType().GetField("StrategicMapX") : null;
            if (x != null)
                x.SetValue(state, (int)x.GetValue(state) + dx);
        }

        /// <summary>Takes coin out of the agent's purse. Returns what was really taken.</summary>
        public static int Spend(int gold)
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            object state = mod != null ? Field(type, "state", mod) : null;
            FieldInfo purse = state != null ? state.GetType().GetField("HeroGold") : null;
            if (purse == null || gold <= 0)
                return 0;
            int has = (int)purse.GetValue(state);
            int take = Math.Min(has, gold);
            if (take > 0)
                purse.SetValue(state, has - take);
            return take;
        }

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Heroes: the hero records are not loaded.");
                }
                return;
            }
            // Reason: the director places an agent only while these are on, and the new-game prompt reads the first flag.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            SetInt(type, "heroEncounterFrequency", mod, 0);
            SetInt(type, "heroRumorFrequency", mod, 0);
            SetInt(type, "sideWorkChancePercent", mod, 40);
            for (int i = 0; i < open.Length; i++)
                Set(type, open[i], mod, true);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Heroes: the rival agent travels on the map and the town's people host them. No body is placed. " + Status());
        }

        /// <summary>Whether an agent can appear, and whether a new game will be interrupted.</summary>
        public static string Status()
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "ask=" + Bool(type, "askOnFirstLoad", mod)
                + " agent=" + Bool(type, "enablePhysicalAgent", mod)
                + " lore=" + Bool(type, "spawnKnownLoreActors", mod)
                + " encounters=" + Int(type, "heroEncounterFrequency", mod)
                + " rumors=" + Int(type, "heroRumorFrequency", mod);
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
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
