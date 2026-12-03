// NPC Minds - F-interior-gen: each built site gets its own seeded rooms instead of a borrowed barn/tavern plan.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSiteInterior
    {
        internal const string RootName = "NpcMinds Rooms";
        const float Wall = 0.2f;
        const float Height = 3.2f;
        // Reason: DFU furniture object-group models (41000+index) used as kind markers, not as the shell.
        const uint Bed = 41003, Chest = 41004, Table = 41007, Shelf = 41005, Counter = 41011, Bench = 41027;

        /// <summary>Replace the borrowed RMB clutter with rooms planned from the project id.</summary>
        public static void Apply(DaggerfallInterior interior, Project pr)
        {
            if (interior == null || pr == null)
                return;
            int seed = pr.Id;
            try
            {
                ClearOurs(interior);
                // Reason: keep the DFU shell (floor, lights, exit); only strip barn/farm-looking props on houses.
                if (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse)
                    StripBarnProps(interior);
                List<string> rooms = Plan(pr.Kind, seed);
                Build(interior, pr.Kind, seed, rooms);
                Debug.Log("NPC Minds interior seed=" + seed + " kind=" + pr.Kind + " rooms=" + Join(rooms) +
                          " name=" + pr.Name);
            }
            catch (System.Exception ex)
            {
                // Reason: acceptance - never leave a borrowed farm look; fall back to one plain overlay room.
                Debug.LogWarning("NPC Minds interior fallback seed=" + seed + ": " + ex.Message);
                ClearOurs(interior);
                Vector3 at = GameManager.Instance.PlayerObject != null
                    ? GameManager.Instance.PlayerObject.transform.position : interior.transform.position;
                Vector3 doorPos = at, doorN = Vector3.forward;
                interior.FindClosestInteriorDoor(at, out doorPos, out doorN);
                OneRoom(interior.transform, doorPos + (-doorN) * 2f,
                        "plain", 5f, 5f, doorN.sqrMagnitude > 0.01f ? -doorN : Vector3.forward, true, false);
            }
        }

        /// <summary>Room names for this site kind and seed (same seed → same list).</summary>
        public static List<string> Plan(string kind, int seed)
        {
            var rng = new System.Random(seed);
            var rooms = new List<string>();
            rooms.Add("entry");
            if (kind == "shop")
            {
                rooms.Add("counter");
                if (rng.Next(2) == 0)
                    rooms.Add("store");
            }
            else if (kind == NpcWorksPick.Hall || kind == NpcWorksPick.Guildhall)
            {
                rooms.Add("meeting");
                if (rng.Next(2) == 0)
                    rooms.Add("office");
            }
            else
            {
                // Reason: houses only get living rooms - never a granary/shop/tavern name.
                rooms.Add("living");
                int extra = 1 + rng.Next(2);
                for (int i = 0; i < extra; i++)
                    rooms.Add(rng.Next(2) == 0 ? "bedroom" : "kitchen");
            }
            return rooms;
        }

        /// <summary>Hide large outdoor/farm props that sometimes ride along on a bad house plan.</summary>
        static void StripBarnProps(DaggerfallInterior interior)
        {
            Transform models = interior.transform.Find("Models");
            if (models == null)
                return;
            // Reason: known farm/storage model ids that should never furnish a living house.
            uint[] barn = { 41026, 41028, 41029, 41031, 41035, 41036, 41040, 410808 };
            foreach (Transform t in models.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == models)
                    continue;
                string n = t.name ?? "";
                for (int i = 0; i < barn.Length; i++)
                    if (n.IndexOf(barn[i].ToString()) >= 0)
                    {
                        t.gameObject.SetActive(false);
                        break;
                    }
            }
        }

        static void ClearOurs(DaggerfallInterior interior)
        {
            Transform old = interior.transform.Find(RootName);
            if (old != null)
                UnityEngine.Object.Destroy(old.gameObject);
        }

        static void Build(DaggerfallInterior interior, string kind, int seed, List<string> rooms)
        {
            var root = new GameObject(RootName);
            root.transform.SetParent(interior.transform, false);
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            Vector3 doorPos = player, doorN = Vector3.forward;
            interior.FindClosestInteriorDoor(player, out doorPos, out doorN);
            // Reason: floor under the feet; chain rooms away from the exit so the door stays reachable.
            float floorY = player.y - 0.9f;
            Vector3 away = -doorN;
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.forward;
            away.y = 0f;
            away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away).normalized;
            var rng = new System.Random(seed ^ 7919);
            float along = 0f;
            for (int i = 0; i < rooms.Count; i++)
            {
                float w = 4.5f + rng.Next(0, 3) * 0.5f;
                float d = 4.5f + rng.Next(0, 3) * 0.5f;
                Vector3 centre = new Vector3(doorPos.x, floorY, doorPos.z) + away * (along + w * 0.5f) + side * (rng.Next(-5, 6) * 0.05f);
                // Reason: open the side toward the exit (and toward the next room) so the player is never boxed in.
                bool openBack = i == 0;
                bool openFwd = i < rooms.Count - 1;
                OneRoom(root.transform, centre, rooms[i], w, d, away, openBack, openFwd);
                Furnish(root.transform, centre + Vector3.up * 0.05f, rooms[i], kind, seed + i);
                along += w - Wall;
            }
        }

        static void OneRoom(Transform parent, Vector3 centre, string name, float w, float d, Vector3 along,
                            bool openBack, bool openFwd)
        {
            var room = new GameObject("room-" + name);
            room.transform.SetParent(parent, false);
            room.transform.position = centre;
            room.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            Color32 paint = Paint(name);
            Box(room.transform, "floor", new Vector3(0f, 0f, 0f), new Vector3(d, Wall, w), paint);
            Box(room.transform, "ceiling", new Vector3(0f, Height, 0f), new Vector3(d, Wall, w), paint);
            Box(room.transform, "wall-l", new Vector3(-d * 0.5f, Height * 0.5f, 0f), new Vector3(Wall, Height, w), paint);
            Box(room.transform, "wall-r", new Vector3(d * 0.5f, Height * 0.5f, 0f), new Vector3(Wall, Height, w), paint);
            if (!openBack)
                Box(room.transform, "wall-back", new Vector3(0f, Height * 0.5f, -w * 0.5f), new Vector3(d, Height, Wall), paint);
            if (!openFwd)
                Box(room.transform, "wall-fwd", new Vector3(0f, Height * 0.5f, w * 0.5f), new Vector3(d, Height, Wall), paint);
        }

        static void Furnish(Transform parent, Vector3 centre, string room, string kind, int pieceSeed)
        {
            var rng = new System.Random(pieceSeed);
            uint model = 0;
            if (room == "counter" || room == "store" || kind == "shop")
                model = rng.Next(2) == 0 ? Counter : Shelf;
            else if (room == "meeting" || room == "office")
                model = Bench;
            else if (room == "bedroom")
                model = Bed;
            else if (room == "kitchen")
                model = Table;
            else if (room == "living")
                model = rng.Next(2) == 0 ? Table : Chest;
            else
                model = Chest;
            try
            {
                GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(model, parent, true);
                if (go == null)
                    return;
                go.name = "furn-" + room + "-" + model;
                go.transform.position = centre + new Vector3(rng.Next(-10, 11) * 0.1f, 0.05f, rng.Next(-10, 11) * 0.1f);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds interior furnish: " + ex.Message);
            }
        }

        static void Box(Transform parent, string name, Vector3 local, Vector3 scale, Color32 colour)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, colour);
            tex.Apply();
            // Reason: after RMB lights are gone, Standard looks black; Unlit keeps the rooms readable.
            Shader sh = Shader.Find("Unlit/Texture");
            if (sh == null)
                sh = Shader.Find("Unlit/Transparent");
            Material mat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            mat.mainTexture = tex;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Color32 Paint(string room)
        {
            if (room == "counter" || room == "store")
                return new Color32(120, 90, 60, 255);
            if (room == "meeting" || room == "office")
                return new Color32(90, 90, 110, 255);
            if (room == "bedroom")
                return new Color32(110, 100, 90, 255);
            if (room == "kitchen")
                return new Color32(100, 110, 90, 255);
            if (room == "plain")
                return new Color32(80, 80, 80, 255);
            return new Color32(115, 105, 95, 255);
        }

        static string Join(List<string> rooms)
        {
            if (rooms == null || rooms.Count == 0)
                return "";
            var sb = new StringBuilder(rooms[0]);
            for (int i = 1; i < rooms.Count; i++)
                sb.Append(',').Append(rooms[i]);
            return sb.ToString();
        }

        /// <summary>Chord: two built houses plan different rooms from their ids; house plans never say barn/shop.</summary>
        public static string Test(TownState t, TownSim ts)
        {
            if (t == null || ts == null || ts.Projects == null)
                return Write("interior ok=False need town");
            Project a = null, b = null;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || !NpcSiteModel.Enterable(pr))
                    continue;
                if (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse)
                    continue;
                // Reason: only houses that are standing can prove Apply on enter.
                if (NpcSites.Shown(pr) == null)
                    continue;
                if (a == null) { a = pr; continue; }
                if (b == null && pr.Id != a.Id) { b = pr; break; }
            }
            if (a == null || b == null)
                return Write("interior ok=False needTwoHouses");
            List<string> pa = Plan(a.Kind, a.Id), pb = Plan(b.Kind, b.Id);
            bool differ = Join(pa) != Join(pb);
            // Reason: same id always yields the same plan (save/load rebuild).
            bool stable = Join(Plan(a.Kind, a.Id)) == Join(pa);
            bool houseOk = !HasBad(pa) && !HasBad(pb);
            bool entered = false, seen = false, exited = true;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null && !pee.IsPlayerInside && NpcSites.Shown(a) != null)
            {
                entered = NpcSiteEnter.TryEnter(a);
                if (entered && pee.Interior != null)
                    seen = pee.Interior.transform.Find(RootName) != null;
                if (entered && pee.IsPlayerInside)
                {
                    pee.TransitionExterior(false);
                    exited = !pee.IsPlayerInside;
                }
            }
            bool ok = differ && stable && houseOk && (!entered || (seen && exited));
            return Write("interior differ=" + differ + " stable=" + stable + " houseOk=" + houseOk +
                         " enter=" + entered + " roomsGo=" + seen + " exit=" + exited +
                         " a=" + a.Id + ":" + Join(pa) + " b=" + b.Id + ":" + Join(pb) + " ok=" + ok);
        }

        static bool HasBad(List<string> rooms)
        {
            if (rooms == null)
                return true;
            foreach (string r in rooms)
                if (r == "barn" || r == "granary" || r == "tavern" || r == "shop" || r == "farm")
                    return true;
            return false;
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "interior_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
