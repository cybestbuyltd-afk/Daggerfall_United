// NPC Minds - people keep their looks. Daggerfall re-rolls a street walker's clothes and face every time the town
// is loaded, so a person the player knows would look like someone else each visit. The first look is remembered in
// their profile and any walker who is that person is dressed in it again.
// Daggerfall also recycles a walker who wanders 150 units off and re-rolls it as a stranger, so someone the player
// talked to would vanish for good; a re-rolled walker becomes a known person of this town who is not out already.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcLooks
    {
        const float CheckSeconds = 2f;
        const float RegularChance = 0.3f;     // a fresh walker who is a known person, when nobody known just left
        static float nextCheck;
        static bool hooked;
        static readonly List<string> justLeft = new List<string>();   // known people whose walker was just recycled
        const float NearbyRange = 15f, PendingSeconds = 120f, SettleSeconds = 4f;
        // Reason: Daggerfall saves no street walkers - known people standing by the player at save time come back on load.
        static readonly List<KeyValuePair<string, Vector3>> pending = new List<KeyValuePair<string, Vector3>>();
        // Reason: walkers spawned while the load still settles are recycled moments later; a saved neighbour put on
        // one of them vanished (seen three times on one load after a cold start).
        static float pendingUntil, pendingFrom;

        /// <summary>For the save: known people in the street near the player, as "key|dx|dy|dz" from the player.</summary>
        public static List<string> Nearby()
        {
            var list = new List<string>();
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEnterExit.IsPlayerInside)
                return list;
            Vector3 me = gm.PlayerObject.transform.position;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC w = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (w == null || w.IsGuard || NpcPartnerBody.IsBody(w) || string.IsNullOrEmpty(w.NameNPC))
                    continue;
                Vector3 d = w.transform.position - me;
                NpcProfile p = d.magnitude <= NearbyRange ? NpcProfileStore.FindByKey(NpcTarget.FromMobile(w).Key) : null;
                if (p == null)
                    continue;
                Keep(p, w);
                var c = System.Globalization.CultureInfo.InvariantCulture;
                list.Add(p.Key + "|" + d.x.ToString(c) + "|" + d.y.ToString(c) + "|" + d.z.ToString(c));
            }
            return list;
        }

        /// <summary>After a load: the people who stood by the player are waiting to be put back.</summary>
        public static void Restore(List<string> saved)
        {
            pending.Clear();
            if (saved == null)
                return;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            foreach (string s in saved)
            {
                string[] f = (s ?? "").Split('|');
                float x, y, z;
                if (f.Length >= 4 && float.TryParse(f[f.Length - 3], System.Globalization.NumberStyles.Float, c, out x) &&
                    float.TryParse(f[f.Length - 2], System.Globalization.NumberStyles.Float, c, out y) &&
                    float.TryParse(f[f.Length - 1], System.Globalization.NumberStyles.Float, c, out z))
                    pending.Add(new KeyValuePair<string, Vector3>(string.Join("|", f, 0, f.Length - 3), new Vector3(x, y, z)));
            }
            pendingUntil = Time.realtimeSinceStartup + PendingSeconds;
            pendingFrom = Time.realtimeSinceStartup + SettleSeconds;
        }

        // Reason: the engine's list of active walkers lags a frame, so one person could be put on several walkers at once.
        static readonly Dictionary<string, float> placedAt = new Dictionary<string, float>();
        const float PlacedSeconds = 5f;

        static bool JustPlaced(string key)
        {
            float t;
            return placedAt.TryGetValue(key, out t) && Time.realtimeSinceStartup - t < PlacedSeconds;
        }

        static bool Waiting(string key)
        {
            foreach (KeyValuePair<string, Vector3> kv in pending)
                if (kv.Key == key)
                    return true;
            return false;
        }

        /// <summary>A saved neighbour who can be put back on this walker (the offset is from the player), or null.</summary>
        static NpcProfile TakePending(HashSet<string> outNow, out Vector3 offset)
        {
            offset = Vector3.zero;
            if (Time.realtimeSinceStartup > pendingUntil)
                pending.Clear();
            if (Time.realtimeSinceStartup < pendingFrom)
                return null;
            for (int i = 0; i < pending.Count; i++)
            {
                NpcProfile p = NpcProfileStore.FindByKey(pending[i].Key);
                // Reason: someone who has since left town (errand, trip, caravan) is not put back beside the player.
                bool free = p != null && p.Outfit >= 0 && p.FaceRecord >= 0 && !NpcLook.HasFlat(p) && !outNow.Contains(p.Name) && !JustPlaced(p.Key) &&
                            (!SocietySim.IsAbsent(p) || p.Status == "with_player" || NpcPlan.IsMember(p.Key));
                if (p == null || free)
                {
                    offset = pending[i].Value;
                    pending.RemoveAt(i--);
                    if (free)
                        return p;
                }
            }
            return null;
        }

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            PopulationManager.OnMobileNPCDisable += item => Left(item.npc);
            PopulationManager.OnMobileNPCEnable += item => Returns(item.npc);
        }

        public static void Reset()
        {
            justLeft.Clear();
            pending.Clear();
            placedAt.Clear();
        }

        static void Left(MobilePersonNPC walker)
        {
            // Reason: this runs inside the engine's crowd loop - a throw there leaves the slot stuck and the crowd shrinks.
            try
            {
                if (walker == null || walker.IsGuard || NpcPartnerBody.IsBody(walker) || string.IsNullOrEmpty(walker.NameNPC))
                    return;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.FromMobile(walker).Key);
                if (p != null && Known(p) && !justLeft.Contains(p.Key))
                    justLeft.Add(p.Key);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds regulars: " + ex.Message);
            }
        }

        /// <summary>Talked to, has a remembered look, and is free to be out in the street.</summary>
        static bool Known(NpcProfile p)
        {
            return p.TimesMet > 0 && p.Outfit >= 0 && p.FaceRecord >= 0 && p.Status == "home" && !p.Key.Contains("|past") &&
                   p.Key.Contains("|street|") && string.IsNullOrEmpty(p.Bond);
        }

        static void Returns(MobilePersonNPC walker)
        {
            Returns(walker, false);
        }

        static void Returns(MobilePersonNPC walker, bool onlySaved)
        {
            try
            {
                if (walker == null || walker.IsGuard || NpcPartnerBody.IsBody(walker))
                    return;
                Vector3 offset;
                bool placed;
                NpcProfile p = PickRegular(walker, onlySaved, out offset, out placed);
                if (p == null)
                    return;
                Races race;
                Genders gender;
                if (!TryEnum(p.Race, out race) || !TryEnum(p.Gender, out gender))
                    return;
                walker.genderToBeSet = gender;
                walker.raceToBeSet = SpriteRace(p, race);
                walker.outfitVariantToBeSet = p.Outfit;
                walker.ApplyPersonSettingsViaInspector();
                walker.NameNPC = p.Name;
                walker.PersonFaceRecordId = p.FaceRecord;
                justLeft.Remove(p.Key);
                placedAt[p.Key] = Time.realtimeSinceStartup;
                if (placed && walker.Motor != null)
                {
                    walker.Motor.transform.position = GameManager.Instance.PlayerObject.transform.position + offset;
                    DaggerfallWorkshop.Utility.GameObjectHelper.AlignBillboardToGround(walker.Motor.gameObject, new Vector2(0, 2f));
                    walker.Motor.InitMotor();
                }
                // Reason: the engine lifted the billboard for the old sprite's height; the new sprite needs its own.
                if (walker.Asset != null)
                {
                    walker.Asset.transform.localPosition = Vector3.zero;
                    Vector2 size = walker.Asset.GetSize();
                    if (Mathf.Abs(size.y - 2f) > 0.1f)
                        walker.Asset.transform.Translate(0, (size.y - 2f) * 0.52f, 0);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds regulars: " + ex.Message);
            }
        }

        static NpcProfile PickRegular(MobilePersonNPC walker, bool onlySaved, out Vector3 offset, out bool placed)
        {
            offset = Vector3.zero;
            placed = false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return null;
            var outNow = new HashSet<string>();
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC other = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (other != null && other != walker && !string.IsNullOrEmpty(other.NameNPC))
                    outNow.Add(other.NameNPC);
            }
            NpcProfile saved = pending.Count > 0 ? TakePending(outNow, out offset) : null;
            if (saved != null || onlySaved)
            {
                placed = saved != null;
                return saved;
            }
            string prefix = gps.CurrentRegionName + "|" + gps.CurrentLocation.Name + "|street|";
            // Reason: someone who just walked off, or whose task is open, comes back first so the player can find them.
            NpcProfile best = null;
            var others = new List<NpcProfile>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                // Reason: someone waiting to be put back at their saved spot must not turn up on a random walker first
                // (a plan owner was put on three walkers at once and none of them stood by the player).
                if (!p.Key.StartsWith(prefix) || !Known(p) || outNow.Contains(p.Name) || Waiting(p.Key) || JustPlaced(p.Key))
                    continue;
                if (justLeft.Contains(p.Key) || NpcPlan.Of(p.Key) != null)
                    best = best ?? p;
                else
                    others.Add(p);
            }
            if (best != null)
                return best;
            return others.Count > 0 && UnityEngine.Random.value < RegularChance ? others[UnityEngine.Random.Range(0, others.Count)] : null;
        }

        /// <summary>The race whose sprite this person wears: the saved one, else the given race.</summary>
        public static Races SpriteRace(NpcProfile p, Races fallback)
        {
            Races r;
            return p != null && TryEnum(p.LookRace, out r) ? r : fallback;
        }

        static bool TryEnum<T>(string s, out T value) where T : struct
        {
            value = default(T);
            return !string.IsNullOrEmpty(s) && System.Enum.TryParse(s.Replace(" ", ""), true, out value) && System.Enum.IsDefined(typeof(T), value);
        }

        /// <summary>The first time: remember how they look. Later: put the remembered look back on the walker.</summary>
        public static void Keep(NpcProfile p, MobilePersonNPC walker)
        {
            if (p == null || walker == null || walker.IsGuard || NpcPartnerBody.IsBody(walker))
                return;
            // Reason: Request M - what is not yet known of their look is taken from the walker; what is known stays.
            NpcLook.Seen(p, walker);
            if (p.Outfit < 0 || NpcLook.HasFlat(p))
                return;
            if (walker.PersonOutfitVariant != p.Outfit || (p.FaceRecord >= 0 && walker.PersonFaceRecordId != p.FaceRecord) ||
                walker.DisplayRace.ToString() != p.LookRace)
                Dress(walker, p);
        }

        static void Dress(MobilePersonNPC walker, NpcProfile p)
        {
            // Reason: re-dressing also rolls a new name; the walker must stay the person it is.
            string name = walker.NameNPC;
            walker.raceToBeSet = SpriteRace(p, walker.Race);
            walker.genderToBeSet = walker.Gender;
            walker.outfitVariantToBeSet = p.Outfit;
            try
            {
                walker.ApplyPersonSettingsViaInspector();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds looks: " + ex.Message);
            }
            walker.NameNPC = name;
            if (p.FaceRecord >= 0)
                walker.PersonFaceRecordId = p.FaceRecord;
            else
                p.FaceRecord = walker.PersonFaceRecordId;
        }

        /// <summary>Every few seconds: walkers in view who are people the player knows wear their own look.</summary>
        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerEnterExit.IsPlayerInside)
                return;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy)
                    continue;
                MobilePersonNPC walker = go.GetComponent<MobilePersonNPC>();
                if (walker == null || walker.IsGuard || string.IsNullOrEmpty(walker.NameNPC) || NpcPartnerBody.IsBody(walker))
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.FromMobile(walker).Key);
                if (p != null && p.Outfit >= 0 && p.FaceRecord >= 0)
                    Keep(p, walker);
                // Reason: walkers the town spawned before the save data came back are strangers; the saved neighbours take their place.
                // The town's life gives most street names a profile, so "never met" counts as a stranger too - after a cold start
                // the person the player stood with was otherwise never put back.
                // Reason: Request M - a walker the player is looking at never turns into somebody else; one out of sight does.
                else if (pending.Count > 0 && (p == null || p.TimesMet == 0) && walker.Motor != null &&
                         !WorldPresence.InView(walker.Motor.transform.position))
                    Returns(walker, true);
            }
        }
    }
}
