// Living World - one line per module on the built-in page. A dfmod added to the folder later is listed too.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingWorldList
    {
        static readonly Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "waysideassetforge", "Asset Forge" },
            { "waysidefoundryworlds", "Foundry Worlds" },
            { "waysidearchitecturefoundry", "Architecture Foundry" },
            { "waysidefoundryatmospheres", "Foundry Atmospheres" },
            { "waysidelifeeffects", "Life Effects" },
            { "waysidefestivals", "Festivals" },
            { "waysidecartography", "Cartography" },
            { "waysidescenery", "Scenery" },
            { "waysideworldbuilder", "World Builder" },
            { "waysidewitches", "Witches" },
            { "waysidevampiresociety", "Vampire Society" },
            { "waysidesettlements", "Settlements" },
            { "waysideprofessions", "Professions" },
            { "waysidepolitics", "Politics" },
            { "waysidenightstalkers", "Nightstalkers" },
            { "waysidenightcrimes", "Night Crimes" },
            { "waysidelivingactorai", "Actor AI" },
            { "waysidelifestructures", "Structures" },
            { "waysidelifequest", "Quests" },
            { "waysidelifenpcfoundry", "NPC Foundry" },
            { "waysidelifemainquest", "Main Quest" },
            { "waysidelifeadventuringparties", "Parties" },
            { "waysidelife", "Life" },
            { "waysidelegends", "Legends" },
            { "waysidelandscape", "Landscape" },
            { "waysideinvestigations", "Investigations" },
            { "waysidehouses", "Houses" },
            { "waysideheroes", "Heroes" },
            { "waysidefactions", "Factions" },
            { "waysidedungeons", "Dungeons" },
            { "waysidedirections", "Directions" },
            { "waysidediagnostics", "Diagnostics" },
            { "waysidedenizens", "Denizens" }
        };

        static readonly Dictionary<string, Mod> opened = new Dictionary<string, Mod>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every module file. Ones already in the game come first, in the order they loaded.</summary>
        public static string[] Files()
        {
            string directory = BuiltInPacks.PathOf(BuiltInPacks.LivingWorldFolder);
            if (!Directory.Exists(directory))
                return new string[0];
            string[] all = Directory.GetFiles(directory, "*" + ModManager.MODEXTENSION, SearchOption.TopDirectoryOnly);
            List<string> live = new List<string>();
            List<string> held = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                if (Running(all[i]))
                    live.Add(all[i]);
                else
                    held.Add(all[i]);
            }
            live.Sort(ByLoadOrder);
            held.Sort(ByName);
            live.AddRange(held);
            return live.ToArray();
        }

        public static string Title(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            string title;
            if (name != null && titles.TryGetValue(name, out title))
                return title;
            if (string.IsNullOrEmpty(name))
                return "Module";
            if (name.StartsWith("wayside", StringComparison.OrdinalIgnoreCase) && name.Length > 7)
                name = name.Substring(7);
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        public static bool Running(string file)
        {
            return FindLoaded(file) != null;
        }

        /// <summary>The loaded module, or a settings-only copy when it is not running. Null when it has no settings.</summary>
        public static Mod ForSettings(string file)
        {
            Mod live = FindLoaded(file);
            if (live != null)
                return live.HasSettings ? live : null;
            Mod cached;
            if (opened.TryGetValue(file, out cached))
                return cached != null && cached.HasSettings ? cached : null;
            if (!File.Exists(file))
                return null;
            AssetBundle bundle = AssetBundle.LoadFromFile(file);
            if (bundle == null)
                return null;
            Mod mod = new Mod(Path.GetFileNameWithoutExtension(file), Path.GetDirectoryName(file), bundle);
            mod.IsBuiltIn = true;
            opened[file] = mod;
            return mod.HasSettings ? mod : null;
        }

        static Mod FindLoaded(string file)
        {
            if (ModManager.Instance == null)
                return null;
            string name = Path.GetFileNameWithoutExtension(file);
            foreach (Mod mod in ModManager.Instance.Mods)
            {
                if (mod != null && mod.IsBuiltIn && !mod.IsCore &&
                    string.Equals(mod.FileName, name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetFileName(mod.DirPath), BuiltInPacks.LivingWorldFolder, StringComparison.OrdinalIgnoreCase))
                    return mod;
            }
            return null;
        }

        static int ByLoadOrder(string a, string b)
        {
            return Index(a) - Index(b);
        }

        static int ByName(string a, string b)
        {
            return string.Compare(Title(a), Title(b), StringComparison.OrdinalIgnoreCase);
        }

        static int Index(string file)
        {
            Mod mod = FindLoaded(file);
            if (mod == null || ModManager.Instance == null)
                return 0;
            int i = 0;
            foreach (Mod listed in ModManager.Instance.Mods)
            {
                if (listed == mod)
                    return i;
                i++;
            }
            return 0;
        }
    }
}
