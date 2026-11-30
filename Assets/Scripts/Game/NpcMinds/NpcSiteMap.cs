// NPC Minds - buildings the town built are drawn on the exterior automap: a footprint and a name plate.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcSiteMap
    {
        static ExteriorAutomap.BuildingNameplate[] plated;
        static readonly List<GameObject> marks = new List<GameObject>();
        static readonly Dictionary<int, Material> paints = new Dictionary<int, Material>();
        static bool open;

        struct Site
        {
            public Project Pr;
            public Bounds Box;
        }

        /// <summary>Every frame: while the town map is open, make sure the built sites are drawn on it.</summary>
        public static void Tick()
        {
            var win = DaggerfallUI.UIManager.TopWindow as DaggerfallExteriorAutomapWindow;
            if (win == null)
            {
                if (open)
                    ClearMarks();
                open = false;
                return;
            }
            ExteriorAutomap map = ExteriorAutomap.instance;
            if (map == null || map.GameobjectPlayerMarkerArrow == null || GameManager.Instance.PlayerObject == null)
                return;
            // Reason: the automap rebuilds its name plates on every opening, so ours are added again each time.
            bool plates = map.buildingNameplates != null && map.buildingNameplates != plated;
            if (open && !plates)
                return;
            List<Site> sites = Sites();
            if (!open)
                Mark(map, sites);
            if (plates)
            {
                AddPlates(map, sites);
                plated = map.buildingNameplates;
            }
            win.UpdateAutomapView();
            if (!open)
                Debug.Log("NPC Minds map: " + sites.Count + " built sites drawn" +
                          (sites.Count > 0 ? ", first " + sites[0].Pr.Name + " at " + Pixel(map, sites[0].Box.center) : "") +
                          ", player at " + Pixel(map, GameManager.Instance.PlayerObject.transform.position));
            open = true;
        }

        /// <summary>The built sites standing in the loaded town, with the ground they cover.</summary>
        static List<Site> Sites()
        {
            var list = new List<Site>();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return list;
            TownSim ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (ts == null || ts.Projects == null)
                return list;
            foreach (Project pr in ts.Projects)
            {
                // Reason: roads are rows of lamps along the street, not a building outline.
                if (pr == null || pr.Status != "done" || pr.Kind == "road")
                    continue;
                GameObject go = NpcSites.Shown(pr);
                if (go == null)
                    continue;
                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0)
                    continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++)
                    b.Encapsulate(rs[i].bounds);
                list.Add(new Site { Pr = pr, Box = b });
            }
            return list;
        }

        /// <summary>Scene position to automap world units, measured from the automap's own player arrow.</summary>
        static Vector2 MapPos(ExteriorAutomap map, Vector3 scene)
        {
            // Reason: the town object's origin is not the layout's corner; the arrow is placed by the automap itself,
            // so an offset from the player lands where the map draws its own buildings.
            Vector3 arrow = map.GameobjectPlayerMarkerArrow.transform.position;
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            float block = BlocksFile.RMBDimension * MeshReader.GlobalScale;
            return new Vector2(arrow.x + (scene.x - player.x) / block * ExteriorAutomap.blockSizeWidth,
                               arrow.z + (scene.z - player.z) / block * ExteriorAutomap.blockSizeHeight);
        }

        /// <summary>Layout pixels (name plate anchor space): automap units shifted by half the town.</summary>
        static Vector2 Pixel(ExteriorAutomap map, Vector3 scene)
        {
            Vector2 p = MapPos(map, scene);
            return new Vector2(p.x + map.LocationWidth * ExteriorAutomap.blockSizeWidth * 0.5f,
                               p.y + map.LocationHeight * ExteriorAutomap.blockSizeHeight * 0.5f);
        }

        static Color32 ColourOf(Project pr)
        {
            if (pr.Kind == "shop")
                return DaggerfallUnity.Settings.AutomapShopColor;
            if (pr.Kind == NpcWorksPick.Hall || pr.Kind == NpcWorksPick.Guildhall)
                return DaggerfallUnity.Settings.AutomapTempleColor;
            return DaggerfallUnity.Settings.AutomapHouseColor;
        }

        static Material Paint(Color32 c)
        {
            int key = (c.r << 16) | (c.g << 8) | c.b;
            Material m;
            if (paints.TryGetValue(key, out m) && m != null)
                return m;
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            // Reason: the automap canvas itself uses this shader, so it is present in every build.
            m = new Material(Shader.Find("Unlit/Transparent"));
            m.mainTexture = tex;
            paints[key] = m;
            return m;
        }

        /// <summary>A flat coloured footprint under each site, on the automap layer (also beyond the town blocks).</summary>
        static void Mark(ExteriorAutomap map, List<Site> sites)
        {
            ClearMarks();
            foreach (Site s in sites)
            {
                Vector2 lo = MapPos(map, s.Box.min), hi = MapPos(map, s.Box.max);
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.Destroy(q.GetComponent<Collider>());
                q.name = "NpcMinds map mark " + s.Pr.Id;
                q.layer = map.LayerAutomap;
                q.transform.SetParent(map.transform, false);
                q.transform.position = new Vector3((lo.x + hi.x) * 0.5f, 0.05f, (lo.y + hi.y) * 0.5f);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(Mathf.Max(1f, Mathf.Abs(hi.x - lo.x)), Mathf.Max(1f, Mathf.Abs(hi.y - lo.y)), 1f);
                q.GetComponent<Renderer>().sharedMaterial = Paint(ColourOf(s.Pr));
                marks.Add(q);
            }
        }

        static void ClearMarks()
        {
            foreach (GameObject g in marks)
                if (g != null)
                    UnityEngine.Object.Destroy(g);
            marks.Clear();
        }

        static void AddPlates(ExteriorAutomap map, List<Site> sites)
        {
            var all = new List<ExteriorAutomap.BuildingNameplate>(map.buildingNameplates);
            foreach (Site s in sites)
            {
                if (string.IsNullOrEmpty(s.Pr.Name))
                    continue;
                var n = new ExteriorAutomap.BuildingNameplate();
                n.name = s.Pr.Name;
                n.uniqueIndex = all.Count;
                n.anchorPoint = Pixel(map, s.Box.center);
                n.gameObject = new GameObject("building name plate for [" + n.name + "] NpcMinds");
                n.gameObject.layer = map.LayerAutomap;
                n.gameObject.transform.SetParent(map.transform);
                n.textLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, Vector2.zero, n.name);
                n.textLabel.TextScale = 1f;
                n.textLabel.MaxCharacters = -1;
                n.textLabel.Name = n.name;
                n.scale = 1f;
                all.Add(n);
            }
            map.buildingNameplates = all.ToArray();
        }
    }
}
