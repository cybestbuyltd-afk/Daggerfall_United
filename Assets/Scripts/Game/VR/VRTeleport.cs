// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Teleport movement (Locomotion = 1), for players who get sick from smooth movement.
//                  Push the movement stick forward: an arc leaves the movement hand and lands where you'd go.
//                  Let go of the stick to jump there behind a quick blink. Blue = you can go, red = you can't
//                  (too steep, too high, too far, or no room to stand). Turning stays on the other stick.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-115)]
    public class VRTeleport : MonoBehaviour
    {
        const float aimThreshold = 0.6f;            // Stick push that starts aiming
        const float releaseThreshold = 0.3f;
        const float launchSpeed = 7.5f;
        const float gravity = 9.8f;
        const float timeStep = 0.04f;
        const int maxSteps = 48;
        const float maxDistance = 8f;
        const float maxRise = 1.2f;
        const float minFloorNormal = 0.7f;
        const float blinkTime = 0.12f;
        const float fadeDistance = 0.12f;

        static readonly Color validColor = new Color(0.35f, 0.7f, 1f, 0.8f);
        static readonly Color invalidColor = new Color(1f, 0.3f, 0.25f, 0.6f);

        readonly Vector3[] points = new Vector3[maxSteps + 1];
        LineRenderer arc;
        LineRenderer ring;
        Transform fade;
        Material fadeMaterial;
        int worldMask;
        bool aiming;
        bool targetValid;
        Vector3 target;
        float blinkStart = -10f;

        /// <summary>True when the movement stick aims teleports instead of walking.</summary>
        public static bool UsesStick
        {
            get { return VRSession.Config.Locomotion == VRConfig.LocomotionTeleport; }
        }

        void Awake()
        {
            worldMask = ~(1 << LayerMask.NameToLayer("Player"));
            arc = CreateLine("VR Teleport Arc", 0.012f);
            ring = CreateLine("VR Teleport Target", 0.01f);
            ring.loop = true;
            ring.positionCount = 24;

            fadeMaterial = VRMaterials.CreateOverlay(new Color(0, 0, 0, 0), null, -2);
            fade = VRMaterials.CreateQuad("VR Teleport Blink", transform, fadeMaterial).transform;
            fade.gameObject.SetActive(false);
            Show(false);
        }

        LineRenderer CreateLine(string name, float width)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = VRMaterials.CreateGlow(Color.white);
            line.widthMultiplier = width;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void OnDisable()
        {
            aiming = false;
            Show(false);
        }

        void Update()
        {
            UpdateBlink();
            VRDevices devices = VRDevices.Instance;
            if (!UsesStick || !VRGripActions.InGameplay() || !CanTeleport() || !devices.OffHand.Valid)
            {
                aiming = false;
                Show(false);
                return;
            }

            float push = devices.OffHand.Stick.y;
            if (!aiming && push > aimThreshold)
                aiming = true;
            if (!aiming)
                return;

            if (devices.OffHand.Stick.magnitude < releaseThreshold)
            {
                aiming = false;
                Show(false);
                if (targetValid)
                    Teleport(target);
                return;
            }

            UpdateArc();
        }

        static bool CanTeleport()
        {
            GameManager gm = GameManager.Instance;
            PlayerMotor motor = gm.PlayerMotor;
            CharacterController controller = gm.PlayerController;
            return motor && controller && controller.enabled && !motor.IsRiding && !motor.IsClimbing &&
                   !gm.PlayerEntity.IsParalyzed && !gm.PlayerDeath.DeathInProgress;
        }

        void UpdateArc()
        {
            Ray pointer = VRHands.Instance.Pointer(false);
            Vector3 velocity = pointer.direction * launchSpeed;
            Vector3 position = pointer.origin;
            points[0] = position;
            int count = 1;
            targetValid = false;
            bool landed = false;

            for (int i = 0; i < maxSteps && !landed; i++)
            {
                Vector3 next = position + velocity * timeStep;
                velocity += Vector3.down * gravity * timeStep;
                RaycastHit hit;
                Vector3 step = next - position;
                if (Physics.Raycast(position, step, out hit, step.magnitude, worldMask, QueryTriggerInteraction.Ignore))
                {
                    next = hit.point;
                    landed = true;
                    target = hit.point;
                    targetValid = IsValidTarget(hit);
                }
                points[count++] = next;
                position = next;
            }

            Color color = targetValid ? validColor : invalidColor;
            arc.positionCount = count;
            arc.SetPositions(points);
            arc.startColor = arc.endColor = color;
            arc.gameObject.SetActive(true);

            ring.gameObject.SetActive(landed);
            if (landed)
            {
                ring.startColor = ring.endColor = color;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float a = i * Mathf.PI * 2f / ring.positionCount;
                    ring.SetPosition(i, target + new Vector3(Mathf.Cos(a), 0.02f, Mathf.Sin(a)) * 0.3f);
                }
            }
        }

        bool IsValidTarget(RaycastHit hit)
        {
            if (hit.normal.y < minFloorNormal || hit.collider.GetComponentInParent<Entity.DaggerfallEntityBehaviour>())
                return false;

            CharacterController controller = GameManager.Instance.PlayerController;
            Vector3 feet = controller.transform.position + controller.center - Vector3.up * controller.height * 0.5f;
            Vector3 offset = hit.point - feet;
            if (new Vector2(offset.x, offset.z).magnitude > maxDistance || offset.y > maxRise)
                return false;

            // Reason: the capsule must fit where it lands, or the character controller would push out through walls
            float radius = controller.radius * 0.9f;
            Vector3 bottom = hit.point + Vector3.up * (radius + controller.skinWidth + 0.05f);
            Vector3 top = hit.point + Vector3.up * (controller.height - radius);
            return !Physics.CheckCapsule(bottom, top, radius, worldMask, QueryTriggerInteraction.Ignore);
        }

        void Teleport(Vector3 floor)
        {
            CharacterController controller = GameManager.Instance.PlayerController;
            Vector3 position = floor + Vector3.up * (controller.height * 0.5f - controller.center.y + controller.skinWidth + 0.02f);
            // Reason: a character controller ignores direct position changes while enabled
            controller.enabled = false;
            controller.transform.position = position;
            controller.enabled = true;
            blinkStart = Time.unscaledTime;
            VRBindingInput.Haptic(VRDevices.Instance.OffHand, 0.4f, 0.05f);
        }

        void UpdateBlink()
        {
            float t = (Time.unscaledTime - blinkStart) / blinkTime;
            float alpha = t < 1f ? 1f - t : 0f;
            VRCameraRig rig = VRCameraRig.Instance;
            bool show = alpha > 0.01f && rig && rig.Camera;
            if (fade.gameObject.activeSelf != show)
                fade.gameObject.SetActive(show);
            if (!show)
                return;

            Transform head = rig.Camera.transform;
            fade.SetPositionAndRotation(head.position + head.forward * fadeDistance, head.rotation);
            fade.localScale = Vector3.one * 2f;
            fadeMaterial.color = new Color(0, 0, 0, alpha);
        }

        void Show(bool visible)
        {
            if (arc && arc.gameObject.activeSelf != visible)
                arc.gameObject.SetActive(visible);
            if (ring && ring.gameObject.activeSelf != visible)
                ring.gameObject.SetActive(visible);
        }
    }
}
