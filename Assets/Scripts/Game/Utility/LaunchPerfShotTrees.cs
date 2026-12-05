// Test help, second part of "-perfshot": the trees of the ground ("-perfsoak -perftrees").
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility
{
    public partial class LaunchPerfShot
    {
        static string TreeState(Terrain t)
        {
            int total = 0;
            foreach (Terrain tr in FindObjectsOfType<Terrain>())
                if (tr != null && tr.terrainData != null)
                    total += tr.terrainData.treeInstanceCount;
            WindZone wind = FindObjectOfType<WindZone>();
            return "trees=" + total + " tree distance=" + t.treeDistance.ToString("0") + " flat-picture distance=" + t.treeBillboardDistance.ToString("0") +
                   " full trees at most=" + t.treeMaximumFullLODCount + " wind=" + (wind != null ? wind.windMain.ToString("0.00") + "/" + wind.windTurbulence.ToString("0.00") : "none") +
                   " weather=" + GameManager.Instance.WeatherManager.PlayerWeather.WeatherType;
        }

        /// <summary>The trees of the ground: what they are made of, what they cost over a few minutes, and what each setting costs.</summary>
        IEnumerator Trees(GameManager game)
        {
            var terrains = new List<Terrain>(FindObjectsOfType<Terrain>());
            if (terrains.Count == 0)
                yield break;
            Terrain t0 = terrains[0];
            string kinds = "";
            foreach (TreePrototype proto in t0.terrainData.treePrototypes)
            {
                if (proto == null || proto.prefab == null)
                    continue;
                int verts = 0, mats = 0, instanced = 0;
                string shader = "";
                foreach (MeshFilter mf in proto.prefab.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null)
                        verts += mf.sharedMesh.vertexCount;
                foreach (Renderer r in proto.prefab.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null)
                            continue;
                        mats++;
                        if (m.enableInstancing)
                            instanced++;
                        if (shader.Length == 0)
                            shader = m.shader.name;
                    }
                kinds += " [" + proto.prefab.name + " points=" + verts + " materials=" + mats + " instanced=" + instanced + " lod=" + (proto.prefab.GetComponent<LODGroup>() != null) + " shader=" + shader + "]";
                if (kinds.Length > 1500)
                    break;
            }
            Debug.Log("Perf tree kinds x" + t0.terrainData.treePrototypes.Length + ":" + kinds);
            // How many trees stand near the player, and how many far away.
            Vector3 me = GameManager.Instance.PlayerObject.transform.position;
            var farPieces = new List<Terrain>();
            var nearPieces = new List<Terrain>();
            int nearTrees = 0, farTrees = 0;
            foreach (Terrain tr in terrains)
            {
                if (tr == null || tr.terrainData == null)
                    continue;
                Vector3 size = tr.terrainData.size;
                Vector3 mid = tr.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
                bool near = Mathf.Abs(mid.x - me.x) < size.x * 1.5f && Mathf.Abs(mid.z - me.z) < size.z * 1.5f;
                if (near) { nearPieces.Add(tr); nearTrees += tr.terrainData.treeInstanceCount; }
                else { farPieces.Add(tr); farTrees += tr.terrainData.treeInstanceCount; }
            }
            Debug.Log("Perf tree spread: piece size=" + t0.terrainData.size.x.ToString("0") + " near pieces=" + nearPieces.Count + " trees=" + nearTrees +
                      " far pieces=" + farPieces.Count + " trees=" + farTrees + " cores=" + SystemInfo.processorCount);
            yield return Without("trees and grass on the " + farPieces.Count + " far pieces",
                () => { foreach (Terrain tr in farPieces) tr.drawTreesAndFoliage = false; },
                () => { foreach (Terrain tr in farPieces) tr.drawTreesAndFoliage = true; });
            yield return Without("trees and grass on the " + nearPieces.Count + " near pieces",
                () => { foreach (Terrain tr in nearPieces) tr.drawTreesAndFoliage = false; },
                () => { foreach (Terrain tr in nearPieces) tr.drawTreesAndFoliage = true; });
            float d0 = t0.treeDistance;
            yield return Without("any tree (tree distance 0)",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = 0f; Debug.Log("Perf tree distance reads back " + t0.treeDistance); },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = d0; });
            // Looking the other way: does it matter what is in view?
            Transform body = GameManager.Instance.PlayerObject.transform;
            for (int turn = 1; turn <= 3; turn++)
            {
                GameManager.Instance.PlayerMouseLook.Yaw += 90f;
                yield return new WaitForSecondsRealtime(Settle);
                yield return Frames(4f);
                Debug.Log("Perf turned " + (turn * 90) + " degrees: " + avg.ToString("0.0") + "ms");
            }
            GameManager.Instance.PlayerMouseLook.Yaw += 90f;
            for (int i = 0; i < 6; i++)
            {
                yield return Frames(8f);
                Debug.Log("Perf trees over time " + (i * 8) + "s: " + avg.ToString("0.0") + "ms " + TreeState(t0) + " hour=" + DaggerfallUnity.Instance.WorldTime.Now.Hour + ":" + DaggerfallUnity.Instance.WorldTime.Now.Minute.ToString("00"));
            }
            float dist = t0.treeDistance, bill = t0.treeBillboardDistance;
            int full = t0.treeMaximumFullLODCount;
            yield return Without("trees beyond 1500 (tree distance " + dist.ToString("0") + ")",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = 1500f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = dist; });
            yield return Without("trees beyond 600",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = 600f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeDistance = dist; });
            yield return Without("full trees beyond 150 (flat pictures further out; now " + bill.ToString("0") + ")",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeBillboardDistance = 150f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeBillboardDistance = bill; });
            yield return Without("more than 50 full trees (now " + full + ")",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeMaximumFullLODCount = 50; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.treeMaximumFullLODCount = full; });
            WindZone[] winds = FindObjectsOfType<WindZone>();
            yield return Without("wind zones x" + winds.Length,
                () => { foreach (WindZone z in winds) if (z != null) z.gameObject.SetActive(false); },
                () => { foreach (WindZone z in winds) if (z != null) z.gameObject.SetActive(true); });
            yield return Without("ground trees and grass",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawTreesAndFoliage = false; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawTreesAndFoliage = true; });
            float detail = t0.detailObjectDistance;
            yield return Without("grass only",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.detailObjectDistance = 0f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.detailObjectDistance = detail; });
        }
    }
}
