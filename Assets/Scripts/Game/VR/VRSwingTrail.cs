// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Short, faint trail behind the weapon tip during an attack, so a swing reads clearly.
//                  Enchanted weapons leave a trail in their glow colour.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRSwingTrail : MonoBehaviour
    {
        const float trailTime = 0.12f;
        const float trailWidth = 0.05f;
        static readonly Color plainColour = new Color(0.85f, 0.88f, 0.95f, 0.22f);

        Transform tip;
        TrailRenderer trail;
        Material material;

        void Awake()
        {
            GameObject go = new GameObject("VR Swing Trail");
            go.transform.SetParent(transform, false);
            tip = go.transform;
            trail = go.AddComponent<TrailRenderer>();
            material = VRMaterials.CreateGlow(Color.white, Texture2D.whiteTexture);
            trail.sharedMaterial = material;
            trail.time = trailTime;
            trail.minVertexDistance = 0.01f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, trailWidth), new Keyframe(1f, 0f));
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
        }

        void OnEnable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed += Follow;
        }

        void Start()
        {
            // Reason: VRWeaponModels may be added after this component's OnEnable ran
            if (VRWeaponModels.Instance)
            {
                VRWeaponModels.Instance.HandsPosed -= Follow;
                VRWeaponModels.Instance.HandsPosed += Follow;
            }
        }

        void OnDisable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed -= Follow;
            if (trail)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }

        void Follow()
        {
            VRWeaponModels models = VRWeaponModels.Instance;
            bool active = VRSession.Config.SwingTrails && models && models.MainVisible && IsSwinging(models.MainSpec);
            if (!active)
            {
                if (trail.emitting)
                    trail.emitting = false;
                return;
            }

            VRWeaponSpec spec = models.MainSpec;
            Transform weapon = models.MainRoot;
            // Reason: the flail's ball swings on its own, so its trail follows the end of the handle instead
            float reach = spec.Model == VRWeaponMeshes.Model.Flail ? VRWeaponMeshes.FlailPivot.z : models.MainReach * 0.92f;
            Vector3 position = weapon.TransformPoint(new Vector3(0f, 0f, reach));
            if (!trail.emitting)
            {
                // Start fresh at the tip so the trail doesn't streak from where the last swing ended
                tip.position = position;
                trail.Clear();
                trail.emitting = true;
            }
            tip.position = position;

            bool glows = spec.Glow.maxColorComponent > 0.01f;
            Color colour = glows ? new Color(spec.Glow.r, spec.Glow.g, spec.Glow.b, 0.45f) : plainColour;
            material.color = colour;
        }

        static bool IsSwinging(VRWeaponSpec spec)
        {
            if (!VRWeaponMeshes.IsWeapon(spec.Model) || spec.Model == VRWeaponMeshes.Model.Bow || spec.Model == VRWeaponMeshes.Model.Shield)
                return false;
            if (!GameManager.HasInstance)
                return false;
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            return weapons && weapons.IsAttacking;
        }
    }
}
