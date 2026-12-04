// Living World - weather particles. Mist, dust, pollen and fireflies stay. The sunrise controller
// turns the sun back on after our night rule, so that part is held off.
using System;
using System.Reflection;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLifeEffects
    {
        static bool logged;
        static bool watching;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word on the sun.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeEffectsMod.WaysideLifeEffects");
            if (type == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Life Effects: the particle pack is not loaded.");
                }
                return;
            }
            object mod = Field(type, "instance", null);
            object settings = mod != null ? Field(type, "settings", mod) : null;
            bool held = false;
            if (settings != null)
            {
                FieldInfo sun = settings.GetType().GetField("SunriseSunsetEnhancement", BindingFlags.Public | BindingFlags.Instance);
                if (sun != null)
                {
                    // Reason: their sun update enables the light after ours has switched it off for the night.
                    sun.SetValue(settings, false);
                    held = true;
                }
            }
            if (!watching)
            {
                watching = true;
                GameObject watch = new GameObject("LivingLifeEffectsWatch");
                UnityEngine.Object.DontDestroyOnLoad(watch);
                watch.AddComponent<LivingLifeEffectsWatch>();
            }
            if (logged)
                return;
            logged = true;
            Debug.Log(held
                ? "Living Life Effects: mist, dust, pollen and fireflies stay. The sun stays ours, including at night."
                : "Living Life Effects: the pack is loaded, but its sun control could not be held.");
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

    /// <summary>One outdoor reading, so a boot can show the particles are actually running.</summary>
    public class LivingLifeEffectsWatch : MonoBehaviour
    {
        float outdoors;

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlayingGame() || game.PlayerEnterExit == null)
                return;
            if (game.PlayerEnterExit.IsPlayerInside)
            {
                outdoors = 0f;
                return;
            }
            outdoors += Time.unscaledDeltaTime;
            if (outdoors < 5f)
                return;
            Report(game);
            Destroy(gameObject);
        }

        void Report(GameManager game)
        {
            Type type = LivingLifeEffects.Find("WaysideLifeEffectsMod.WaysideLifeEffects");
            object mod = type != null ? LivingLifeEffects.Field(type, "instance", null) : null;
            object settings = mod != null ? LivingLifeEffects.Field(type, "settings", mod) : null;
            bool sunHeld = false;
            if (settings != null)
            {
                FieldInfo sun = settings.GetType().GetField("SunriseSunsetEnhancement", BindingFlags.Public | BindingFlags.Instance);
                object value = sun != null ? sun.GetValue(settings) : null;
                sunHeld = value is bool && (bool)value == false;
            }
            int mist = Count(mod, "particleController", "mistSystem");
            int dust = Count(mod, "particleController", "dustSystem");
            int flies = Count(mod, "biomeAmbientParticleController", "fireflySystem");
            string mistLive = Live(mod, "particleController", "mistSystem");
            string weather = "weather=unknown inside=?";
            object environment = mod != null ? LivingLifeEffects.Field(mod.GetType(), "environment", mod) : null;
            object state = environment != null ? LivingLifeEffects.Field(environment.GetType(), "current", environment) : null;
            if (state == null && environment != null)
            {
                PropertyInfo current = environment.GetType().GetProperty("CurrentState", BindingFlags.Public | BindingFlags.Instance);
                if (current != null)
                    state = current.GetValue(environment, null);
            }
            if (state != null)
            {
                object w = LivingLifeEffects.Field(state.GetType(), "Weather", state);
                object inside = LivingLifeEffects.Field(state.GetType(), "IsInside", state);
                weather = "weather=" + w + " inside=" + inside;
            }
            string light = "sun=missing";
            SunlightManager manager = (SunlightManager)FindObjectOfType(typeof(SunlightManager));
            Light day = manager != null ? manager.GetComponent<Light>() : null;
            if (day != null)
                light = "sun=" + (day.enabled ? "on" : "off") + " intensity=" + day.intensity.ToString("0.00");
            int hour = -1;
            if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null && DaggerfallUnity.Instance.WorldTime.Now != null)
                hour = DaggerfallUnity.Instance.WorldTime.Now.Hour;
            Debug.Log("Living Life Effects outdoors: mist=" + mist + " dust=" + dust + " fireflies=" + flies
                + " " + mistLive + " " + weather
                + " sunHeld=" + sunHeld + " hour=" + hour + " " + light);
        }

        static int Count(object mod, string controller, string system)
        {
            if (mod == null)
                return -1;
            object part = LivingLifeEffects.Field(mod.GetType(), controller, mod);
            if (part == null)
                return -1;
            object particles = LivingLifeEffects.Field(part.GetType(), system, part);
            ParticleSystem live = particles as ParticleSystem;
            if (live == null)
                return -1;
            return live.particleCount;
        }

        static string Live(object mod, string controller, string system)
        {
            if (mod == null)
                return "mistLive=missing";
            object part = LivingLifeEffects.Field(mod.GetType(), controller, mod);
            if (part == null)
                return "mistLive=missing";
            object particles = LivingLifeEffects.Field(part.GetType(), system, part);
            ParticleSystem live = particles as ParticleSystem;
            if (live == null)
                return "mistLive=missing";
            return "playing=" + live.isPlaying + " rate=" + live.emission.rateOverTime.constant.ToString("0.00");
        }
    }
}
