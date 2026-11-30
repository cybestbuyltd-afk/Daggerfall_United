// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Gives flat sprites (enemies, NPCs, loot and other single billboards) some depth by stacking
//                  copies of the sprite just behind it, so they read as solid cut-outs rather than paper when
//                  seen from above or close up. Copies share the sprite's mesh and material, so animation
//                  frames follow automatically. Batched scenery (trees, rocks) is drawn by one combined mesh
//                  per area and is not affected. Sprites the Voxel Sprites mod shows as block models are skipped.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRSpriteThickness : MonoBehaviour
    {
        const int layerCount = 2;
        const float scanInterval = 1.5f;
        const float maxDistance = 40f;

        /// <summary>Copies of one sprite, placed behind it every frame.</summary>
        class Stack
        {
            public MeshRenderer Source;
            public MeshFilter SourceFilter;
            public MeshRenderer[] Layers;
            public MeshFilter[] Filters;
            public Renderer Voxel;
            public bool Nature;
        }

        // Name of the block model the Voxel Sprites mod adds under each sprite it turns 3D
        const string voxelChildName = "Voxel Sprite";

        readonly Dictionary<int, Stack> stacks = new Dictionary<int, Stack>();
        readonly List<int> removeKeys = new List<int>();
        float nextScan;
        float builtThickness = -1f;
        VRCameraRig rig;

        void Update()
        {
            if (rig != VRCameraRig.Instance)
            {
                if (rig)
                    rig.PoseApplied -= PlaceLayers;
                rig = VRCameraRig.Instance;
                if (rig)
                    rig.PoseApplied += PlaceLayers;
            }

            float thickness = VRSession.Config.SpriteThickness;
            if (thickness <= 0.001f)
            {
                if (stacks.Count > 0)
                    DestroyAll();
                return;
            }
            builtThickness = thickness;

            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + scanInterval;
            Scan<Billboard>();
            Scan<MobileUnit>();
            Scan<MobilePersonAsset>();
            FindVoxelModels();
        }

        /// <summary>
        /// Sprites the Voxel Sprites mod has turned into block models already have real depth; stacked copies
        /// behind them would only show as flat ghosts poking out of the blocks.
        /// </summary>
        void FindVoxelModels()
        {
            foreach (Stack stack in stacks.Values)
            {
                if (stack.Voxel || !stack.Source)
                    continue;
                Transform child = stack.Source.transform.Find(voxelChildName);
                if (child)
                    stack.Voxel = child.GetComponent<Renderer>();
            }
        }

        void OnDestroy()
        {
            if (rig)
                rig.PoseApplied -= PlaceLayers;
            DestroyAll();
        }

        void Scan<T>() where T : Component
        {
            foreach (T sprite in FindObjectsOfType<T>())
            {
                MeshRenderer renderer = sprite.GetComponent<MeshRenderer>();
                MeshFilter filter = sprite.GetComponent<MeshFilter>();
                if (!renderer || !filter || stacks.ContainsKey(renderer.GetInstanceID()))
                    continue;
                Stack stack = CreateStack(renderer, filter);
                Billboard billboard = sprite as Billboard;
                stack.Nature = billboard && billboard.Summary.FlatType == FlatTypes.Nature;
                stacks.Add(renderer.GetInstanceID(), stack);
            }
        }

        static Stack CreateStack(MeshRenderer source, MeshFilter sourceFilter)
        {
            Stack stack = new Stack
            {
                Source = source,
                SourceFilter = sourceFilter,
                Layers = new MeshRenderer[layerCount],
                Filters = new MeshFilter[layerCount],
            };
            for (int i = 0; i < layerCount; i++)
            {
                GameObject go = new GameObject("VR Sprite Depth");
                go.transform.SetParent(source.transform, false);
                stack.Filters[i] = go.AddComponent<MeshFilter>();
                MeshRenderer layer = go.AddComponent<MeshRenderer>();
                layer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                layer.receiveShadows = source.receiveShadows;
                layer.enabled = false;
                stack.Layers[i] = layer;
            }
            return stack;
        }

        /// <summary>Runs after each head pose, once sprites have turned toward the head.</summary>
        void PlaceLayers()
        {
            if (stacks.Count == 0 || !rig || !rig.Camera)
                return;

            Vector3 head = rig.Camera.transform.position;
            float spacing = builtThickness / layerCount;
            removeKeys.Clear();
            foreach (KeyValuePair<int, Stack> pair in stacks)
            {
                Stack stack = pair.Value;
                if (!stack.Source)
                {
                    removeKeys.Add(pair.Key);
                    continue;
                }

                Transform source = stack.Source.transform;
                Vector3 away = source.position - head;
                away.y = 0;
                float distance = away.magnitude;
                bool visible = stack.Source.enabled && stack.Source.gameObject.activeInHierarchy && distance < maxDistance && distance > 0.01f &&
                               !(stack.Voxel && stack.Voxel.enabled) &&
                               // Reason: standing-still trees no longer face the head, so copies pushed away from it would show beside them
                               !(stack.Nature && BillboardFacing.StaticScenery);
                // Reason: pushing straight away from the head keeps the copies hidden behind the sprite face-on,
                // whichever way the sprite's own quad is wound, and shows them as an edge from above or below
                Vector3 step = visible ? away / distance * spacing : Vector3.zero;
                for (int i = 0; i < layerCount; i++)
                {
                    MeshRenderer layer = stack.Layers[i];
                    if (layer.enabled != visible)
                        layer.enabled = visible;
                    if (!visible)
                        continue;
                    if (stack.Filters[i].sharedMesh != stack.SourceFilter.sharedMesh)
                        stack.Filters[i].sharedMesh = stack.SourceFilter.sharedMesh;
                    if (layer.sharedMaterial != stack.Source.sharedMaterial)
                        layer.sharedMaterial = stack.Source.sharedMaterial;
                    layer.transform.SetPositionAndRotation(source.position + step * (i + 1), source.rotation);
                }
            }

            foreach (int key in removeKeys)
                stacks.Remove(key);
        }

        void DestroyAll()
        {
            foreach (Stack stack in stacks.Values)
            {
                foreach (MeshRenderer layer in stack.Layers)
                {
                    if (layer)
                        Destroy(layer.gameObject);
                }
            }
            stacks.Clear();
        }
    }
}
