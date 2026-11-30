// NPC Minds - how the town's own works look. A monument is a real Daggerfall statue on its plot; the lamplit road is a
// row of real street lamps along the town's edge. Until any works is finished its plot holds the builders' materials. Daggerfall towns
// have no way to lay new road surface at runtime, so the road is shown by its lamps (and works through its effects).
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcWorksView
    {
        const int StatueArchive = 202, LampArchive = TextureReader.LightsTextureArchive, Lamps = 8;
        const float LampSpacing = 6f;
        static int statueRecord = -1, lampRecord = -1;

        public static bool Is(Project pr)
        {
            return pr.Kind == NpcPublicWorks.Monument || pr.Kind == NpcPublicWorks.Road;
        }

        /// <summary>The statue or the lamps under one owner standing on the plot's ground (y = 0 is the ground).</summary>
        public static GameObject Build(Project pr, Transform parent)
        {
            var owner = new GameObject("NpcMinds works " + pr.Name);
            owner.transform.parent = parent;
            if (pr.Kind == NpcPublicWorks.Monument)
                Flat(owner.transform, StatueArchive, Pick(StatueArchive, ref statueRecord, 12), Vector3.zero);
            else
                for (int i = 0; i < Lamps; i++)
                    Flat(owner.transform, LampArchive, Pick(LampArchive, ref lampRecord, 30), new Vector3(i * LampSpacing, 0, 0));
            // #region agent log
            NpcHandover.Dbg("H109", "works shown", "{\"name\":" + NpcHandover.Q(pr.Name) + ",\"kind\":" + NpcHandover.Q(pr.Kind) + ",\"record\":" +
                            (pr.Kind == NpcPublicWorks.Monument ? statueRecord : lampRecord) + ",\"height\":" + Height(owner).ToString("0.0") + ",\"progress\":" + pr.Progress + "}");
            // #endregion
            return owner;
        }

        /// <summary>The tallest picture in this archive (a full statue, a lamp post - not a candle); found once.</summary>
        static int Pick(int archive, ref int cached, int records)
        {
            if (cached >= 0)
                return cached;
            float best = 0;
            cached = 0;
            for (int r = 0; r < records; r++)
            {
                try
                {
                    float h = DaggerfallUnity.Instance.MeshReader.GetScaledBillboardSize(archive, r).y * MeshReader.GlobalScale;
                    if (h > best)
                    {
                        best = h;
                        cached = r;
                    }
                }
                catch (System.Exception)
                {
                    break;
                }
            }
            return cached;
        }

        static void Flat(Transform parent, int archive, int record, Vector3 at)
        {
            GameObject go = GameObjectHelper.CreateDaggerfallBillboardGameObject(archive, record, parent);
            Billboard b = go.GetComponent<Billboard>();
            float h = b != null ? b.Summary.Size.y : 2f;
            go.transform.localPosition = at + new Vector3(0, h / 2f, 0);
        }

        const int MaterialsArchive = 205, MaterialKinds = 6;
        const float MaterialSpacing = 2.5f;
        const string PlotPrefix = "NpcMinds plot ";

        /// <summary>How much lies stacked on a plot: a first load when the work starts, more as it goes on.</summary>
        static int MaterialCount(Project pr)
        {
            return 1 + Mathf.Clamp(pr.Progress, 0, 100) / 15;
        }

        /// <summary>The builders' crates and barrels on the plot of a house, shop or works not yet finished.</summary>
        public static GameObject Materials(Project pr, Transform parent)
        {
            int n = MaterialCount(pr);
            var owner = new GameObject(PlotPrefix + pr.Name + "#" + n);
            owner.transform.parent = parent;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    Flat(owner.transform, MaterialsArchive, i % MaterialKinds, new Vector3((i % 3 - 1) * MaterialSpacing, 0, (i / 3 - 1) * MaterialSpacing));
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("NPC Minds plot materials: " + ex.Message);
                    break;
                }
            }
            return owner;
        }

        public static bool IsPlot(GameObject go)
        {
            return go != null && go.name.StartsWith(PlotPrefix);
        }

        /// <summary>True when this is the plot of this project with as much on it as the work done calls for.</summary>
        public static bool IsMaterials(GameObject go, Project pr)
        {
            return go != null && go.name == PlotPrefix + pr.Name + "#" + MaterialCount(pr);
        }

        /// <summary>Height of the tallest flat (to sink the unbuilt part into the ground).</summary>
        public static float Height(GameObject owner)
        {
            float h = 0;
            foreach (Billboard b in owner.GetComponentsInChildren<Billboard>())
                h = Mathf.Max(h, b.Summary.Size.y);
            return h > 0 ? h : 3f;
        }
    }
}
