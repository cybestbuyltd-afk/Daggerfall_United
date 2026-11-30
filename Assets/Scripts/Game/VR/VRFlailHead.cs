// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The flail's chain and spiked ball swing freely from the handle: a simple pendulum
//                  (Verlet integration with a fixed chain length) that lags behind swings and hangs under gravity.
//                  Purely visual; hits still follow Daggerfall's own attack rules.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRFlailHead : MonoBehaviour
    {
        const float damping = 0.985f;               // Fraction of speed kept each frame; lower settles faster
        const float maxDeltaTime = 1f / 30f;
        const float resetDistance = 1f;             // Ball this far from the handle means a teleport: start again
        static readonly Vector3 restDirection = new Vector3(0, -0.55f, 0.83f);

        Transform head;
        MeshFilter filter;
        MeshRenderer headRenderer;
        Mesh plainMesh;
        Mesh magicMesh;
        Vector3 ball;
        Vector3 previousBall;
        bool simulating;
        int lastStepFrame = -1;

        void Awake()
        {
            GameObject go = new GameObject("VR Flail Head");
            go.transform.SetParent(transform, false);
            head = go.transform;
            filter = go.AddComponent<MeshFilter>();
            headRenderer = go.AddComponent<MeshRenderer>();
            headRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            headRenderer.receiveShadows = false;
            go.SetActive(false);
        }

        void OnEnable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed += Step;
        }

        void Start()
        {
            // Reason: VRWeaponModels may be added after this component's OnEnable ran
            if (VRWeaponModels.Instance)
            {
                VRWeaponModels.Instance.HandsPosed -= Step;
                VRWeaponModels.Instance.HandsPosed += Step;
            }
        }

        void OnDisable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed -= Step;
            if (head)
                head.gameObject.SetActive(false);
            simulating = false;
        }

        void OnDestroy()
        {
            if (plainMesh)
                Destroy(plainMesh);
            if (magicMesh)
                Destroy(magicMesh);
        }

        /// <summary>
        /// Runs after each hand pose. Integrates once per frame; later poses in the same frame only
        /// re-attach the ball to the moved handle, so it never trails the hand by a frame.
        /// </summary>
        void Step()
        {
            VRWeaponModels models = VRWeaponModels.Instance;
            bool show = models && models.MainVisible && models.MainSpec.Model == VRWeaponMeshes.Model.Flail;
            if (head.gameObject.activeSelf != show)
                head.gameObject.SetActive(show);
            if (!show)
            {
                simulating = false;
                return;
            }

            UpdateLook(models);
            Transform handle = models.MainRoot;
            Vector3 pivot = handle.TransformPoint(VRWeaponMeshes.FlailPivot);
            float chain = VRWeaponMeshes.FlailChainLength;
            if (!simulating || (ball - pivot).sqrMagnitude > resetDistance * resetDistance)
            {
                ball = previousBall = pivot + handle.TransformDirection(restDirection).normalized * chain;
                simulating = true;
            }

            if (lastStepFrame != Time.frameCount)
            {
                lastStepFrame = Time.frameCount;
                float dt = Mathf.Min(Time.deltaTime, maxDeltaTime);
                Vector3 velocity = (ball - previousBall) * damping;
                previousBall = ball;
                ball += velocity + Vector3.down * 9.81f * dt * dt;
            }

            Vector3 offset = ball - pivot;
            float distance = offset.magnitude;
            Vector3 direction = distance > 0.0001f ? offset / distance : handle.forward;
            ball = pivot + direction * chain;
            head.SetPositionAndRotation(pivot, Quaternion.LookRotation(direction, handle.up));
        }

        void UpdateLook(VRWeaponModels models)
        {
            bool magic = models.MainSpec.Magic;
            if (magic && !magicMesh)
                magicMesh = VRWeaponMeshes.BuildFlailHead(true);
            else if (!magic && !plainMesh)
                plainMesh = VRWeaponMeshes.BuildFlailHead(false);
            filter.sharedMesh = magic ? magicMesh : plainMesh;
            // Shares the hand model's materials, so metal tint and enchantment glow always match the handle
            if (headRenderer.sharedMaterials.Length == 0 || headRenderer.sharedMaterials[0] != models.MainMaterials[0])
                headRenderer.sharedMaterials = models.MainMaterials;
        }
    }
}
