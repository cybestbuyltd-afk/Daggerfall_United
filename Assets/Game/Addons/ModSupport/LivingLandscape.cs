// Living World - rivers and roads on the classic Iliac Bay. A generated world is not this bay,
// so that path stays off. Towns are not moved.
using System;
using System.Reflection;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLandscape
    {
        static bool logged;
        static bool watching;

        /// <summary>Called after every mod has started. The overlay may still be waiting on the map files.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLandscapeMod.WaysideLandscape");
            if (type == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Landscape: the river and road pack is not loaded.");
                }
                return;
            }
            object mod = Field(type, "instance", null);
            if (mod != null && Flag(type, "pipelineOperational", mod))
            {
                // Reason: that path replaces the Iliac Bay. This game does not have the extension it needs.
                SetFlag(type, "pipelineOperational", mod, false);
                Debug.Log("Living Landscape: a generated world was switched off. The Iliac Bay stays.");
            }
            if (watching)
                return;
            watching = true;
            GameObject watch = new GameObject("LivingLandscapeWatch");
            UnityEngine.Object.DontDestroyOnLoad(watch);
            watch.AddComponent<LivingLandscapeWatch>();
        }

        internal static bool Flag(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static void SetFlag(Type type, string name, object target, bool value)
        {
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (info != null)
                info.SetValue(target, value);
        }

        internal static object Field(Type type, string name, object target)
        {
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return info != null ? info.GetValue(target) : null;
        }

        internal static Type Find(string name)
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

    /// <summary>One reading once the classic overlay has finished, or the reason it did not.</summary>
    public class LivingLandscapeWatch : MonoBehaviour
    {
        float played;

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlayingGame())
                return;
            played += Time.unscaledDeltaTime;
            if (played < 8f)
                return;
            Report();
            Destroy(gameObject);
        }

        void Report()
        {
            Type type = LivingLandscape.Find("WaysideLandscapeMod.WaysideLandscape");
            object mod = type != null ? LivingLandscape.Field(type, "instance", null) : null;
            if (mod == null)
            {
                Debug.Log("Living Landscape: the pack did not stay loaded.");
                return;
            }
            bool classic = LivingLandscape.Flag(type, "classicOverlay", mod);
            bool generated = LivingLandscape.Flag(type, "pipelineOperational", mod);
            object status = LivingLandscape.Field(type, "lastStatus", mod);
            int rivers = Count(mod, "RiverNetwork", "RiverCount");
            int roads = Count(mod, "RouteNetwork", "RoadPixelCount");
            Debug.Log("Living Landscape: classic=" + classic + " generated=" + generated
                + " rivers=" + rivers + " roads=" + roads + " status=" + status);
        }

        static int Count(object mod, string network, string number)
        {
            object world = LivingLandscape.Field(mod.GetType(), "world", mod);
            if (world == null)
                return -1;
            object net = LivingLandscape.Field(world.GetType(), network, world);
            if (net == null)
            {
                PropertyInfo property = world.GetType().GetProperty(network, BindingFlags.Public | BindingFlags.Instance);
                if (property != null)
                    net = property.GetValue(world, null);
            }
            if (net == null)
                return -1;
            object value = LivingLandscape.Field(net.GetType(), number, net);
            if (value == null)
            {
                PropertyInfo property = net.GetType().GetProperty(number, BindingFlags.Public | BindingFlags.Instance);
                if (property != null)
                    value = property.GetValue(net, null);
            }
            return value is int ? (int)value : -1;
        }
    }
}
