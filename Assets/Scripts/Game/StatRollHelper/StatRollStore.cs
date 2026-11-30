// Reason: best-roll for current character + auto-roll target (JSON under persistentDataPath/StatRollHelper).
using System;
using System.IO;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game.StatRollHelper
{
    [Serializable]
    public class StatRollSettings
    {
        /// <summary>Auto-roll target as points below class maximum (0 = perfect).</summary>
        public int TargetBelowMax = 20;
    }

    public static class StatRollStore
    {
        static readonly fsSerializer Serializer = new fsSerializer();
        static StatRollSettings settings;

        public static int BestSum { get; private set; }

        public static void ClearBest()
        {
            BestSum = 0;
        }

        public static bool TrySetBest(int sum)
        {
            if (sum <= BestSum)
                return false;
            BestSum = sum;
            return true;
        }

        static string Folder
        {
            get
            {
                string dir = Path.Combine(Application.persistentDataPath, "StatRollHelper");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return dir;
            }
        }

        static string SettingsPath
        {
            get { return Path.Combine(Folder, "settings.json"); }
        }

        public static StatRollSettings Settings
        {
            get
            {
                if (settings == null)
                    settings = LoadSettings();
                return settings;
            }
        }

        static StatRollSettings LoadSettings()
        {
            try
            {
                string legacy = Path.Combine(Folder, "best_roll.json");
                if (File.Exists(legacy))
                    File.Delete(legacy);

                if (File.Exists(SettingsPath))
                {
                    fsData fs = fsJsonParser.Parse(File.ReadAllText(SettingsPath));
                    StatRollSettings loaded = null;
                    if (Serializer.TryDeserialize(fs, ref loaded).Succeeded && loaded != null)
                        return loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("StatRollHelper settings load: " + ex.Message);
            }
            return new StatRollSettings();
        }

        public static void SaveSettings()
        {
            try
            {
                fsData fs;
                Serializer.TrySerialize(Settings, out fs);
                File.WriteAllText(SettingsPath, fsJsonPrinter.PrettyJson(fs));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("StatRollHelper settings save: " + ex.Message);
            }
        }

        // Reason: wipe best when a brand-new game character begins
        public static void HookNewGameClear()
        {
            StartGameBehaviour.OnNewGame += ClearBest;
        }
    }
}
