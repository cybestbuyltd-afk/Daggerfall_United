// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Physical bow: squeeze the trigger with the weapon hand at the string, pull back, let go to shoot.
//                  The string follows the hand and ticks in the controller as it stretches; how far it was pulled
//                  scales the arrow's damage (VRBladeHits). Squeezing the trigger away from the string uses
//                  things as usual, so a door can be opened with the bow out.
//
//                  Daggerfall's "bow drawback" option (hold to draw, release to shoot) is switched on while the
//                  physical bow is in use and restored afterwards. If the game's settings are saved while it
//                  is on, the option is saved on too.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRBowPull : MonoBehaviour
    {
        const float nockReach = 0.15f;              // How near the string the hand must be when the trigger is squeezed
        const float maxDraw = 0.7f;
        const float tickStep = 0.1f;

        static VRBowPull instance;

        bool forcedDrawback;
        bool savedDrawback;
        int lastHeldFrame = -10;
        int lastTick;

        /// <summary>True while the physical bow is out in immersive mode.</summary>
        public static bool Active { get; private set; }

        /// <summary>True while the trigger is held after squeezing it at the string.</summary>
        public static bool Nocked { get; private set; }

        /// <summary>How far the string is pulled back, 0-1.</summary>
        public static float Pull { get; private set; }

        /// <summary>Pull of the last arrow released, 0-1.</summary>
        public static float LastShotStrength { get; private set; }

        /// <summary>
        /// Called each frame the Use binding is held with the bow out; true while the bow should stay drawn.
        /// The press only nocks the arrow if it started with the hand at the string.
        /// </summary>
        public static bool UseHeld(bool firstFrame)
        {
            if (!instance)
                return true;
            instance.lastHeldFrame = Time.frameCount;
            if (firstFrame)
            {
                Vector3 nock;
                Nocked = VRBowString.TryGetRestNock(out nock) &&
                         Vector3.Distance(VRHands.Instance.MainAnchor.position, nock) < nockReach;
                instance.lastTick = 0;
                Pull = 0f;
            }
            return Nocked;
        }

        void Awake()
        {
            instance = this;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        void OnDisable()
        {
            SetActive(false);
        }

        void LateUpdate()
        {
            SetActive(ShouldBeActive());
            if (!Nocked)
                return;

            if (!Active || lastHeldFrame < Time.frameCount)
            {
                // Released: the game fires on the next frame without the draw action
                LastShotStrength = Pull;
                Nocked = false;
                Pull = 0f;
                return;
            }

            Vector3 nock;
            if (!VRBowString.TryGetRestNock(out nock))
                return;
            Pull = Mathf.Clamp01(Vector3.Distance(VRHands.Instance.MainAnchor.position, nock) / maxDraw);
            int tick = Mathf.FloorToInt(Pull / tickStep);
            if (tick > lastTick && VRSession.Config.Haptics && VRDevices.Instance != null)
                VRBindingInput.Haptic(VRDevices.Instance.MainHand, 0.1f + 0.3f * Pull, 0.02f);
            lastTick = tick;
        }

        static bool ShouldBeActive()
        {
            if (!VRSession.Config.PhysicalBow || VRClassicMode.Active || !VRHands.Instance)
                return false;
            VRWeaponModels models = VRWeaponModels.Instance;
            return models && models.OffVisible && models.OffSpec.Model == VRWeaponMeshes.Model.Bow;
        }

        void SetActive(bool active)
        {
            Active = active;
            if (!active)
                Nocked = false;
            if (DaggerfallUnity.Settings == null || active == forcedDrawback)
                return;

            // Reason: hold-to-draw is what makes letting go of the string fire; the player's choice comes back after
            if (active)
            {
                savedDrawback = DaggerfallUnity.Settings.BowDrawback;
                DaggerfallUnity.Settings.BowDrawback = true;
            }
            else
            {
                DaggerfallUnity.Settings.BowDrawback = savedDrawback;
            }
            forcedDrawback = active;
        }
    }
}
