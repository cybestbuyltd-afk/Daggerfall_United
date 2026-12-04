// Living World - adventuring companies. The pack's guild job board is kept and used: the town's own fighters
// band together, claim its contracts and settle them (NpcMinds.NpcCompany). The pack sends no party of its own
// into town, posts no second quest and writes no deed into the rumour mill.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingParties
    {
        static readonly string[] closed =
        {
            "adventuringPartiesEnabled", "enableLivingCompany", "enablePersistentCompanyMemory",
            "livingPersistentCompanyJourneys", "enableVerifiedCompanyQuests", "enableGuildLife",
            "enableGuildJobBoard", "enablePartyChatter", "enableTownErrands", "enableMemberErrands",
            "enableRegionalHeroes", "enablePhysicalNightCamp", "enableCombatChatter", "enableContextualAdvice"
        };

        static readonly string[] chances =
        {
            "dungeonChance", "dungeonExteriorChance", "tavernChance", "wildernessChance",
            "townErrandChancePercent", "chatterChancePercent"
        };

        static bool logged;

        const string BoardType = "WaysideLifeAdventuringPartiesMod.CompanyGuildJobBoard";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        // Reason: the pack switches its board off with its own companies; ours need it open each time it is used.
        static Type Board()
        {
            Type board = Find(BoardType);
            if (board == null)
                return null;
            MethodInfo configure = board.GetMethod("Configure", Any);
            if (configure == null)
                return null;
            configure.Invoke(null, new object[] { true, 2, 24, false });
            return board;
        }

        /// <summary>A company takes an open contract of this guild from the board. Returns id, guild, objective - or null.</summary>
        public static string[] Claim(string guild, string company)
        {
            try
            {
                Type board = Board();
                MethodInfo claim = board != null ? board.GetMethod("TryClaimJob", Any) : null;
                if (claim == null)
                    return null;
                object[] args = { guild, company, null };
                if (!(bool)claim.Invoke(null, args) || args[2] == null)
                    return null;
                Type job = args[2].GetType();
                return new string[]
                {
                    Convert.ToString(job.GetField("JobId").GetValue(args[2])),
                    Convert.ToString(job.GetField("GuildName").GetValue(args[2])),
                    Convert.ToString(job.GetField("ObjectiveText").GetValue(args[2]))
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Writes how a claimed contract ended on the board.</summary>
        public static void Resolve(string jobId, bool won)
        {
            try
            {
                Type board = Board();
                MethodInfo resolve = board != null ? board.GetMethod("ResolveJob", Any) : null;
                if (resolve != null && !string.IsNullOrEmpty(jobId))
                    resolve.Invoke(null, new object[] { jobId, won });
            }
            catch (Exception)
            {
            }
        }

        /// <summary>The board as it stands: every contract, who holds it and how it ended.</summary>
        public static string BoardNow()
        {
            try
            {
                Type board = Board();
                MethodInfo status = board != null ? board.GetMethod("DebugStatus", Any) : null;
                return status != null ? Convert.ToString(status.Invoke(null, null)).Replace("\r", "").Replace("\n", " ; ") : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeAdventuringPartiesMod.AdventuringParties");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Parties: the company records are not loaded.");
                }
                return;
            }
            // Reason: Update clears any party and skips the spawn path while the first flag is off. Memory off stops rumour-mill deeds.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            for (int i = 0; i < chances.Length; i++)
                SetInt(type, chances[i], mod, 0);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Parties: the town's own fighters take the guild board's contracts. The pack sends no party out. " + Status());
        }

        /// <summary>Whether a party is allowed, and how many members are standing in the world.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeAdventuringPartiesMod.AdventuringParties");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "enabled=" + Bool(type, "adventuringPartiesEnabled", mod)
                + " quests=" + Bool(type, "enableVerifiedCompanyQuests", mod)
                + " members=" + Count(type, "members", mod);
        }

        static int Count(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            if (value == null)
                return -1;
            PropertyInfo count = value.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(value, null);
            return n is int ? (int)n : -1;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            FieldInfo field = type.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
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
