// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-walkershot" on the command line saves pictures of one walking townsman from every
//                  side after a save is loaded (use with "-loadsave N"), then quits. Nothing is saved.

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-walkershot [archive]" (default 385, the first Breton townsman). Once the save is in, it takes a
    /// man of the street who wears that picture set, stands him in front of the view and saves pictures to "UiShots"
    /// in the game's data folder: walking seen from eight sides, four steps of the walk seen from the side, standing,
    /// and walking far away. The log says which picture file the game really drew him from.
    /// Reason: repainted townspeople (loose files in StreamingAssets\Textures) can be looked at in the real game,
    /// on a monitor, without anyone playing and without waiting for the right man to walk past.
    /// </summary>
    public class LaunchWalkerShot : MonoBehaviour
    {
        public const string Switch = "-walkershot";

        const float WalkDistance = 3.2f;   // near enough to judge the picture; his own motor is off, so he does not stop
        const float FarDistance = 14f;
        static readonly string[] sides = { "front", "front-a", "side-a", "back-a", "back", "back-b", "side-b", "front-b" };

        bool loaded;
        MobilePersonNPC man;
        float distance = WalkDistance;
        float turn;
        float skew;
        float yaw = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Walker Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchWalkerShot>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Shoot());
        }

        // The picture set asked for on the command line ("-walkershot 386"), 385 when none is given
        static int Archive()
        {
            return Number(Switch, 385);
        }

        // The whole number that follows a switch ("-walkerhour 16": the hour of the day for the pictures)
        static int Number(string name, int otherwise)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int number;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && int.TryParse(args[i + 1], out number))
                    return number;
            return otherwise;
        }

        // Race, sex and outfit of the townsman who wears a picture set (the lists of MobilePersonBillboard)
        static bool Wearer(int archive, out Races race, out Genders gender, out int outfit)
        {
            int[][] sets =
            {
                new int[] { 381, 382, 383, 384 }, new int[] { 395, 396, 397, 398 },   // Redguard men, women
                new int[] { 387, 388, 389, 390 }, new int[] { 392, 393, 451, 452 },   // Nord men, women
                new int[] { 385, 386, 391, 394 }, new int[] { 453, 454, 455, 456 },   // Breton men, women
            };
            Races[] races = { Races.Redguard, Races.Nord, Races.Breton };
            for (int s = 0; s < sets.Length; s++)
                for (int o = 0; o < sets[s].Length; o++)
                    if (sets[s][o] == archive)
                    {
                        race = races[s / 2];
                        gender = s % 2 == 0 ? Genders.Male : Genders.Female;
                        outfit = o;
                        return true;
                    }
            race = Races.Breton; gender = Genders.Male; outfit = 0;
            return false;
        }

        IEnumerator Shoot()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            int archive = Archive();
            Races race; Genders gender; int outfit;
            if (!Wearer(archive, out race, out gender, out outfit))
            {
                Debug.Log("Walker shot: FAIL - " + archive + " is not a picture set of walking townspeople.");
                Application.Quit();
                yield break;
            }

            // The town and its people need a moment after the load
            yield return new WaitForSecondsRealtime(12f);

            // A man of the street who already wears this picture set; the game gives a quarter of the men each outfit
            MobilePersonNPC any = null;
            for (int tries = 0; tries < 15 && man == null; tries++)
            {
                foreach (MobilePersonNPC npc in FindObjectsOfType<MobilePersonNPC>())
                {
                    if (npc.IsGuard || npc.Asset == null || !npc.gameObject.activeInHierarchy)
                        continue;
                    any = npc;
                    if (npc.Race == race && npc.Gender == gender && npc.PersonOutfitVariant == outfit)
                    {
                        man = npc;
                        break;
                    }
                }
                if (man == null)
                    yield return new WaitForSecondsRealtime(2f);
            }
            string who;
            if (man != null)
                who = "'" + man.NameNPC + "', who wears it in this town";
            else if (any != null)
            {
                // Reason: only the picture on this body is changed for the test (not its race, sex or outfit, which
                // NPC Minds reads), and the test window never writes a save
                man = any;
                man.Asset.SetPerson(race, gender, outfit, false, 0, man.PersonFaceRecordId);
                who = "'" + man.NameNPC + "', given this picture set for the test (nobody in the street wore it)";
            }
            else
            {
                Debug.Log("Walker shot: FAIL - nobody walks the street here, no picture taken.");
                Application.Quit();
                yield break;
            }

            // A free stretch of ground in front of the view
            Transform view = GameManager.Instance.MainCamera.transform;
            float best = -1, bestYaw = 0;
            for (int step = 0; step < 12; step++)
            {
                float y = step * 30f;
                RaycastHit hit;
                float free = Physics.Raycast(view.position, Quaternion.Euler(0, y, 0) * Vector3.forward, out hit, 30f) ? hit.distance : 30f;
                if (free > best) { best = free; bestYaw = y; }
                // Reason: the first open direction, not the longest - two runs then look the same way and
                // their pictures can be compared
                if (free >= 25f)
                    break;
            }
            // Noon and dry for the pictures (colours are judged in daylight); the clock is put back at the end
            int hour0 = DaggerfallUnity.Instance.WorldTime.Now.Hour, minute0 = DaggerfallUnity.Instance.WorldTime.Now.Minute;
            SetClock(Number("-walkerhour", 12), 0);
            GameManager.Instance.WeatherManager.ClearAllWeather();
            // Reason: meadow grass stands knee-high and hid the legs, which are what a walk is judged by
            foreach (Terrain terrain in Terrain.activeTerrains)
                terrain.detailObjectDistance = 0;
            // "-walkeryaw 90" looks east whatever stands there (0 north): the same view against the same sun
            yaw = Number("-walkeryaw", (int)bestYaw);
            GameManager.Instance.PlayerMouseLook.SetFacing(yaw, 0);
            // Reason: the mouse over the window kept turning the view in Update, the pictures of people turned
            // to that, and LateUpdate then turned the view back - so the people were photographed from the side
            GameManager.Instance.PlayerMouseLook.enabled = false;
            // "-walkerhead 3" shows that head (and its portrait number) instead of the one this man was given
            int forcedHead = Number("-walkerhead", -1);
            if (forcedHead >= 0)
            {
                int face = PeopleSprites.FaceBase(race, gender, outfit) + (forcedHead % PeopleSprites.HeadCount);
                man.PersonFaceRecordId = face;
                man.Asset.SetPerson(race, gender, outfit, false, forcedHead % PeopleSprites.HeadCount, face);
            }
            man.Motor.enabled = false;      // he keeps walking on the spot; LateUpdate holds him in front of the view
            man.Asset.IsIdle = false;
            yield return new WaitForSecondsRealtime(5f);    // the light and the sky follow the clock after a moment

            Texture drawn = man.Asset.GetComponent<MeshRenderer>().sharedMaterial.mainTexture;
            Vector3 size = man.Asset.GetSize();
            Debug.Log(string.Format("Walker shot: picture set {0} on {1}; drawn from a picture {2}x{3} px named '{4}'; he stands {5:0.00} m tall and {6:0.00} m wide; {7:0} m of free ground in front of the view; the view stands at {8} looking {9:0} degrees.",
                archive, who, drawn != null ? drawn.width : 0, drawn != null ? drawn.height : 0, drawn != null ? drawn.name : "none", size.y, size.x, best,
                GameManager.Instance.MainCamera.transform.position, yaw));

            for (int i = 0; i < sides.Length; i++)
            {
                turn = i * 45f;
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Save(folder, string.Format("walker-{0}-{1}-{2}.png", archive, i, sides[i]));
            }
            // Four pictures a quarter of a second apart: the four steps of the walk, seen from the side
            turn = 90f;
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 4; i++)
            {
                yield return Save(folder, string.Format("walker-{0}-step{1}.png", archive, i));
                yield return new WaitForSecondsRealtime(0.25f);
            }
            // The body turned half away from the view: shows how deep it is (a flat picture only gets narrower)
            turn = 0f;
            skew = 50f;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Save(folder, string.Format("walker-{0}-skew-front.png", archive));
            turn = 90f;
            skew = -50f;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Save(folder, string.Format("walker-{0}-skew-side.png", archive));
            skew = 0f;
            turn = 0f;
            man.Asset.IsIdle = true;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Save(folder, string.Format("walker-{0}-standing.png", archive));
            man.Asset.IsIdle = false;
            distance = FarDistance;
            turn = 45f;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Save(folder, string.Format("walker-{0}-far.png", archive));

            SetClock(hour0, minute0);
            Debug.Log("Walker shot: pictures saved to " + folder);
            Application.Quit();
        }

        static void SetClock(int hour, int minute)
        {
            DaggerfallWorkshop.Utility.DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            now.Hour = hour;
            now.Minute = minute;
            GameManager.Instance.PlayerEntity.LastGameMinutes = now.ToClassicDaggerfallTime();
        }

        IEnumerator Save(string folder, string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name));
            // What the picture shows, in numbers: how far the body is turned away from the view, its stretch, its mesh
            Transform body = man.Asset.transform;
            Vector3 toView = GameManager.Instance.MainCamera.transform.position - body.position;
            toView.y = 0;
            MeshFilter filter = man.Asset.GetComponent<MeshFilter>();
            Texture drawn = man.Asset.GetComponent<MeshRenderer>().sharedMaterial.mainTexture;
            Debug.Log(string.Format("Walker shot: {0} - turned {1:0} degrees from the view, stretch {2}, mesh '{3}' {4} vertices, picture {5} ({6}x{7})",
                name, Vector3.Angle(body.forward, toView), body.localScale, filter.sharedMesh.name, filter.sharedMesh.vertexCount,
                drawn != null ? Mathf.Abs(drawn.GetInstanceID()) : 0, drawn != null ? drawn.width : 0, drawn != null ? drawn.height : 0));
            yield return null;
        }

        // Reason: an unattended window gets no mouse, and the street would walk the man away; both are held here
        void LateUpdate()
        {
            if (yaw < 0 || man == null || !GameManager.HasInstance || !GameManager.Instance.MainCamera)
                return;
            Transform view = GameManager.Instance.MainCamera.transform;
            GameManager.Instance.PlayerObject.transform.eulerAngles = new Vector3(0, yaw, 0);
            // Reason: the view hangs under a follower that turns by itself; only its own world direction is sure
            view.rotation = Quaternion.Euler(0, yaw, 0);

            Vector3 ahead = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 spot = view.position + ahead * distance;
            float half = man.Asset.GetSize().y / 2f;
            // The ground under the spot; the body's middle is half its height above it (as the street does it).
            // Reason: his own body is in the way of a ray from above - taken for ground, he climbed it every frame
            float ground = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(spot + Vector3.up * 3f, Vector3.down, 14f))
                if (!hit.transform.IsChildOf(man.transform) && !hit.collider.isTrigger && hit.point.y > ground)
                    ground = hit.point.y;
            spot.y = ground > float.MinValue ? ground + half : GameManager.Instance.PlayerObject.transform.position.y;
            man.transform.position = spot;
            // Turn 0 faces the view; each further turn shows the next side
            man.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0, turn, 0) * -ahead);
            // His picture faced the view in its own Update; turning it here lasts for this frame only
            if (skew != 0)
                man.Asset.transform.Rotate(0, skew, 0, Space.World);
        }
    }
}
