// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Laser from the main hand. Points at UI while a menu is open, and in the world
//                  provides the activation ray (doors, NPCs, loot) and the aim ray for spells and arrows.
//                  Readied spells aim from the casting hand (VRSpellHand) and arrows along the drawn arrow (VRBowString).
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-140)]
    public class VRLaserPointer : MonoBehaviour
    {
        const float worldLength = 4f;
        const float menuMissLength = 2f;
        const float width = 0.004f;
        const float dotSize = 0.025f;

        static readonly Color menuColor = new Color(1f, 0.85f, 0.35f, 0.9f);
        static readonly Color worldColor = new Color(0.75f, 0.85f, 1f, 0.35f);
        static readonly Color targetColor = new Color(0.5f, 1f, 0.5f, 0.8f);

        LineRenderer line;
        Material lineMaterial;
        Transform dot;
        Material dotMaterial;
        int raycastMask;

        void Awake()
        {
            lineMaterial = VRMaterials.CreateOverlay(Color.white, null, 1);
            line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = width;
            line.endWidth = width * 0.5f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            dotMaterial = VRMaterials.CreateOverlay(Color.white, VRMaterials.CreateRadialTexture(32, 0.4f, 1f, true), 1);
            dot = VRMaterials.CreateQuad("VR Laser Dot", transform, dotMaterial).transform;
            dot.localScale = Vector3.one * dotSize;

            raycastMask = ~(1 << LayerMask.NameToLayer("Player"));
        }

        void OnEnable()
        {
            PlayerAimOverride.ActivationRay = GetAimRay;
            PlayerAimOverride.SpellRay = GetSpellRay;
        }

        void OnDisable()
        {
            if (PlayerAimOverride.ActivationRay == (System.Func<Ray?>)GetAimRay)
                PlayerAimOverride.ActivationRay = null;
            if (PlayerAimOverride.SpellRay == (System.Func<Ray?>)GetSpellRay)
                PlayerAimOverride.SpellRay = null;
            if (line)
                line.enabled = false;
        }

        /// <summary>
        /// Missile aim: along the drawn arrow for bows, from the casting hand for spells, otherwise the main laser.
        /// </summary>
        Ray? GetSpellRay()
        {
            if (VRClassicMode.Active)
                return null;
            Ray arrow;
            if (VRBowString.TryGetArrowRay(out arrow))
                return arrow;
            Ray? spell = VRSpellHand.AimRay();
            Ray? hand = spell.HasValue ? spell : GetAimRay();
            return hand.HasValue ? FromBody(hand.Value) : hand;
        }

        /// <summary>
        /// Moves the ray's origin back along its direction to level with the head, keeping the direction.
        /// Reason: Daggerfall spawns spells DaggerfallMissile.ArmLength ahead of the aim origin and finds touch
        /// targets with a sphere cast from it, both tuned for an origin at the eyes. From the hand, missiles
        /// appeared up to 1.4 m ahead and could start past an enemy in melee range, and a touch cast starting
        /// inside the enemy it touched ignored it.
        /// </summary>
        static Ray FromBody(Ray hand)
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return hand;
            float pullBack = Mathf.Clamp(Vector3.Dot(hand.origin - rig.Camera.transform.position, hand.direction), 0f, DaggerfallMissile.ArmLength);
            return new Ray(hand.origin - hand.direction * pullBack, hand.direction);
        }

        /// <summary>
        /// Points the next activation at an object the hand touched (VRHandGrab), whatever the laser points at.
        /// </summary>
        // Reason: Daggerfall activates on the frame the activate action ends, a frame or two after it was queued
        public static void ForceActivation(Ray ray)
        {
            forcedRay = ray;
            forcedUntil = Time.unscaledTime + forcedRayTime;
        }

        static Ray forcedRay;
        static float forcedUntil = -10f;
        const float forcedRayTime = 0.25f;

        Ray? GetAimRay()
        {
            if (Time.unscaledTime < forcedUntil)
                return forcedRay;
            // Null falls back to Daggerfall's own centre-of-view ray, which classic mode uses like the flat game
            VRHands hands = VRHands.Instance;
            if (!hands || !hands.MainValid || VRClassicMode.Active)
                return null;
            return hands.MainPointer;
        }

        void LateUpdate()
        {
            VRHands hands = VRHands.Instance;
            bool menuMode = VRUIPanel.IsMenuMode;
            bool show = hands && hands.MainValid && VRCameraRig.Instance && VRCameraRig.Instance.Camera && (menuMode || !VRClassicMode.Active) &&
                        (menuMode || !VRPanelPointer.Claimed);
            line.enabled = show;
            dot.gameObject.SetActive(false);
            if (!show)
                return;

            Ray ray = hands.MainPointer;
            Vector3 end;
            Color color;
            bool spellAim = !menuMode && IsAimingSpell();

            if (spellAim)
            {
                // A readied spell aims from the hand holding it, with the beam in the spell's colour
                ray = hands.Pointer(!VRSpellHand.AimsFromOffHand);
                RaycastHit hit;
                bool hitSomething = Physics.Raycast(ray, out hit, worldLength * 2f, raycastMask, QueryTriggerInteraction.Ignore);
                end = hitSomething ? hit.point : ray.GetPoint(worldLength * 2f);
                Color element = VRWeaponStyle.ElementColour(GameManager.Instance.PlayerEffectManager.ReadySpell.Settings.ElementType);
                color = new Color(element.r, element.g, element.b, 0.5f);
                line.enabled = true;
                if (hitSomething)
                {
                    dot.gameObject.SetActive(true);
                    dot.SetPositionAndRotation(hit.point + hit.normal * 0.01f, Quaternion.LookRotation(-hit.normal));
                    dotMaterial.color = color;
                }
            }
            else if (menuMode)
            {
                VRUIPanel panel = VRUIPanel.Instance;
                VRKeyboard keyboard = VRKeyboard.Instance;
                VRMenuClose close = VRMenuClose.Instance;
                bool onPanel = panel && panel.PointerOnPanel;
                if (keyboard && keyboard.PointerOnKeyboard)
                    end = keyboard.PointerHit;
                else if (close && close.PointerOn)
                    end = close.PointerHit;
                else
                    end = onPanel ? panel.PointerHit : ray.GetPoint(menuMissLength);
                color = menuColor;
            }
            else
            {
                // Without the beam, only a small green dot remains on things the trigger can use
                bool beam = VRSession.Config.ShowWorldLaser;
                line.enabled = beam;
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, worldLength, raycastMask, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    bool interactive = IsInteractive(hit);
                    color = interactive ? targetColor : worldColor;
                    dot.gameObject.SetActive(beam || interactive);
                    dot.SetPositionAndRotation(hit.point + hit.normal * 0.01f, Quaternion.LookRotation(-hit.normal));
                    dotMaterial.color = color;
                }
                else
                {
                    end = ray.GetPoint(worldLength);
                    color = worldColor;
                }
            }

            line.SetPosition(0, ray.origin);
            line.SetPosition(1, end);
            lineMaterial.color = color;
        }

        static bool IsAimingSpell()
        {
            if (!GameManager.HasInstance)
                return false;
            GameManager gm = GameManager.Instance;
            return gm.PlayerEffectManager && gm.PlayerEffectManager.HasReadySpell && gm.PlayerEffectManager.ReadySpell != null;
        }

        static bool IsInteractive(RaycastHit hit)
        {
            // Highlight things Daggerfall lets the player use: people, enemies, loot, doors and action objects
            return hit.collider.GetComponentInParent<DaggerfallEntityBehaviour>() != null ||
                   hit.collider.GetComponentInParent<MobilePersonNPC>() != null ||
                   hit.collider.GetComponentInParent<DaggerfallLoot>() != null ||
                   hit.collider.GetComponentInParent<DaggerfallActionDoor>() != null ||
                   hit.collider.GetComponentInParent<DaggerfallAction>() != null ||
                   hit.collider.GetComponentInParent<StaticNPC>() != null;
        }
    }
}
