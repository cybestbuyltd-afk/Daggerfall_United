// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           3D horse while riding: instead of Daggerfall's flat horse-head picture stuck to the view, a horse
//                  model sits under you, its neck and head in front, the reins running to your hands. It bobs with
//                  its gait and turns smoothly toward where it is going, not with every glance of your head.
//                  With a cart the horse walks ahead of you. Classic mode keeps the original picture.
//
//                  Also places weapon draw and swing sounds at the weapon hand (3D sound) instead of inside the
//                  head, since Daggerfall plays them flat.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-90)]
    public class VRHorse : MonoBehaviour
    {
        const float saddleBelowEye = 0.78f;
        const float saddleAhead = 0.12f;
        const float cartAhead = 1.9f;               // The cart driver sits well behind the horse
        const float cartBelowEye = 0.95f;
        const float turnSpeed = 4f;
        const float minTurnSpeed = 0.5f;            // m/s of movement before the horse turns to follow it
        const float reinRadius = 0.005f;

        Transform horse;
        Transform reinLeft;
        Transform reinRight;
        float heading;
        bool placed;
        float gaitPhase;
        bool hidingSprite;

        Transform movedWeapon;
        Vector3 weaponHome;

        void Awake()
        {
            GameObject go = new GameObject("VR Horse");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = VRHorseMesh.Build();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = VRHorseMesh.CreateMaterials();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            horse = go.transform;

            Material leather = VRMaterials.CreateWeapon(new Color(0.2f, 0.12f, 0.06f), 0f, 0.3f);
            VRMeshBuilder b = new VRMeshBuilder();
            b.Cylinder(Vector3.zero, Vector3.forward, reinRadius, 5, 0);
            Mesh rein = b.ToMesh("Rein", false);
            reinLeft = CreateRein("VR Rein Left", rein, leather);
            reinRight = CreateRein("VR Rein Right", rein, leather);
            horse.gameObject.SetActive(false);
        }

        Transform CreateRein(string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(horse, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void OnEnable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += Place;
        }

        void Start()
        {
            // Reason: VRCameraRig may be added after this component's OnEnable ran
            if (VRCameraRig.Instance)
            {
                VRCameraRig.Instance.PoseApplied -= Place;
                VRCameraRig.Instance.PoseApplied += Place;
            }
        }

        void OnDisable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= Place;
            SetSpriteHidden(false);
            RestoreWeaponSound();
            horse.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            UpdateWeaponSound();

            TransportManager transport = GameManager.HasInstance ? GameManager.Instance.TransportManager : null;
            bool riding = transport && (transport.TransportMode == TransportModes.Horse || transport.TransportMode == TransportModes.Cart);
            bool show = riding && VRSession.Config.Horse3D && !VRClassicMode.Active && VRCameraRig.Instance && VRCameraRig.Instance.Camera;
            SetSpriteHidden(show);
            if (horse.gameObject.activeSelf != show)
                horse.gameObject.SetActive(show);
            if (!show)
            {
                placed = false;
                return;
            }

            CharacterController controller = GameManager.Instance.PlayerController;
            Vector3 velocity = controller ? controller.velocity : Vector3.zero;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            float target = speed > minTurnSpeed ? Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg : heading;
            if (!placed)
            {
                heading = speed > minTurnSpeed ? target : GameManager.Instance.PlayerObject.transform.eulerAngles.y;
                placed = true;
            }
            heading = Mathf.LerpAngle(heading, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
            // Reason: faster gaits take longer strides, so the bob slows its rise relative to speed
            gaitPhase += Time.deltaTime * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 4f));
            reinLeft.gameObject.SetActive(transport.TransportMode == TransportModes.Horse);
            reinRight.gameObject.SetActive(transport.TransportMode == TransportModes.Horse);
        }

        void Place()
        {
            if (!horse.gameObject.activeSelf)
                return;
            TransportManager transport = GameManager.Instance.TransportManager;
            bool cart = transport.TransportMode == TransportModes.Cart;
            Quaternion yaw = Quaternion.Euler(0f, heading, 0f);
            Vector3 eye = VRCameraRig.Instance.GameEyePosition;
            float bob = Mathf.Sin(gaitPhase) * 0.025f;
            Vector3 position = eye + Vector3.up * (bob - (cart ? cartBelowEye : saddleBelowEye)) + yaw * Vector3.forward * (cart ? cartAhead : saddleAhead);
            horse.SetPositionAndRotation(position, yaw * Quaternion.Euler(Mathf.Cos(gaitPhase) * 1.5f, 0f, 0f));

            if (!cart && VRHands.Instance)
            {
                PlaceRein(reinLeft, horse.TransformPoint(VRHorseMesh.BitLeft), Hand(true));
                PlaceRein(reinRight, horse.TransformPoint(VRHorseMesh.BitRight), Hand(false));
            }
        }

        /// <summary>The hand on that side of the horse holds that rein.</summary>
        static Vector3 Hand(bool left)
        {
            VRHands hands = VRHands.Instance;
            bool main = left == VRSession.Config.LeftHanded;
            return (main ? hands.MainAnchor : hands.OffAnchor).position;
        }

        static void PlaceRein(Transform rein, Vector3 from, Vector3 to)
        {
            Vector3 span = to - from;
            float length = span.magnitude;
            if (length < 0.01f)
                return;
            rein.SetPositionAndRotation(from, Quaternion.LookRotation(span / length));
            rein.localScale = new Vector3(1f, 1f, length / rein.parent.lossyScale.z);
        }

        void SetSpriteHidden(bool hidden)
        {
            if (hidden == hidingSprite || !GameManager.HasInstance || !GameManager.Instance.TransportManager)
                return;
            GameManager.Instance.TransportManager.DrawHorse = !hidden;
            hidingSprite = hidden;
        }

        /// <summary>Weapon sounds come from the weapon hand: the screen weapon's audio source follows it.</summary>
        void UpdateWeaponSound()
        {
            bool spatial = VRSession.Config.HandSounds && !VRClassicMode.Active && VRHands.Instance && GameManager.HasInstance;
            WeaponManager weapons = spatial ? GameManager.Instance.WeaponManager : null;
            Transform weapon = weapons && weapons.ScreenWeapon ? weapons.ScreenWeapon.transform : null;
            if (weapon != movedWeapon)
                RestoreWeaponSound();
            if (!weapon)
                return;

            if (!movedWeapon)
            {
                movedWeapon = weapon;
                weaponHome = weapon.localPosition;
            }
            FPSWeapon.WeaponSoundSpatialBlend = 1f;
            // Reason: FPSWeapon draws itself on screen and never uses its own transform, so only its sound moves
            weapon.position = VRHands.Instance.MainAnchor.position;
        }

        void RestoreWeaponSound()
        {
            FPSWeapon.WeaponSoundSpatialBlend = 0f;
            if (movedWeapon)
                movedWeapon.localPosition = weaponHome;
            movedWeapon = null;
        }
    }
}
