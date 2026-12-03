// Reason: Wilderness Overhaul starts on King of Worms' DREAM 2026 preset. A file the player saved is left as they saved it.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings
{
    public partial class ModSettingsData
    {
        const string DreamWildernessGuid = "2beb90e5-de58-43cf-b61c-46652f5ecbe3";

        /// <summary>The shipped DREAM 2026 preset, or null for every other mod and when the file is absent.</summary>
        Preset DreamWildernessPreset()
        {
            if (mod == null || !string.Equals(mod.GUID, DreamWildernessGuid, StringComparison.OrdinalIgnoreCase))
                return null;

            string path = Path.Combine(Application.streamingAssetsPath, "Presets", mod.FileName, "DREAM 2026.json");
            Preset preset = new Preset();
            if (!TryDeserialize(path, ref preset) || preset.Values == null)
                return null;
            return preset;
        }

        /// <summary>True when every value in the DREAM 2026 preset is the value now stored.</summary>
        bool UsesDreamWilderness(IPreset candidate)
        {
            Preset dream = DreamWildernessPreset();
            if (dream == null || candidate == null || candidate.Values == null)
                return false;

            foreach (KeyValuePair<string, Dictionary<string, string>> section in dream.Values)
            {
                Dictionary<string, string> other;
                if (!candidate.Values.TryGetValue(section.Key, out other))
                    return false;
                foreach (KeyValuePair<string, string> key in section.Value)
                {
                    string value;
                    if (!other.TryGetValue(key.Key, out value) || value != key.Value)
                        return false;
                }
            }
            return true;
        }
    }
}
