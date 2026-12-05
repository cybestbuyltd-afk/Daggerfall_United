// The ground keeps a full 3D tree on every tile out to the draw distance, including the tiles behind the player.
// Measured Dec 4 2026: those unseen tiles were about 40 ms of a 65 ms frame. A tile the camera cannot see,
// even allowing for the distance at which a tree still casts a shadow into view, draws no trees or grass.
// The moment the camera can see the tile, they come back. Nothing on screen changes.
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop
{
    public class TerrainFoliageCull : MonoBehaviour
    {
        public static int Tiles, Drawn;

        Terrain[] terrains = new Terrain[0];
        float nextLook;
        readonly Plane[] planes = new Plane[6];

        void LateUpdate()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlayingGame())
                return;
            Camera cam = game.MainCamera;
            if (cam == null)
                return;
            // Reason: the set of tiles only changes when the player travels, so the list is refreshed once a second.
            if (Time.realtimeSinceStartup >= nextLook)
            {
                nextLook = Time.realtimeSinceStartup + 1f;
                terrains = FindObjectsOfType<Terrain>();
            }
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            // Reason: a tree just outside the view can still cast its shadow onto the ground the player is looking at.
            float margin = QualitySettings.shadowDistance + 32f;
            for (int i = 0; i < planes.Length; i++)
                planes[i].distance += margin;
            int tiles = 0, drawn = 0;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || !terrain.isActiveAndEnabled || terrain.terrainData == null)
                    continue;
                tiles++;
                Bounds local = terrain.terrainData.bounds;
                var world = new Bounds(terrain.transform.TransformPoint(local.center), local.size);
                bool seen = GeometryUtility.TestPlanesAABB(planes, world);
                if (terrain.drawTreesAndFoliage != seen)
                    terrain.drawTreesAndFoliage = seen;
                if (seen)
                    drawn++;
            }
            Tiles = tiles;
            Drawn = drawn;
        }
    }
}
