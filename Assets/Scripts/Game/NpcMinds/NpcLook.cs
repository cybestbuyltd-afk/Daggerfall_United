// NPC Minds - one body for life (Request M). A person's look is chosen once and never replaced:
//  - someone the game drew as a standing picture (a flat: shopkeeper, resident, child) is that picture everywhere;
//  - someone met as a walker keeps the race, outfit and face of that walker;
//  - a child born in town gets one of Daggerfall's own child pictures at birth, and on the day they come of age
//    one grown walking body - the only time a look ever changes.
// Every writer of the look fields goes through here, and nothing here overwrites a value that is already set.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcLook
    {
        const int Outfits = 4;
        // Daggerfall's own pictures of children (TEXTURE.182/184/181, named in FLATS.CFG), as archive, record pairs:
        // little boy, well-dressed boy, page boy, ragged young boy, blue-cloaked boy; the game has one little girl.
        static readonly int[] Boys = { 182, 43, 182, 4, 182, 42, 184, 15, 181, 3 };
        static readonly int[] Girls = { 182, 38 };

        public static bool HasFlat(NpcProfile p)
        {
            return p != null && p.FlatArchive >= 0 && p.FlatRecord >= 0;
        }

        /// <summary>The same number for the same person in every run (string.GetHashCode is not promised to be).</summary>
        static int Hash(NpcProfile p)
        {
            uint h = 2166136261;
            foreach (char c in p.Key ?? "")
                h = (h ^ c) * 16777619;
            return (int)(h & 0x7fffffff);
        }

        /// <summary>The layout number of the picture body that stands for this person (the game asks every flat for one).</summary>
        public static int FlatHash(NpcProfile p)
        {
            return Hash(p) | 0x40000000;
        }

        /// <summary>Gives the person the look of their stage of life if they have none yet. Never changes one.</summary>
        public static void Ensure(NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Key))
                return;
            if (NpcLifeStage.IsChild(p))
            {
                // Reason: a child the game drew in a house has that picture (Note takes it when the house is seen);
                // only a child born in town is given one from the game's child pictures.
                if (HasFlat(p))
                    return;
                if (!p.Key.Contains("|born|"))
                {
                    FromLayout(p);
                    return;
                }
                int[] pictures = p.Gender == "Female" ? Girls : Boys;
                int i = Hash(p) % (pictures.Length / 2);
                p.FlatArchive = pictures[i * 2];
                p.FlatRecord = pictures[i * 2 + 1];
                NpcProfileStore.MarkDirty();
                return;
            }
            if (HasFlat(p) || FromLayout(p))
                return;
            bool changed = false;
            // Reason: a street person's key carries the face and outfit they were first seen with.
            string[] parts = p.Key.Split('|');
            int face, outfit;
            bool street = parts.Length == 7 && parts[2] == "street" && int.TryParse(parts[4], out face) & int.TryParse(parts[5], out outfit);
            if (p.Outfit < 0)
            {
                p.Outfit = street ? int.Parse(parts[5]) : Hash(p) % Outfits;
                changed = true;
            }
            if (p.FaceRecord < 0 && street && int.Parse(parts[5]) == p.Outfit)
            {
                p.FaceRecord = int.Parse(parts[4]);
                changed = true;
            }
            if (string.IsNullOrEmpty(p.LookRace))
            {
                p.LookRace = p.Race == "Redguard" || p.Race == "Nord" ? p.Race : "Breton";
                changed = true;
            }
            if (changed)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>
        /// A person the game placed in a building is the picture the game draws them with there, seen yet or not.
        /// Reason: given a walking look first, they became another body the day the player walked into their house.
        /// A grown person is never given the picture of the child they were.
        /// </summary>
        static bool FromLayout(NpcProfile p)
        {
            int archive, record;
            if (!NpcLookLayout.Find(p, out archive, out record))
                return false;
            if (DaggerfallWorkshop.Utility.TextureReader.IsChildNPCTexture(archive, record) != NpcLifeStage.IsChild(p))
                return false;
            p.FlatArchive = archive;
            p.FlatRecord = record;
            // a walking look an older build made up for them is not theirs
            p.Outfit = -1;
            p.FaceRecord = -1;
            p.LookRace = "";
            NpcProfileStore.MarkDirty();
            return true;
        }

        /// <summary>
        /// May a body be put up for this person now? Never for a baby (the game has no picture of one), and never for a
        /// child whose picture is not known yet - a child is not drawn as a grown walking sprite.
        /// </summary>
        public static bool CanShow(NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsBaby(p))
                return false;
            Ensure(p);
            return !NpcLifeStage.IsChild(p) || HasFlat(p);
        }

        /// <summary>A walker is seen to be this person: what is not yet known of their look is taken from it.</summary>
        public static void Seen(NpcProfile p, MobilePersonNPC walker)
        {
            if (p == null || walker == null || HasFlat(p) || NpcLifeStage.IsChild(p))
                return;
            if (p.Outfit < 0)
                p.Outfit = walker.PersonOutfitVariant;
            if (p.FaceRecord < 0 && p.Outfit == walker.PersonOutfitVariant)
                p.FaceRecord = walker.PersonFaceRecordId;
            if (string.IsNullOrEmpty(p.LookRace))
                p.LookRace = walker.DisplayRace.ToString();
        }

        /// <summary>The game's own standing picture of this person is seen: it is theirs for good.</summary>
        public static bool Note(NpcProfile p, StaticNPC npc)
        {
            if (p == null || npc == null || HasFlat(p) || NpcBody.IsFlatBody(npc))
                return false;
            // Reason: a child's picture is not the picture of the grown person who once was that child.
            if (npc.IsChildNPC && !NpcLifeStage.IsChild(p))
                return false;
            int archive = npc.Data.billboardArchiveIndex, record = npc.Data.billboardRecordIndex;
            Billboard b = npc.GetComponent<Billboard>();
            if (b != null && b.Summary.Archive > 0)
            {
                archive = b.Summary.Archive;
                record = b.Summary.Record;
            }
            if (archive <= 0)
                return false;
            p.FlatArchive = archive;
            p.FlatRecord = record;
            return true;
        }

        /// <summary>The day a child comes of age: the child's picture is outgrown and one grown body is theirs from now on.</summary>
        public static void GrowUp(NpcProfile p)
        {
            if (p == null)
                return;
            p.FlatArchive = -1;
            p.FlatRecord = -1;
            p.Outfit = Hash(p) % Outfits;
            p.FaceRecord = -1;
            p.LookRace = "";
            Ensure(p);
        }

        /// <summary>The look in words, for the checks and the log.</summary>
        public static string Sig(NpcProfile p)
        {
            if (p == null)
                return "";
            return HasFlat(p) ? "picture " + p.FlatArchive + "_" + p.FlatRecord
                              : "walker " + p.LookRace + "/" + p.Gender + "/outfit " + p.Outfit + "/face " + p.FaceRecord;
        }

        /// <summary>What part of a look differs between two moments, or "" - a value still unset may become set, a set
        /// value may never change.</summary>
        public static string Differs(int[] before, string raceBefore, NpcProfile now)
        {
            int[] after = { now.FlatArchive, now.FlatRecord, now.Outfit, now.FaceRecord };
            string[] names = { "picture archive", "picture record", "outfit", "face" };
            for (int i = 0; i < 4; i++)
                if (before[i] >= 0 && before[i] != after[i])
                    return names[i] + " " + before[i] + " -> " + after[i];
            if (!string.IsNullOrEmpty(raceBefore) && raceBefore != now.LookRace)
                return "sprite race " + raceBefore + " -> " + now.LookRace;
            // a picture given to someone who already walked as a sprite would be a new body too
            if (before[0] < 0 && after[0] >= 0 && before[2] >= 0 && !NpcLifeStage.IsChild(now))
                return "walker became picture " + after[0] + "_" + after[1];
            return "";
        }

        public static int[] Fields(NpcProfile p)
        {
            return new[] { p.FlatArchive, p.FlatRecord, p.Outfit, p.FaceRecord };
        }
    }
}
