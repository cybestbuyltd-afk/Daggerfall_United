// NPC Minds - which playthrough's files the profile and world stores use: the character's name plus the world id
// kept in the game save. Split from NpcProfileStore to keep files small.
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static partial class NpcProfileStore
    {
        /// <summary>This playthrough's id, kept in the game save ("" for saves made before it existed).</summary>
        public static string WorldId { get; private set; }

        /// <summary>
        /// Moves to another playthrough's files. Reason: two characters with the same name (or a new game) shared one
        /// world; the old one is written out first so nothing it changed is lost.
        /// </summary>
        public static void SetWorld(string id)
        {
            id = id ?? "";
            if (id == (WorldId ?? ""))
                return;
            // Reason: before any game runs (title screen) the player is DFU's test name "Nameless", and saving here
            // wrote an empty world file for that name on every launch (367 "Nameless-*.json" files).
            bool titleScreen = GameManager.HasInstance && GameManager.Instance.StateManager != null &&
                               !GameManager.Instance.StateManager.GameInProgress && PlayerName() == "Nameless";
            if (!titleScreen)
            {
                if (profiles != null)
                    Save();
                NpcWorldStore.Save();
            }
            WorldId = id;
        }

        /// <summary>The file key for this playthrough: the character's name, plus the world id when there is one.</summary>
        public static string StoreName()
        {
            return string.IsNullOrEmpty(WorldId) ? PlayerName() : PlayerName() + "-" + WorldId;
        }

        /// <summary>Test sandbox: write RAM to disk now and return that file.</summary>
        public static string SnapshotPath()
        {
            Save();
            return StorePath;
        }

        /// <summary>This playthrough's file, as it is on disk now (nothing is written first).</summary>
        public static string FilePath { get { return StorePath; } }

        /// <summary>Test sandbox and loading a save: forget RAM so the next read loads the file put in its place.</summary>
        public static void DropCache()
        {
            profiles = null;
            loadedFor = null;
            dirty = false;
        }

        public static string PlayerName()
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return "default";
            string n = GameManager.Instance.PlayerEntity.Name;
            return string.IsNullOrEmpty(n) ? "default" : n;
        }
    }
}
