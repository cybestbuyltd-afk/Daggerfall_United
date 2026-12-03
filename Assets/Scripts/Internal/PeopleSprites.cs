// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The repainted townspeople: pictures of the people of a town that replace the game's own.

using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Reads the repainted pictures of townspeople from StreamingAssets/NewPeople and hands them to the walking
    /// people (MobilePersonBillboard) and the standing ones (flats: children, shopkeepers).
    /// Files are named like the game's own loose textures: "archive_record-frame.png" (385_0-0.png).
    /// Reason for a folder of its own: in StreamingAssets/Textures the pictures could only be turned off by
    /// deleting them. Here one setting (Settings.NewTownspeople, add-on page "New Townspeople") chooses between
    /// the new people and the old ones (the original pictures, or DREAM's when DREAM is on).
    /// A person is sized from the game's ORIGINAL record, whatever the new picture's pixels are, so every new
    /// picture keeps the original's width:height and stands on its bottom edge (tools\npc_sprites\build_walker.py).
    /// "-oldpeople" on the command line turns the new people off for one run (test runs).
    /// </summary>
    public static class PeopleSprites
    {
        public const string FolderName = "NewPeople";

        /// <summary>
        /// Heads on one outfit: 0 is the painted body, 1-20 are further people in the same clothes.
        /// The game rolls 24 faces an outfit; the roll is folded into this count so each one lands on a head.
        /// </summary>
        public const int HeadCount = 21;

        static readonly Dictionary<int, Texture2D> pictures = new Dictionary<int, Texture2D>();
        static readonly Dictionary<string, Texture2D> faced = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> portraits = new Dictionary<string, Texture2D>();
        static HashSet<string> files;
        static int forcedOff = -1;

        // Reason: these are the same starting portrait numbers MobilePersonNPC adds a face variant to.
        // A head is that variant, so the picture in the street and the portrait in a talk are the same person.
        static readonly int[] MaleRedguardFaces = { 336, 312, 336, 312 };
        static readonly int[] FemaleRedguardFaces = { 144, 144, 120, 96 };
        static readonly int[] MaleNordFaces = { 240, 264, 168, 192 };
        static readonly int[] FemaleNordFaces = { 72, 0, 48, 0 };
        static readonly int[] MaleBretonFaces = { 192, 216, 288, 240 };
        static readonly int[] FemaleBretonFaces = { 72, 72, 24, 72 };
        static readonly int[] MaleRedguardOutfits = { 381, 382, 383, 384 };
        static readonly int[] FemaleRedguardOutfits = { 395, 396, 397, 398 };
        static readonly int[] MaleNordOutfits = { 387, 388, 389, 390 };
        static readonly int[] FemaleNordOutfits = { 392, 393, 451, 452 };
        static readonly int[] MaleBretonOutfits = { 385, 386, 391, 394 };
        static readonly int[] FemaleBretonOutfits = { 453, 454, 455, 456 };

        /// <summary>The folder the pictures are read from.</summary>
        public static string Folder
        {
            get { return Path.Combine(Application.streamingAssetsPath, FolderName); }
        }

        /// <summary>True when the player chose the new people (and the run was not started with "-oldpeople").</summary>
        public static bool Enabled
        {
            get
            {
                if (forcedOff < 0)
                    forcedOff = SceneControl.HasLaunchArg("-oldpeople") ? 1 : 0;
                return forcedOff == 0 && DaggerfallUnity.Settings.NewTownspeople;
            }
        }

        /// <summary>How many pictures are in the folder (shown on the settings page).</summary>
        public static int Count
        {
            get { return Files().Count; }
        }

        /// <summary>True when the new people are on and this picture is among them.</summary>
        public static bool Has(int archive, int record, int frame)
        {
            return Enabled && Files().Contains(Name(archive, record, frame));
        }

        /// <summary>
        /// The material and all pictures of a walking person, or null when this person has no new pictures.
        /// </summary>
        /// <param name="archive">The person's texture archive (385 = a Breton man).</param>
        /// <param name="recordFrames">How many frames each of the game's own records has.</param>
        /// <param name="imported">Receives the pictures, record by record and frame by frame.</param>
        public static Material WalkerMaterial(int archive, int[] recordFrames, ref MobileBillboardImportedTextures imported, int head)
        {
            if (recordFrames == null || !Has(archive, 0, 0))
                return null;

            string original = TextureFile.IndexToFileName(archive);
            Texture2D[][] albedo = new Texture2D[recordFrames.Length][];
            for (int record = 0; record < recordFrames.Length; record++)
            {
                albedo[record] = new Texture2D[recordFrames[record]];
                for (int frame = 0; frame < recordFrames[record]; frame++)
                {
                    // Reason: a record nobody repainted (a guard's fighting poses) keeps the game's own picture.
                    // A head that has not been painted yet keeps the outfit's first head.
                    Texture2D faced = head > 0 ? GetNamed(FaceName(archive, record, frame, head)) : null;
                    albedo[record][frame] = faced ?? Get(archive, record, frame) ?? ImageReader.GetTexture(original, record, frame, true);
                }
            }

            imported.HasImportedTextures = true;
            imported.IsEmissive = false;
            imported.Albedo = albedo;
            imported.EmissionMaps = null;

            Material material = MaterialReader.CreateBillboardMaterial();
            material.mainTexture = albedo[0][0];
            return material;
        }

        /// <summary>
        /// The material and pictures of a standing person (a flat), or null when it has no new picture.
        /// </summary>
        public static Material FlatMaterial(int archive, int record, ref BillboardSummary summary)
        {
            if (!Has(archive, record, 0))
                return null;

            List<Texture2D> frames = new List<Texture2D>();
            for (int frame = 0; Has(archive, record, frame); frame++)
            {
                Texture2D picture = Get(archive, record, frame);
                if (picture == null)
                    break;
                frames.Add(picture);
            }
            if (frames.Count == 0)
                return null;

            summary.Rect = new Rect(0, 0, 1, 1);
            summary.ImportedTextures.HasImportedTextures = true;
            summary.ImportedTextures.FrameCount = frames.Count;
            summary.ImportedTextures.IsEmissive = false;
            summary.ImportedTextures.Albedo = frames;
            summary.ImportedTextures.Emission = null;

            Material material = MaterialReader.CreateBillboardMaterial();
            material.mainTexture = frames[0];
            return material;
        }

        /// <summary>The outfit archive this person walks around in (399 for a guard).</summary>
        public static int ArchiveOf(Races race, Genders gender, int outfit, bool guard)
        {
            if (guard)
                return 399;
            int[] table = Outfits(race, gender);
            if (table == null || outfit < 0 || outfit >= table.Length)
                return 0;
            return table[outfit];
        }

        /// <summary>The first portrait number of this outfit. A head N uses this number plus N.</summary>
        public static int FaceBase(Races race, Genders gender, int outfit)
        {
            int[] table = Faces(race, gender);
            if (table == null || outfit < 0 || outfit >= table.Length)
                return 0;
            return table[outfit];
        }

        /// <summary>Which of the painted heads this face roll wears. 0 is the head painted on the body.</summary>
        public static int HeadIndex(Races race, Genders gender, int outfit, int faceRecord)
        {
            int[] table = Faces(race, gender);
            if (table == null || outfit < 0 || outfit >= table.Length)
                return 0;
            int variant = faceRecord - table[outfit];
            if (variant < 0 || variant > 23)
                return 0;
            return variant % HeadCount;
        }

        /// <summary>The dialogue portrait of one head, or null when that head has not been painted.</summary>
        public static Texture2D Portrait(int archive, int head)
        {
            if (!Enabled || archive <= 0 || head < 0)
                return null;
            string name = string.Format("{0}_{1}.png", archive, head).ToLowerInvariant();
            Texture2D picture;
            if (portraits.TryGetValue(name, out picture) && picture != null)
                return picture;
            string path = Path.Combine(Folder, "portraits", name);
            if (!File.Exists(path))
                return null;
            if (!TextureReplacement.TryImportTextureFromLooseFiles(path, true, false, true, out picture))
                return null;
            picture.name = name;
            picture.wrapMode = TextureWrapMode.Clamp;
            portraits[name] = picture;
            return picture;
        }

        static int[] Outfits(Races race, Genders gender)
        {
            switch (race)
            {
                case Races.Redguard:
                    return gender == Genders.Male ? MaleRedguardOutfits : FemaleRedguardOutfits;
                case Races.Nord:
                    return gender == Genders.Male ? MaleNordOutfits : FemaleNordOutfits;
                default:
                    return gender == Genders.Male ? MaleBretonOutfits : FemaleBretonOutfits;
            }
        }

        static int[] Faces(Races race, Genders gender)
        {
            switch (race)
            {
                case Races.Redguard:
                    return gender == Genders.Male ? MaleRedguardFaces : FemaleRedguardFaces;
                case Races.Nord:
                    return gender == Genders.Male ? MaleNordFaces : FemaleNordFaces;
                default:
                    return gender == Genders.Male ? MaleBretonFaces : FemaleBretonFaces;
            }
        }

        static string FaceName(int archive, int record, int frame, int face)
        {
            return string.Format("{0}_{1}-{2}.f{3}.png", archive, record, frame, face);
        }

        /// <summary>A head painted onto this frame, or null when that head has no file.</summary>
        static Texture2D GetNamed(string name)
        {
            name = name.ToLowerInvariant();
            if (!Files().Contains(name))
                return null;
            Texture2D picture;
            if (faced.TryGetValue(name, out picture) && picture != null)
                return picture;
            string path = Path.Combine(Folder, name);
            if (!TextureReplacement.TryImportTextureFromLooseFiles(path, true, false, true, out picture))
                return null;
            picture.name = name;
            picture.wrapMode = TextureWrapMode.Clamp;
            faced[name] = picture;
            return picture;
        }

        /// <summary>One picture, read from disk the first time it is asked for; null when there is no such file.</summary>
        static Texture2D Get(int archive, int record, int frame)
        {
            if (!Files().Contains(Name(archive, record, frame)))
                return null;

            int key = (archive << 16) | (record << 8) | frame;
            Texture2D picture;
            if (pictures.TryGetValue(key, out picture) && picture != null)
                return picture;

            // Reason: the game's own reader of loose pictures gives the format, mipmaps and filter the player
            // chose under Video, so the new people are drawn like every other replaced picture
            string path = Path.Combine(Folder, Name(archive, record, frame));
            if (!TextureReplacement.TryImportTextureFromLooseFiles(path, true, false, true, out picture))
                return null;
            picture.name = Name(archive, record, frame);
            picture.wrapMode = TextureWrapMode.Clamp;
            pictures[key] = picture;
            // One line per person or standing picture (its first frame), so a test run can tell what was shown
            if (frame == 0 && (record == 0 || archive < 300))
                Debug.LogFormat("New townspeople: showing {0} ({1}x{2})", picture.name, picture.width, picture.height);
            return picture;
        }

        /// <summary>The names of the files in the folder, read once (people are set up many times a minute).</summary>
        static HashSet<string> Files()
        {
            if (files == null)
            {
                files = new HashSet<string>();
                if (Directory.Exists(Folder))
                {
                    foreach (string path in Directory.GetFiles(Folder, "*.png"))
                        files.Add(Path.GetFileName(path).ToLowerInvariant());
                }
                Debug.LogFormat("New townspeople: {0} pictures in {1}", files.Count, Folder);
            }
            return files;
        }

        static string Name(int archive, int record, int frame)
        {
            return string.Format("{0}_{1}-{2}.png", archive, record, frame);
        }
    }
}
