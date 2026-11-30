// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Classic mode plays exactly like the flat game, only viewed in the headset:
//                  2D weapon sprite and spellcasting hands on the HUD, button attacks with Daggerfall's own
//                  swing animations, and activation/aiming from the centre of view (crosshair).
//                  Immersive mode (default) uses 3D hand-held weapons, swing gestures and the laser.
//

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRClassicMode
    {
        /// <summary>True while classic (flat-style) controls are in use.</summary>
        public static bool Active
        {
            get { return VRSession.IsActive && VRSession.Config.ClassicMode; }
        }

        /// <summary>Switches between classic and immersive controls and remembers the choice.</summary>
        public static void Toggle(string cause)
        {
            VRConfig config = VRSession.Config;
            config.ClassicMode = !config.ClassicMode;
            config.Save();
            Apply();
            ReadyWeapon();

            // Reason: the two styles look very different (classic fixes the game screen to the head), so the log
            // must show when and why the style changed
            UnityEngine.Debug.LogFormat("DaggerfallVR: play style is now {0} ({1})", Describe(), cause);
            if (DaggerfallUI.HasInstance)
                DaggerfallUI.AddHUDText(config.ClassicMode
                    ? "Classic Daggerfall style: the game screen stays in front of your face. Hold both thumbsticks down to go back."
                    : "Immersive VR style: 3D weapons, swing to attack.", 6f);
        }

        /// <summary>The current play style in words, for the log.</summary>
        public static string Describe()
        {
            return VRSession.Config.ClassicMode ? "Classic Daggerfall (game screen and 2D weapon fixed to the head)" : "Immersive VR";
        }

        /// <summary>Pushes the current mode to the base game's overlay redirection.</summary>
        public static void Apply()
        {
            // Reason: VRClassicSprites copies the recorded weapon and hand frames onto quads and VRGuiCaptureBegin
            // captures all classic OnGUI drawing (including mods), so per-script redirection is no longer used
            ScreenOverlayTarget.RedirectWeapons = false;
        }

        /// <summary>
        /// Draws the weapon in classic mode. Daggerfall shows no hands or weapon while sheathed, and immersive mode
        /// shows 3D fists even then, so players switching over would otherwise see an empty screen.
        /// Hold the weapon-hand grip (Ready Weapon) to sheathe it again.
        /// </summary>
        public static void ReadyWeapon()
        {
            if (!Active || !GameManager.HasInstance)
                return;
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            if (!weapons)
                return;
            if (weapons.Sheathed)
                weapons.ToggleSheath();
            UnityEngine.Debug.LogFormat("DaggerfallVR: classic weapon {0}, sheathed {1}, shown {2}, overlay {3}",
                weapons.ScreenWeapon ? weapons.ScreenWeapon.WeaponType.ToString() : "none", weapons.Sheathed,
                weapons.ScreenWeapon && weapons.ScreenWeapon.ShowWeapon, ScreenOverlayTarget.Target ? "ready" : "missing");
        }
    }
}
