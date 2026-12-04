// Living World - dungeon layouts. The pack rebuilds an ordinary dungeon from the game's own blocks
// when you enter it, and keeps the quest's core blocks. Main-story dungeons are left alone.
// This game does not use the smaller-dungeon switch, so the shipped "smaller only" choice would
// never run. Our code widens that to every ordinary dungeon. A choice of large dungeons is kept.
using System;
using System.Reflection;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingDungeons
    {
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideDungeonsMod.WaysideDungeons");
            if (type == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Dungeons: the pack is not loaded.");
                }
                return;
            }
            object config = Field(type, "Config");
            int mode = -1;
            if (config != null)
            {
                FieldInfo activation = config.GetType().GetField("ActivationMode", BindingFlags.Public | BindingFlags.Instance);
                if (activation != null)
                {
                    mode = (int)activation.GetValue(config);
                    // Reason: mode 0 waits for the smaller-dungeon switch, which this game leaves off. Large-only (2) is a real choice and stays.
                    if (mode == 0 && !DaggerfallUnity.Settings.SmallerDungeons)
                    {
                        activation.SetValue(config, 1);
                        mode = 1;
                    }
                }
            }
            if (logged)
                return;
            logged = true;
            Debug.Log(mode == 1
                ? "Living Dungeons: ordinary dungeons gain the design schools, set-pieces and ambient sound. Main-story dungeons stay as they are. The town, the talk and the journal stay ours."
                : "Living Dungeons: the pack is loaded. Its own setting chooses which dungeons expand. Main-story dungeons stay as they are.");
        }

        static object Field(Type type, string name)
        {
            FieldInfo info = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            if (info == null)
            {
                Debug.Log("Living Dungeons: missing field " + name);
                return null;
            }
            return info.GetValue(null);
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
