// Living World - wilderness ruins and camps. They stand outside a town. The town, its houses and its
// interiors are left alone, and the sites are not given a crowd of their own.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingStructures
    {
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeStructuresMod.WaysideLifeStructures");
            object mod = type != null ? Field(type, "instance", null) : null;
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Structures: the ruins and camps are not loaded.");
                }
                return;
            }
            // Reason: a town already has our people and our houses. These sites are wilderness places only.
            bool held = Hold(mod, "placementDirector", "enableOccupants", false);
            held = Hold(mod, "placementDirector", "enableHostileOccupants", false) && held;
            held = Hold(mod, "dressingDirector", "enableCityDressing", false) && held;
            held = Hold(mod, "dressingDirector", "enableDungeonDressing", false) && held;
            held = Hold(mod, "interiorDressingDirector", "enableInteriorDressing", false) && held;
            held = Hold(mod, "houseVariationDirector", "enabled", false) && held;
            held = Hold(mod, "siegeCampDirector", "enableSiegeCamps", false) && held;
            Type rumors = Find("WaysideLifeStructuresMod.StructureRumorBridge");
            held = Set(rumors, "enabled", null, false) && held;
            if (logged)
                return;
            logged = true;
            Debug.Log(held
                ? "Living Structures: ruins and camps stand in the wilderness. A town is left alone, and nobody is placed in them."
                : "Living Structures: the pack is loaded, but the town gates could not all be held.");
        }

        /// <summary>Where the placer is, and whether the town gates are still held.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeStructuresMod.WaysideLifeStructures");
            object mod = type != null ? Field(type, "instance", null) : null;
            if (mod == null)
                return "missing";
            object director = Field(type, "placementDirector", mod);
            string snap = "no snapshot";
            if (director != null)
            {
                MethodInfo method = director.GetType().GetMethod("DiagnosticSnapshot", BindingFlags.Public | BindingFlags.Instance);
                if (method != null)
                {
                    object text = method.Invoke(director, null);
                    snap = text != null ? text.ToString() : "empty";
                }
            }
            return snap
                + " occupants=" + Flag(mod, "placementDirector", "enableOccupants")
                + " townDress=" + Flag(mod, "dressingDirector", "enableCityDressing")
                + " interiors=" + Flag(mod, "interiorDressingDirector", "enableInteriorDressing")
                + " houses=" + Flag(mod, "houseVariationDirector", "enabled")
                + " siege=" + Flag(mod, "siegeCampDirector", "enableSiegeCamps");
        }

        static string Flag(object owner, string child, string name)
        {
            object target = Field(owner.GetType(), child, owner);
            if (target == null)
                return "missing";
            FieldInfo info = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return info != null ? info.GetValue(target).ToString() : "missing";
        }

        static bool Hold(object owner, string child, string name, bool value)
        {
            object target = Field(owner.GetType(), child, owner);
            return target != null && Set(target.GetType(), name, target, value);
        }

        static bool Set(Type type, string name, object target, bool value)
        {
            if (type == null)
                return false;
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (info == null)
                return false;
            info.SetValue(target, value);
            return true;
        }

        static object Field(Type type, string name, object target)
        {
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return info != null ? info.GetValue(target) : null;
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
