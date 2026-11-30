// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Bow string and nocked arrow that follow Daggerfall's own draw animation: the string bends
//                  back toward the drawing hand and the arrow lies between the string and the bow's arrow rest.
//                  Arrows fly along the visible arrow, so the bow aims where it points rather than the laser.
//                  With the physical bow (VRBowPull) the string follows the weapon hand instead.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRBowString : MonoBehaviour
    {
        const float stringRadius = 0.0016f;
        const float arrowLength = 0.75f;
        const float maxDraw = 0.7f;                 // Furthest the string stretches back, in metres
        const float aimHoldTime = 0.6f;             // The arrow missile spawns a few frames after release
        static readonly Vector3 arrowRest = new Vector3(0f, 0.095f, 0.012f);

        static Ray lastArrowRay;
        static float lastArrowTime = -10f;
        static Vector3 restNockPoint;
        static int restNockFrame = -10;

        Transform upper;
        Transform lower;
        Transform arrow;
        float draw;
        float previousDraw;

        /// <summary>Ray along the drawn (or just released) arrow.</summary>
        public static bool TryGetArrowRay(out Ray ray)
        {
            ray = lastArrowRay;
            return Time.time - lastArrowTime < aimHoldTime;
        }

        /// <summary>Where the string sits at rest (the arrow nock point), while a bow is shown.</summary>
        public static bool TryGetRestNock(out Vector3 nock)
        {
            nock = restNockPoint;
            return Time.frameCount - restNockFrame <= 2;
        }

        void Awake()
        {
            Material stringMaterial = VRMaterials.CreateWeapon(new Color(0.86f, 0.83f, 0.74f), 0f, 0.3f);
            VRMeshBuilder b = new VRMeshBuilder();
            b.Cylinder(Vector3.zero, Vector3.forward, stringRadius, 6, 0);
            Mesh stringMesh = b.ToMesh("Bow String", false);
            upper = CreatePart("VR Bow String Upper", stringMesh, stringMaterial);
            lower = CreatePart("VR Bow String Lower", stringMesh, stringMaterial);

            Material[] arrowMaterials = VRWeaponLook.CreateMaterials();
            arrowMaterials[VRWeaponMeshes.MetalSubmesh].color = VRWeaponLook.MetalColor(MetalTypes.Steel, VRWeaponMeshes.Model.None);
            arrowMaterials[VRWeaponMeshes.AccentSubmesh].color = new Color(0.85f, 0.82f, 0.76f);
            arrowMaterials[VRWeaponMeshes.AccentSubmesh].SetFloat("_Metallic", 0f);
            arrow = CreatePart("VR Nocked Arrow", BuildArrow(), arrowMaterials);
            SetVisible(false);
        }

        static Mesh BuildArrow()
        {
            // Nock at the origin, point along +Z
            VRMeshBuilder b = new VRMeshBuilder();
            b.Tint = VRWeaponParts.WoodTint;
            b.Cylinder(new Vector3(0, 0, 0.008f), new Vector3(0, 0, arrowLength - 0.03f), 0.0042f, 6, VRWeaponMeshes.HandleSubmesh);
            b.Tint = Color.white;
            b.Cylinder(Vector3.zero, new Vector3(0, 0, 0.008f), 0.005f, 6, VRWeaponMeshes.AccentSubmesh);
            b.Cone(new Vector3(0, 0, arrowLength - 0.035f), new Vector3(0, 0, arrowLength), 0.009f, 4, VRWeaponMeshes.MetalSubmesh);
            for (int i = 0; i < 3; i++)
            {
                Quaternion turn = Quaternion.Euler(0, 0, i * 120f);
                Vector3[] vane =
                {
                    turn * new Vector3(0.004f, 0, 0.02f), turn * new Vector3(0.016f, 0, 0.035f),
                    turn * new Vector3(0.014f, 0, 0.11f), turn * new Vector3(0.004f, 0, 0.12f),
                };
                b.Plate(turn * new Vector3(0.01f, 0, 0.07f), turn * Vector3.up, vane, 0.0012f, 0.0006f, VRWeaponMeshes.AccentSubmesh);
            }
            return b.ToMesh("Arrow", false);
        }

        Transform CreatePart(string name, Mesh mesh, params Material[] materials)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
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
            SetVisible(false);
        }

        void LateUpdate()
        {
            previousDraw = draw;
            draw = CurrentDraw();
            // Reason: one firm pulse in the drawing hand and a lighter one in the bow hand as the string snaps forward
            if (previousDraw >= 0.7f && draw == 0f)
            {
                VRDevices devices = VRDevices.Instance;
                if (devices != null)
                {
                    VRBindingInput.Haptic(devices.MainHand, 0.7f, 0.1f);
                    VRBindingInput.Haptic(devices.OffHand, 0.4f, 0.08f);
                }
            }
            Place();
        }

        /// <summary>
        /// How far the bow is drawn (0-1) from the game's bow animation: frames 0-3 draw back, frame 4 releases.
        /// </summary>
        static float CurrentDraw()
        {
            if (!GameManager.HasInstance)
                return 0f;
            // The physical bow's string follows the hand, not the animation
            if (VRBowPull.Nocked)
                return Mathf.Max(0.05f, VRBowPull.Pull);
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            if (!weapons || !weapons.ScreenWeapon || weapons.ScreenWeapon.WeaponType != WeaponTypes.Bow || !weapons.IsAttacking)
                return 0f;
            switch (weapons.ScreenWeapon.GetCurrentFrame())
            {
                case 0: return 0.15f;
                case 1: return 0.45f;
                case 2: return 0.75f;
                case 3: return 1f;
                default: return 0f;
            }
        }

        void Place()
        {
            VRWeaponModels models = VRWeaponModels.Instance;
            bool show = models && models.OffVisible && models.OffSpec.Model == VRWeaponMeshes.Model.Bow && VRHands.Instance;
            SetVisible(show);
            if (!show)
                return;

            Transform bow = models.OffRoot;
            VRWeaponMeshes.Shape shape = models.OffSpec.Shape;
            Vector3 topLocal = VRWeaponShapes.BowNock(shape, true);
            Vector3 top = bow.TransformPoint(topLocal);
            Vector3 bottom = bow.TransformPoint(VRWeaponShapes.BowNock(shape, false));
            Vector3 restNock = bow.TransformPoint(new Vector3(0f, arrowRest.y, topLocal.z));
            Vector3 rest = bow.TransformPoint(arrowRest);
            restNockPoint = restNock;
            restNockFrame = Time.frameCount;

            Vector3 hand = VRHands.Instance.MainAnchor.position;
            float follow = VRBowPull.Nocked ? 1f : draw;
            Vector3 nock = restNock + Vector3.ClampMagnitude(hand - restNock, maxDraw) * follow;
            PlaceSegment(upper, top, nock);
            PlaceSegment(lower, nock, bottom);

            bool nocked = draw > 0f;
            arrow.gameObject.SetActive(nocked);
            if (!nocked)
                return;
            Vector3 along = rest - nock;
            Vector3 direction = along.sqrMagnitude > 0.0025f ? along.normalized : bow.forward;
            arrow.SetPositionAndRotation(nock, Quaternion.LookRotation(direction, bow.up));
            lastArrowRay = new Ray(rest, direction);
            lastArrowTime = Time.time;
        }

        static void PlaceSegment(Transform segment, Vector3 from, Vector3 to)
        {
            Vector3 span = to - from;
            float length = span.magnitude;
            if (length < 0.0001f)
                return;
            segment.SetPositionAndRotation(from, Quaternion.LookRotation(span / length));
            segment.localScale = new Vector3(1f, 1f, length);
        }

        void SetVisible(bool visible)
        {
            if (upper.gameObject.activeSelf != visible)
            {
                upper.gameObject.SetActive(visible);
                lower.gameObject.SetActive(visible);
            }
            if (!visible && arrow.gameObject.activeSelf)
                arrow.gameObject.SetActive(false);
        }
    }
}
