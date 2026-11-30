// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Held 3D map: a small glowing model of the explored part of a dungeon or building floats above
//                  the off hand (opened from the wrist menu). Turn the hand to turn the map; a bright dot marks
//                  where you are. Floors above your head are left out so the level you're on can be seen.
//                  The geometry is Daggerfall's own automap, so it only shows what the automap has discovered.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-95)]
    public class VRHeldMap : MonoBehaviour
    {
        const float mapSize = 0.32f;                // Width of the shown area in the hand, metres
        const float worldRadius = 40f;              // Dungeon metres around the player that are shown
        const float sliceAbove = 1.5f;              // Geometry starting this far above the player's feet is cut away
        const float rebuildInterval = 2f;
        const float rebuildDistance = 6f;
        const float aboveHand = 0.16f;

        static bool shown;

        readonly List<CombineInstance> parts = new List<CombineInstance>();
        Transform root;
        Transform marker;
        Mesh mesh;
        Material material;
        float nextRebuild;
        Vector3 builtAround;
        int builtCount = -1;
        GameObject builtFor;

        /// <summary>Shows or hides the map in the off hand.</summary>
        public static void Toggle()
        {
            shown = !shown;
        }

        void Awake()
        {
            root = new GameObject("VR Held Map").transform;
            root.SetParent(transform, false);
            mesh = new Mesh { name = "Held Map", indexFormat = IndexFormat.UInt32 };
            material = VRMaterials.CreateGlow(new Color(0.25f, 0.55f, 0.9f, 0.35f), Texture2D.whiteTexture);

            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.name = "Map Player Marker";
            dot.GetComponent<MeshRenderer>().sharedMaterial = VRMaterials.CreateGlow(new Color(1f, 0.85f, 0.3f, 1f), Texture2D.whiteTexture);
            marker = dot.transform;
            marker.SetParent(root, false);
            marker.localScale = Vector3.one * 0.012f;
            root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Destroy(mesh);
        }

        void LateUpdate()
        {
            GameObject geometry = Automap.instance ? Automap.instance.GeometryRoot : null;
            GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
            bool show = shown && geometry && VRGripActions.InGameplay() && gm.PlayerEnterExit && gm.PlayerEnterExit.IsPlayerInside;
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
                return;

            Vector3 player = gm.PlayerObject.transform.position;
            float feet = player.y - gm.PlayerController.height * 0.5f;
            if (Time.unscaledTime >= nextRebuild || geometry != builtFor || Vector3.Distance(player, builtAround) > rebuildDistance)
            {
                nextRebuild = Time.unscaledTime + rebuildInterval;
                Rebuild(geometry, player, feet);
            }

            Transform hand = VRHands.Instance.OffAnchor;
            float scale = mapSize / (worldRadius * 2f);
            root.SetPositionAndRotation(hand.position + Vector3.up * aboveHand, Quaternion.Euler(0f, VRCameraRig.HeadingOf(hand.rotation), 0f));
            marker.localPosition = Vector3.zero;

            // Reason: the combined mesh is stored relative to the player, so drawing it is one scaled matrix
            Matrix4x4 matrix = root.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * scale);
            Graphics.DrawMesh(mesh, matrix, material, 0, null, 0, null, ShadowCastingMode.Off, false);
        }

        /// <summary>Merges the discovered automap pieces near the player into one mesh, centred on the player.</summary>
        void Rebuild(GameObject geometry, Vector3 player, float feet)
        {
            MeshRenderer[] renderers = geometry.GetComponentsInChildren<MeshRenderer>(false);
            int discovered = 0;
            foreach (MeshRenderer r in renderers)
            {
                if (r.enabled)
                    discovered++;
            }
            // Nothing new found and still near the last spot: keep the current mesh
            if (discovered == builtCount && geometry == builtFor && Vector3.Distance(player, builtAround) <= rebuildDistance)
                return;

            builtCount = discovered;
            builtFor = geometry;
            builtAround = player;
            parts.Clear();
            Matrix4x4 toPlayer = Matrix4x4.Translate(-player);
            foreach (MeshRenderer r in renderers)
            {
                // Reason: the automap reveals a piece by enabling its renderer; hidden ones are still unexplored
                if (!r.enabled)
                    continue;
                Bounds bounds = r.bounds;
                if (bounds.min.y > feet + sliceAbove || Vector2.Distance(new Vector2(bounds.center.x, bounds.center.z), new Vector2(player.x, player.z)) > worldRadius)
                    continue;
                MeshFilter filter = r.GetComponent<MeshFilter>();
                Mesh source = filter ? filter.sharedMesh : null;
                if (!source || !source.isReadable)
                    continue;
                for (int s = 0; s < source.subMeshCount; s++)
                    parts.Add(new CombineInstance { mesh = source, subMeshIndex = s, transform = toPlayer * r.transform.localToWorldMatrix });
            }

            mesh.Clear();
            if (parts.Count > 0)
                mesh.CombineMeshes(parts.ToArray(), true, true, false);
        }
    }
}
