// NPC Minds - clears away store files that hold nothing. Once per launch, before any game is running.
// Reason: until worlds were only written when they had changed, every launch and every load left an empty world
// file behind ("Nameless-1a2b3c4d.json" for the title screen's stand-in player, "<name>.json" for the moment
// between a load's start and its end) - hundreds of files that belong to no game.
using System;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcStoreTidy
    {
        // Reason: an empty world is under a kilobyte; older versions wrote a few more fields.
        const int MaxEmptyWorld = 6000, MaxEmptyOther = 400;

        public static void Run()
        {
            try
            {
                string root = NpcMindsConfig.Directory;
                string worlds = Path.Combine(root, "World");
                if (!Directory.Exists(worlds))
                    return;
                int removed = 0;
                foreach (string file in Directory.GetFiles(worlds, "*.json"))
                {
                    string name = Path.GetFileName(file);
                    string people = Path.Combine(Path.Combine(root, "Profiles"), name);
                    string sim = Path.Combine(Path.Combine(root, "Sim"), name);
                    string habits = Path.Combine(Path.Combine(root, "Habits"), name);
                    // Reason: a world goes only when all four of its files are empty - anything else is someone's game.
                    if (!Empty(file, MaxEmptyWorld, "\"Towns\":[]", "\"StoryLog\":[]", "\"Deeds\":[]", "\"Book\":[]", "\"Plans\":[]") ||
                        !Empty(people, 4, "[]") || !Empty(sim, MaxEmptyOther, "\"People\":[]", "\"Towns\":[]") ||
                        !Empty(habits, MaxEmptyOther, "\"Habits\":[]", "\"OwnDeeds\":[]"))
                        continue;
                    foreach (string f in new[] { file, people, sim, habits })
                        if (File.Exists(f))
                            File.Delete(f);
                    removed++;
                }
                if (removed > 0)
                    Debug.Log("NPC Minds tidy: removed " + removed + " empty NPC world" + (removed == 1 ? "" : "s") + " that belonged to no game.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds tidy: " + ex.Message);
            }
        }

        /// <summary>True when the file is missing, or small and holds every mark of an empty store.</summary>
        static bool Empty(string path, int maxBytes, params string[] marks)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                return true;
            if (info.Length > maxBytes)
                return false;
            // Reason: older files were written with spaces and line breaks ("Towns": []); newer ones without.
            string text = File.ReadAllText(path).Replace(" ", "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
            foreach (string mark in marks)
                if (!text.Contains(mark))
                    return false;
            return true;
        }
    }
}
