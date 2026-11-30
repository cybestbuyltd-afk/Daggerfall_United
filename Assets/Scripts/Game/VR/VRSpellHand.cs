// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Immersive spellcasting: each readied spell burns in the hand holding it as a glowing orb of its
//                  element (see VRSpellOrb), and flares when it is released. Spells fly from that hand and aim where
//                  it points, or along a throw or toward a touched target (VRSpellContact).
//                  Spells readied by the game (spellbook, recast) go to the off hand when CastFromOffHand is on;
//                  spell signs (VRSpellGestures) put a spell in whichever hand drew them (VRHandSpells).
//

using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRSpellHand : MonoBehaviour
    {
        const float palmOffset = 0.05f;             // Orb floats this far off the palm
        const float aimGraceTime = 0.4f;            // Aim stays on the hand briefly after the cast, for late missiles

        static float lastSpellTime = -10f;

        VRSpellOrb mainOrb;
        VRSpellOrb offOrb;
        EntityEffectManager subscribedManager;

        /// <summary>True while a spell is readied or its cast is playing.</summary>
        public static bool SpellActive
        {
            get
            {
                if (!GameManager.HasInstance)
                    return false;
                GameManager gm = GameManager.Instance;
                return (gm.PlayerEffectManager && gm.PlayerEffectManager.HasReadySpell) ||
                       (gm.PlayerSpellCasting && gm.PlayerSpellCasting.IsPlayingAnim);
            }
        }

        /// <summary>The readied spell (or the cast playing) belongs to the off hand in immersive mode.</summary>
        public static bool AimsFromOffHand
        {
            get
            {
                VRHands hands = VRHands.Instance;
                return !VRClassicMode.Active && hands && hands.OffValid && !VRHandSpells.CastingHandIsMain;
            }
        }

        /// <summary>The off hand's cast button releases its spell instead of opening the spellbook.</summary>
        public static bool ReleasesFromHand
        {
            get
            {
                VRHands hands = VRHands.Instance;
                if (VRClassicMode.Active || !hands || !hands.OffValid)
                    return false;
                return VRHandSpells.HasSpell(false);
            }
        }

        /// <summary>Spell aim from the casting hand, a throw or a touch; null when spells aim from the weapon hand's laser.</summary>
        public static Ray? AimRay()
        {
            Ray contact;
            if (VRSpellContact.TryGetAim(out contact))
                return contact;
            if (!AimsFromOffHand)
                return null;
            if (SpellActive)
                lastSpellTime = Time.time;
            else if (Time.time - lastSpellTime > aimGraceTime)
                return null;
            return VRHands.Instance.OffPointer;
        }

        void Awake()
        {
            mainOrb = new VRSpellOrb("VR Spell Main Hand", transform);
            offOrb = new VRSpellOrb("VR Spell Off Hand", transform);
        }

        void OnEnable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed += Place;
        }

        void Start()
        {
            // Reason: VRWeaponModels may be added after this component's OnEnable ran
            if (VRWeaponModels.Instance)
            {
                VRWeaponModels.Instance.HandsPosed -= Place;
                VRWeaponModels.Instance.HandsPosed += Place;
            }
        }

        void OnDisable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed -= Place;
            Subscribe(null);
            mainOrb.Hide();
            offOrb.Hide();
        }

        void LateUpdate()
        {
            GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
            Subscribe(gm ? gm.PlayerEffectManager : null);
            if (SpellActive)
                lastSpellTime = Time.time;

            VRConfig config = VRSession.Config;
            bool show = config.SpellHandEffects && !VRClassicMode.Active && !VRUIPanel.IsMenuMode && gm && gm.PlayerObject;
            UpdateOrb(mainOrb, true, show, config.SpellLight);
            UpdateOrb(offOrb, false, show, config.SpellLight);
            Place();
        }

        static void UpdateOrb(VRSpellOrb orb, bool main, bool show, bool light)
        {
            EntityEffectBundle spell = show ? VRHandSpells.SpellIn(main) : null;
            orb.SetState(show, spell != null, spell != null ? spell.Settings.ElementType : ElementTypes.None, light);
        }

        /// <summary>Moves each orb to its palm; runs again after each pose so it never lags the hand.</summary>
        void Place()
        {
            if (!VRCameraRig.Instance || !VRCameraRig.Instance.Camera || !VRHands.Instance)
                return;
            Quaternion facing = VRCameraRig.Instance.Camera.transform.rotation;
            PlaceOrb(mainOrb, true, facing);
            PlaceOrb(offOrb, false, facing);
        }

        static void PlaceOrb(VRSpellOrb orb, bool mainHand, Quaternion facing)
        {
            if (!orb.Visible)
                return;
            Vector3 palm, normal;
            VRWeaponModels models = VRWeaponModels.Instance;
            if (!models || !models.TryGetPalm(mainHand, out palm, out normal))
            {
                Ray pointer = VRHands.Instance.Pointer(mainHand);
                palm = pointer.origin;
                normal = pointer.direction;
            }
            orb.Place(palm + normal * palmOffset, facing);
        }

        void Subscribe(EntityEffectManager manager)
        {
            if (manager == subscribedManager)
                return;
            if (subscribedManager)
                subscribedManager.OnCastReadySpell -= OnCastReadySpell;
            subscribedManager = manager;
            if (subscribedManager)
                subscribedManager.OnCastReadySpell += OnCastReadySpell;
        }

        void OnCastReadySpell(EntityEffectBundle spell)
        {
            bool main = VRHandSpells.CastingHandIsMain;
            ElementTypes element = spell != null ? spell.Settings.ElementType : ElementTypes.None;
            (main ? mainOrb : offOrb).Flare(element);
            VRDevices devices = VRDevices.Instance;
            if (devices != null)
                VRBindingInput.Haptic(main ? devices.MainHand : devices.OffHand, 0.55f, 0.12f);
        }
    }
}
