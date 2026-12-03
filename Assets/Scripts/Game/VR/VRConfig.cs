// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           User-editable VR settings stored as JSON next to Daggerfall Unity's settings.ini.
//

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    /// <summary>
    /// VR mod settings. Edit DaggerfallVR.json in the Daggerfall Unity persistent data folder.
    /// Command line: "-vr" forces VR on, "-novr" forces VR off for that launch.
    /// </summary>
    [Serializable]
    public class VRConfig
    {
        public const string FileName = "DaggerfallVR.json";

        const int currentVersion = 9;

        // FaceButtonLayout values
        public const int FaceButtonsAuto = 0;
        public const int FaceButtonsAsReported = 1;
        public const int FaceButtonsSwapped = 2;

        // HudPlacement values
        public const int HudInView = 0;
        public const int HudOnWrists = 1;

        // Locomotion values
        public const int LocomotionStick = 0;
        public const int LocomotionTeleport = 1;
        public const int LocomotionArmSwing = 2;

        // Settings file format; older files get new defaults for values the user never changed
        public int ConfigVersion = currentVersion;

        // Master switch: when false the game runs normally on the monitor.
        public bool Enabled = true;
        // Legacy XR SDK name to load. "OpenVR" covers SteamVR (Index, Vive, Quest via Link/Air Link, WMR).
        public string Device = "OpenVR";

        // Controls
        public bool LeftHanded = false;
        public bool ControllerRelativeMovement = false;
        public float StickDeadzone = 0.2f;
        public float MoveAxisSnapAngle = 25f;        // Stick within this many degrees of an axis moves exactly along it (0 = off)
        public float PointerPitchOffset = 0f;       // Degrees added to controller pitch for laser and weapons
        public bool ShowWorldLaser = false;          // Laser beam during gameplay (always shown in menus)
        public bool VirtualKeyboard = true;          // On-screen keyboard below the menu whenever a text box is active
        // 0 = auto (A/B swapped on SteamVR, where Unity reports them reversed), 1 = as reported, 2 = swapped.
        // Change this if A and B (or X and Y) do each other's actions.
        public int FaceButtonLayout = FaceButtonsAuto;

        // Button bindings, edited in game from the pause menu's "VR Controls" button.
        // Action names: any Daggerfall input action (e.g. Jump, Inventory, Escape) or a VR action
        // (Use, ToggleRun, Recenter, ToggleClassicMode, VRControls). Empty Hold = Tap fires while held.
        public List<VRBinding> Bindings = new List<VRBinding>();

        // Turning
        public bool SnapTurn = true;
        public float SnapTurnAngle = 45f;
        public float SmoothTurnSpeed = 120f;         // Degrees per second

        // Comfort
        public bool Vignette = true;
        public float VignetteStrength = 0.75f;
        public bool DisableHeadBob = true;
        public float MaxHeadOffset = 0.4f;           // Max real-world lean from recentred position (metres)

        // Melee
        public float SwingSpeedThreshold = 1.25f;     // Controller speed (m/s) that triggers an attack
        public float SwingCooldown = 0.22f;
        public bool Haptics = true;

        // Floating UI
        public float MenuDistance = 1.4f;
        public float MenuWidth = 1.6f;
        public float HudDistance = 1.8f;
        public float HudWidth = 2.0f;
        public bool HudHeadLocked = true;            // HUD moves rigidly with the head; false = lazily follows
        public float HudFollowSpeed = 2.5f;          // Only used when HudHeadLocked is false
        public float HudOpacity = 0.9f;
        public bool FlipPanelY = false;              // Set true if menus appear upside-down on your GPU

        // VR stats HUD: compass at the top centre, health / magicka / fatigue bars at the bottom centre
        public bool StatsHud = true;                 // false = Daggerfall's original corner widgets
        public bool HudAutoFade = true;              // Dim the bars while everything is full and steady
        public int HudPlacement = HudOnWrists;       // 0 = fixed in view, 1 = bars on the left bracer, compass on the right wrist
        public float StatsHudDistance = 2.0f;
        public float StatsHudScale = 0.85f;
        public float CompassElevation = 22f;         // Degrees above the centre of view
        public float StatsElevation = -16f;          // Degrees below the centre of view

        // Classic mode: flat-game controls and 2D weapon sprites, only the view is VR.
        // Toggle in game by holding both thumbsticks down for 1.5 s, or in VR Settings (Play style).
        public bool ClassicMode = false;
        public bool ClassicSmoothTurn = true;        // Classic mode turns smoothly like a mouse instead of snapping
        public float ClassicScreenFill = 0.7f;       // Share of the headset's view the classic screen fills (0 = fixed HudWidth)
        public bool ClassicHeadLocked = true;        // Classic screen (weapon, hands, bars, compass) moves rigidly with the head; false = lazily follows

        // Visuals
        public float RenderScale = 1.0f;             // Headset resolution multiplier (lower for weaker GPUs)
        public float Brightness = 1.75f;             // Ambient light multiplier for dark places (1 = flat game)
        public bool AmbientOcclusion = false;        // Screen-space AO renders as a grey haze in the headset; off while in VR
        public float SpriteThickness = 0.04f;        // Metres of depth given to enemies, NPCs and items (0 = paper-flat)
        public bool SkyDistantLand = true;           // The VR sky draws distant hills, mountains and woods on the horizon
        public bool StaticScenery = true;            // Trees, bushes and rocks stand still as two crossed pictures instead of turning to face you
        public bool ShowWeaponModels = true;
        public bool PixelWeapons = false;            // True: held weapons are the inventory pictures made solid. False: the solid shapes that meet each other and the world.
        public bool RetroShading = true;             // Hands, weapons and body get pixel grain, stepped light and a reduced palette
        public float WeaponPitchOffset = 0f;         // Hand and weapon tilt in degrees
        public float HandOffsetUp = 0f;              // Hand and weapon position relative to the controller (metres)
        public float HandOffsetForward = 0f;
        public bool WeaponCollision = true;          // Weapons and hands stop at walls, doors and furniture instead of passing through
        public bool SolidCreatures = true;           // Hands and weapons also stop at creatures and people (hits still land)
        public bool BodyCollision = true;            // The player can't walk through trees, lamps, barrels and other flat sprites
        public bool ShowBody = true;                 // Full body (torso, arms, legs) dressed in equipped armour
        public float BodyScale = 1.0f;               // Body size multiplier if your real height differs a lot

        // Combat and magic
        public bool CastFromOffHand = true;          // Ready spells fly from the off hand and aim where it points
        public bool SpellHandEffects = true;         // Readied spell glows in the casting hand (fire, frost, shock...)
        public bool SpellLight = true;               // The readied spell lights its surroundings
        public bool MagicWeaponGlow = true;          // Enchanted weapons and artifacts glow in their element's colour
        public bool TwoHandedGrip = true;            // Bring the off hand to a two-handed weapon to hold it with both
        public bool SwingTrails = true;              // Faint trail behind a swinging weapon
        public bool ShieldBlock = true;              // A shield held up between you and an attacker blocks the hit
        public bool ShowSheathedWeapon = true;       // Sheathed weapon hangs on the hip or back
        public bool EnemyHealthBars = true;          // Health bars over enemies in the world (flat HUD bars aren't shown in VR)
        public bool BladeHits = true;                // Melee hits land where the 3D weapon swept, not where you look
        public bool SwingStrength = true;            // Hard swings deal full damage, slow taps about half
        public bool WeaponParry = true;              // A weapon held across an incoming blow halves its damage

        // Physical interaction
        public bool BodyHolsters = true;             // Grip at the hip or back to draw the weapon, grip there again to sheathe
        public bool WeaponHolsters = true;           // Three holsters (both hips, back) each keep a weapon to swap with the one in hand
        public bool InventoryBag = true;             // Off-hand grip over the shoulder pulls out a bag to take items from by hand
        public bool HandInteraction = true;          // Grip doors, loot, levers and people by touching them; push doors with an open hand
        public bool PhysicalBow = true;              // Grab the string with the trigger and pull back; draw length sets arrow power
        public bool HandClimbing = true;             // Grip a wall to climb it, let go to drop

        // Magic signs: draw a shape in the air with an empty hand while holding its grip to ready a spell in that hand.
        // Values are spellbook spell names; empty readies the last spell cast.
        public bool SpellGestures = true;
        public string GestureCircle = "";
        public string GestureTriangle = "";
        public string GestureSquare = "";
        public string GestureZigzag = "";
        public string GestureSwipeUp = "";
        public bool TouchSpellsOnContact = true;     // A touch spell goes off when the hand holding it touches a target
        public bool ThrowSpells = true;              // Throwing motion with a spell hand releases it in the throw direction

        // Wrist menu (look at the inside of the off-hand wrist) and hand-held 3D dungeon map
        public bool WristMenu = true;

        // World
        public bool Horse3D = true;                  // 3D horse head, neck and reins while riding instead of the 2D sprite
        public bool HandSounds = true;               // Weapon draw and swing sounds come from the weapon hand

        // Locomotion: 0 = thumbstick, 1 = teleport (push the stick forward to aim), 2 = arm swing (hold both grips)
        public int Locomotion = LocomotionStick;
        public bool Roomscale = true;                // Walking around the real room moves the player; walls stop the body
        public bool HeadInWallFade = true;           // View fades to black while the head is inside a wall
        public bool DynamicResolution = true;        // Lowers render resolution when the GPU can't keep up
        public float MinDynamicResolution = 0.7f;    // Share of Render resolution it may go down to (never kept above 100%)

        // Picture sharpness (VRPictureQuality). Msaa: 0, 2, 4 or 8 samples (smooths shimmering edges).
        // TextureFilter: -1 = the game's own setting, 0 = pixelated, 1 = smooth (sharp at a distance and at angles).
        // DistanceSharpness: 0-1.5, picks more detailed texture levels far away (higher can shimmer).
        public int Msaa = 4;
        public int TextureFilter = 1;
        public float DistanceSharpness = 0f;

        public static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, FileName); }
        }

        /// <summary>
        /// Loads config from disk, writing defaults on first run so the user has a file to edit.
        /// </summary>
        public static VRConfig Load()
        {
            VRConfig config = new VRConfig();
            try
            {
                if (File.Exists(FilePath))
                {
                    // Reason: files written before versioning have no ConfigVersion and must read as version 0
                    config.ConfigVersion = 0;
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), config);
                    config.Upgrade();
                }
                VRBindings.EnsureComplete(config);
                // Reason: rewrite so fields added in newer versions appear in the user's file
                config.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarningFormat("DaggerfallVR: could not read {0}: {1}", FilePath, ex.Message);
            }

            VRBindings.EnsureComplete(config);
            ApplyCommandLine(config);
            return config;
        }

        // Reason: -vrmode / -vr / -novr on the command line decide this run only. The player's own choice is kept
        // apart while such a switch is in force, so a shortcut that forces VR on or off never rewrites it (a
        // monitor test run used to save "off", and a VR shortcut made the settings box read "on" whatever was chosen).
        [NonSerialized] bool enabledForced;
        [NonSerialized] bool enabledChoice;

        /// <summary>True when a command line switch decided <see cref="Enabled"/> for this run.</summary>
        public bool EnabledForcedByLaunch { get { return enabledForced; } }

        /// <summary>The saved on/off choice, as shown in settings; <see cref="Enabled"/> is what this run uses.</summary>
        public bool EnabledChoice
        {
            get { return enabledForced ? enabledChoice : Enabled; }
            set
            {
                if (enabledForced)
                    enabledChoice = value;
                else
                    Enabled = value;
            }
        }

        void ForceEnabled(bool value)
        {
            if (!enabledForced)
            {
                enabledChoice = Enabled;
                enabledForced = true;
            }
            Enabled = value;
        }

        public void Save()
        {
            bool live = Enabled;
            try
            {
                // The file holds the player's choice, not what the command line forced for this run
                Enabled = EnabledChoice;
                File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarningFormat("DaggerfallVR: could not write {0}: {1}", FilePath, ex.Message);
            }
            finally
            {
                Enabled = live;
            }
        }

        /// <summary>Moves values still at an old default to the new default.</summary>
        void Upgrade()
        {
            if (ConfigVersion < 2)
            {
                // Version 2: the stats HUD sat too close and low
                StatsHudDistance = Replace(StatsHudDistance, 1.5f, 2.0f);
                StatsHudScale = Replace(StatsHudScale, 1.0f, 0.85f);
                CompassElevation = Replace(CompassElevation, 16f, 22f);
                StatsElevation = Replace(StatsElevation, -20f, -16f);
            }
            if (ConfigVersion < 3)
            {
                // Version 3: the classic screen fills the whole view, like the flat game fills a monitor
                ClassicScreenFill = Replace(ClassicScreenFill, 0.9f, 1.0f);
            }
            if (ConfigVersion < 4)
            {
                // Version 4: at full view the corner bars and compass sat at the edge of sight; 70% keeps them readable
                if (ClassicScreenFill >= 0.95f)
                    ClassicScreenFill = 0.7f;
            }
            if (ConfigVersion < 5 && Bindings != null)
            {
                // Version 5: holding the off-hand grip readies the shield or second weapon, like the main grip
                Bindings.RemoveAll(b => b == null);
                VRBinding offGrip = VRBindings.Find(this, VRBindings.Key(false, VRButton.Grip));
                if (offGrip != null && string.IsNullOrEmpty(offGrip.Hold))
                    offGrip.Hold = VRBindings.ReadyOffHand;
            }
            if (ConfigVersion < 6)
            {
                // Version 6: the stats bars sit on the left bracer by default, like an RPG wrist display
                HudPlacement = HudOnWrists;
            }
            if (ConfigVersion < 7 && TextureFilter == -1)
            {
                // Version 7: pixelated textures don't blend between detail levels, which shows in the headset as
                // lines crawling across floors and walls when turning; smooth textures are the VR default
                TextureFilter = 1;
            }
            if (ConfigVersion < 8)
            {
                // Version 8: lowest dynamic resolution of 100% used to disable scaling entirely (and the old
                // scaler never ran under deferred rendering). 70% matches the new default and lets a high
                // Render resolution shed far enough to hold the headset's refresh rate
                if (Mathf.Approximately(MinDynamicResolution, 1f))
                    MinDynamicResolution = 0.7f;
            }
            if (ConfigVersion < 9)
            {
                // Version 9: the picture weapons are put away. The solid swords, shields and the rest are back,
                // and they stop on each other and on the world again.
                PixelWeapons = false;
                WeaponCollision = true;
            }
            ConfigVersion = currentVersion;
        }

        static float Replace(float value, float oldDefault, float newDefault)
        {
            return Mathf.Approximately(value, oldDefault) ? newDefault : value;
        }

        static void ApplyCommandLine(VRConfig config)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-novr", StringComparison.OrdinalIgnoreCase))
                    config.ForceEnabled(false);
                else if (string.Equals(args[i], "-vr", StringComparison.OrdinalIgnoreCase))
                    config.ForceEnabled(true);
                else if (string.Equals(args[i], "-vrmode", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    // Reason: flat launches pass -vrmode None and must not load the headset
                    if (string.Equals(args[i + 1], "None", StringComparison.OrdinalIgnoreCase))
                        config.ForceEnabled(false);
                    else if (string.Equals(args[i + 1], "openvr", StringComparison.OrdinalIgnoreCase))
                        config.ForceEnabled(true);
                }
            }
        }
    }
}
