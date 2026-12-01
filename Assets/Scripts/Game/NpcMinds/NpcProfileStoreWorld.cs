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
            bool wasBetween = betweenWorlds;
            betweenWorlds = false;
            if (id == (WorldId ?? ""))
                return;
            // Reason: only what memory really holds for the world being left is written, and only if it changed.
            // Saving always wrote an empty file under whatever name the player had at that moment - "Nameless"
            // before a game runs and while one loads (hundreds of "Nameless-*.json" files), or the bare character
            // name between a load's start and its end.
            if (!wasBetween)
            {
                if (profiles != null && dirty && loadedFor == StoreName())
                    Save();
                NpcWorldStore.SaveIfDirty(true);
            }
            WorldId = id;
        }

        static bool betweenWorlds;

        /// <summary>
        /// A save is being loaded: the world being left is written, and until the save names its own world nothing
        /// that happens is kept. Reason: the game fires arrivals and the like while it loads; they belong to no world.
        /// </summary>
        public static void LeaveForLoad()
        {
            SetWorld("");
            betweenWorlds = true;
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
