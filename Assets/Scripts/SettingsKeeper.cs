// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Keeps settings alive that another Daggerfall Unity install removes from the shared settings.ini.

using System;
using System.IO;
using IniParser;
using IniParser.Model;
using UnityEngine;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Every Daggerfall Unity install on a machine reads and writes the same settings.ini, and at each start a game
    /// deletes the settings it does not know. An older or unmodified install therefore wipes everything only this
    /// game has (the Additionals on/off boxes among them), and the next start here fills them in with defaults:
    /// the player's choices are gone.
    /// Reason: this game keeps a copy of the settings as it last wrote them ("settings.keep"). When a setting it
    /// knows is missing from settings.ini, the value comes back from that copy instead of from the defaults.
    /// Settings still present in settings.ini are never touched, so changes made in another install still count.
    /// </summary>
    public static class SettingsKeeper
    {
        const string keepExt = ".keep";

        /// <summary>
        /// Puts back settings that are known (in defaults), missing from the user's file and present in the kept copy.
        /// Call after settings.ini is read and before it is synced with the defaults.
        /// </summary>
        /// <returns>Number of settings put back.</returns>
        public static int Restore(FileIniDataParser parser, string iniPath, IniData defaults, IniData user)
        {
            int restored = 0;
            try
            {
                string keepPath = Path.ChangeExtension(iniPath, keepExt);
                if (parser == null || defaults == null || user == null || !File.Exists(keepPath))
                    return 0;

                IniData kept = parser.ReadFile(keepPath);
                foreach (SectionData section in defaults.Sections)
                {
                    SectionData keptSection = kept.Sections.GetSectionData(section.SectionName);
                    if (keptSection == null)
                        continue;

                    SectionData userSection = user.Sections.GetSectionData(section.SectionName);
                    if (userSection == null)
                    {
                        user.Sections.AddSection(section.SectionName);
                        userSection = user.Sections.GetSectionData(section.SectionName);
                    }

                    foreach (KeyData key in section.Keys)
                    {
                        if (userSection.Keys.ContainsKey(key.KeyName) || !keptSection.Keys.ContainsKey(key.KeyName))
                            continue;
                        userSection.Keys.AddKey(key.KeyName, keptSection.Keys[key.KeyName]);
                        restored++;
                    }
                }

                if (restored > 0)
                    Debug.LogFormat("SettingsKeeper: {0} setting(s) removed by another install were put back", restored);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("SettingsKeeper: could not read the kept settings: " + ex.Message);
            }
            return restored;
        }

        /// <summary>Stores the settings just written to settings.ini as the copy to restore from.</summary>
        public static void Keep(FileIniDataParser parser, string iniPath, IniData user)
        {
            try
            {
                if (parser != null && user != null)
                    parser.WriteFile(Path.ChangeExtension(iniPath, keepExt), user);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("SettingsKeeper: could not write the kept settings: " + ex.Message);
            }
        }
    }
}
