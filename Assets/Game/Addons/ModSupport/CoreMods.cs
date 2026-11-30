// Core mods: mods whose code is compiled into the game, so the player has nothing to install.
// NPC Minds (AI conversation and the living town) and NPC Voices (people speak out loud) are the first two.
//
// Each one is still a Mod to the rest of the game: it is started through its [Invoke] entry point, keeps data in
// the save, takes mod messages, and its settings open in the game's mod settings window. That is why their source
// files are byte-for-byte the mods' own (copied by tools/sync_npc_mods_to_core.ps1) and are never edited here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class CoreMods
    {
        public const string NpcMindsTitle = "NPC Minds";
        public const string NpcVoicesTitle = "NPC Voices";
        public const string HotkeyBarTitle = "Hotkey Bar";

        // Resources folder holding each core mod's settings layout (modsettings.json)
        const string resourcesFolder = "CoreMods/";
        const string settingsAsset = "modsettings.json";

        /// <summary>
        /// Adds the core mods to the mod list. Called once by the mod manager, after the installed mods are found.
        /// </summary>
        /// <param name="mods">The mod manager's list.</param>
        /// <param name="isInstalled">True when a mod with this title is already in the list.</param>
        internal static void Register(List<Mod> mods, Func<string, bool> isInstalled)
        {
            // Reason: the file names and GUIDs are those of the .dfmod files these mods were, so saves made with them
            // ("mod_NpcMinds.txt") and settings changed in the mod settings window are still found.
            Add(mods, isInstalled, "NpcMinds", new ModInfo
            {
                ModTitle = NpcMindsTitle,
                ModVersion = "1.7.0",
                ModAuthor = "Cursor Agent",
                DFUnity_Version = VersionInfo.DaggerfallUnityVersion,
                ModDescription = "Talk freely with every person through an AI model; the town lives on between visits.",
                GUID = "5c2e9a71-8d34-4f0b-b6e1-3a7f90c4d258",
            }, typeof(NpcMinds.NpcMindsMod), DaggerfallUnity.Settings.NpcMindsEnabled);

            Add(mods, isInstalled, "NpcVoices", new ModInfo
            {
                ModTitle = NpcVoicesTitle,
                ModVersion = "1.1.0",
                ModAuthor = "Cursor Agent",
                DFUnity_Version = VersionInfo.DaggerfallUnityVersion,
                ModDescription = "People speak their lines out loud with an offline neural voice, heard from where they stand.",
                GUID = "e3a7c52d-91f4-4b6e-8d20-7f1c9b04a6e5",
            }, typeof(NpcVoices.NpcVoicesMod), DaggerfallUnity.Settings.NpcVoicesEnabled);

            Add(mods, isInstalled, "HotkeyBar", new ModInfo
            {
                ModTitle = HotkeyBarTitle,
                ModVersion = "0.9.0",
                ModAuthor = "Macadaynu",
                DFUnity_Version = VersionInfo.DaggerfallUnityVersion,
                ModDescription = "Slots for weapons, spells and items on the number keys.",
                GUID = "b394f751-069e-4bab-9627-9bc6934fc533",
            }, typeof(HotkeysMod), DaggerfallUnity.Settings.HotkeyBarEnabled, false);
        }

        /// <summary>The core mod with this title, or null when it is not part of this game (or an installed mod replaced it).</summary>
        public static Mod Find(string title)
        {
            if (ModManager.Instance == null)
                return null;
            Mod mod = ModManager.Instance.GetMod(title);
            return mod != null && mod.IsCore ? mod : null;
        }

        static void Add(List<Mod> mods, Func<string, bool> isInstalled, string fileName, ModInfo info, Type entry, bool enabled, bool hasSettings = true)
        {
            // Reason: the same mod installed as a .dfmod is the player's own choice of version; running both would
            // answer every talk twice and write the same save data twice
            if (isInstalled(info.ModTitle))
            {
                Debug.LogFormat("ModManager - core mod {0} left out: a mod with this title is installed", info.ModTitle);
                return;
            }

            var assets = new Dictionary<string, UnityEngine.Object>();
            if (hasSettings)
            {
                TextAsset settings = Resources.Load<TextAsset>(resourcesFolder + fileName + "/modsettings");
                if (settings != null)
                    assets[settingsAsset] = settings;
                else
                    Debug.LogWarningFormat("ModManager - core mod {0} has no settings layout in Resources/{1}{2}", info.ModTitle, resourcesFolder, fileName);
            }

            Mod mod = new Mod(fileName, info, new Type[] { entry }, assets);
            // Reason: a core mod switched off in Advanced Settings > Additionals stays in the list (so its page can
            // switch it back on) and is dropped, like any disabled mod, when the game starts
            mod.Enabled = enabled;
            // Reason: after every installed mod, so the mods they may talk to are already started
            mod.LoadPriority = mods.Count > 0 ? mods[mods.Count - 1].LoadPriority + 1 : 0;
            mods.Add(mod);
            Debug.LogFormat("ModManager - core mod {0} {1} added ({2})", info.ModTitle, info.ModVersion, enabled ? "on" : "off");
        }
    }
}
