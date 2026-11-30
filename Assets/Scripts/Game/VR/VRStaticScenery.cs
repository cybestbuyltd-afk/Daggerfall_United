// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           "Trees and plants stand still": trees, bushes and rocks stop turning to face you. Each keeps
//                  one direction and gets a second copy at right angles, so from above it is an X you can walk
//                  around instead of a picture that swings round as you pass.
//                  Wilderness scenery is drawn by billboard batches; their shader keeps the direction and the copy
//                  shares the batch's mesh, so it costs one extra draw per area. Town trees are single sprites.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRStaticScenery : MonoBehaviour
    {
        const float scanInterval = 1f;
        const string copyName = "VR Crossed Scenery";

        static readonly int planeID = Shader.PropertyToID("_DaggerfallBillboardPlane");

        class Copy
        {
            public MeshFilter SourceFilter;
            public MeshRenderer Source;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public bool Batch;
        }

        readonly Dictionary<int, Copy> copies = new Dictionary<int, Copy>();
        readonly List<int> removeKeys = new List<int>();
        MaterialPropertyBlock crossedPlane;
        float nextScan;
        VRCameraRig rig;
        int skippedBatches;

        void Awake()
        {
            crossedPlane = new MaterialPropertyBlock();
            crossedPlane.SetFloat(planeID, 1f);
        }

        void Update()
        {
            if (rig != VRCameraRig.Instance)
            {
                if (rig)
                    rig.PoseApplied -= Place;
                rig = VRCameraRig.Instance;
                if (rig)
                    rig.PoseApplied += Place;
            }

            bool on = VRSession.Config.StaticScenery && !VRClassicMode.Active;
            BillboardFacing.StaticScenery = on;
            if (!on)
            {
                if (copies.Count > 0)
                    DestroyAll();
                return;
            }

            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + scanInterval;
            int skipped = 0;
            foreach (DaggerfallBillboardBatch batch in DaggerfallBillboardBatch.Live)
            {
                if (batch && !copies.ContainsKey(batch.GetInstanceID()) && !TryAdd(batch, true))
                    skipped++;
            }
            foreach (DaggerfallBillboard billboard in DaggerfallBillboard.Live)
            {
                if (billboard && billboard.Summary.FlatType == FlatTypes.Nature && !copies.ContainsKey(billboard.GetInstanceID()))
                    TryAdd(billboard, false);
            }
            if (skipped != skippedBatches)
            {
                skippedBatches = skipped;
                if (skipped > 0)
                    Debug.LogFormat("DaggerfallVR: {0} scenery batches use a mod's own material and keep turning to face you", skipped);
            }
        }

        /// <summary>
        /// Batches only stand still with Daggerfall's own batch shaders (they read the fixed facing); a mod's
        /// material would draw the copy on top of the original, so those are left alone.
        /// </summary>
        bool TryAdd(Component source, bool batch)
        {
            MeshRenderer renderer = source.GetComponent<MeshRenderer>();
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (!renderer || !filter)
                return false;
            if (batch && !UsesBatchShader(renderer.sharedMaterial))
                return false;

            GameObject go = new GameObject(copyName);
            go.transform.SetParent(source.transform, false);
            go.layer = source.gameObject.layer;
            Copy copy = new Copy
            {
                SourceFilter = filter,
                Source = renderer,
                Filter = go.AddComponent<MeshFilter>(),
                Renderer = go.AddComponent<MeshRenderer>(),
                Batch = batch,
            };
            if (batch)
                copy.Renderer.SetPropertyBlock(crossedPlane);
            copies.Add(source.GetInstanceID(), copy);
            Sync(copy);
            return true;
        }

        static bool UsesBatchShader(Material material)
        {
            if (!material || !material.shader)
                return false;
            string name = material.shader.name;
            return name == "Daggerfall/BillboardBatch" || name == "Daggerfall/BillboardBatchNoShadows";
        }

        /// <summary>Keeps each copy drawing what its source draws: batches rebuild their mesh, sprites animate.</summary>
        static void Sync(Copy copy)
        {
            if (copy.Filter.sharedMesh != copy.SourceFilter.sharedMesh)
                copy.Filter.sharedMesh = copy.SourceFilter.sharedMesh;
            if (copy.Renderer.sharedMaterial != copy.Source.sharedMaterial)
                copy.Renderer.sharedMaterial = copy.Source.sharedMaterial;
            if (copy.Renderer.shadowCastingMode != copy.Source.shadowCastingMode)
                copy.Renderer.shadowCastingMode = copy.Source.shadowCastingMode;
            copy.Renderer.receiveShadows = copy.Source.receiveShadows;
            if (copy.Renderer.enabled != copy.Source.enabled)
                copy.Renderer.enabled = copy.Source.enabled;
        }

        /// <summary>Runs after each head pose: town trees' copies face their own fixed direction, turned 90 degrees.</summary>
        void Place()
        {
            if (copies.Count == 0)
                return;
            removeKeys.Clear();
            foreach (KeyValuePair<int, Copy> pair in copies)
            {
                Copy copy = pair.Value;
                if (!copy.Source || !copy.Renderer)
                {
                    if (copy.Renderer)
                        Destroy(copy.Renderer.gameObject);
                    removeKeys.Add(pair.Key);
                    continue;
                }
                Sync(copy);
                if (!copy.Batch && copy.Renderer.enabled)
                {
                    Transform source = copy.Source.transform;
                    // Reason: each plane flips to the viewer's side on its own, as sprites are only drawn from the front
                    copy.Renderer.transform.rotation = Quaternion.LookRotation(BillboardFacing.FixedViewDirection(source, 90f));
                }
            }
            foreach (int key in removeKeys)
                copies.Remove(key);
        }

        void DestroyAll()
        {
            foreach (Copy copy in copies.Values)
            {
                if (copy.Renderer)
                    Destroy(copy.Renderer.gameObject);
            }
            copies.Clear();
            skippedBatches = 0;
        }

        void OnDestroy()
        {
            if (rig)
                rig.PoseApplied -= Place;
            DestroyAll();
            BillboardFacing.StaticScenery = false;
        }
    }
}
