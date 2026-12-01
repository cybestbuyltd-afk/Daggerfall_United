// NPC Minds - one visible townsperson driven by NPC Minds (a date, someone out with the player, a partner at home,
// a plan member waiting at the meeting place, a tavern regular, a child of the house). NpcPartnerBody keeps a few of
// these and decides who stands where. The body wears the person's own look (NpcLook): the game's walking townsperson
// for people who walk, or - for someone the game draws as a standing picture, and for children - that very picture.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class NpcBody
    {
        const float WalkSpeed = 3.2f, KeepDistance = 2.2f, CatchUpDistance = 18f;
        const int ChildrenFaction = 514;

        public GameObject Go;                 // what stands there now: the walking body, or the person's own picture
        public MobilePersonNPC Npc;           // the walking body (kept for good; inactive while a picture stands)
        public StaticNPC Flat;                // the picture, while one stands
        public string Key;
        public bool Shown;
        bool murderBefore;                    // a murder was already on record when this body appeared
        public int Scene = -2;
        GameObject walker;
        float height = 2f;
        static readonly System.Collections.Generic.Dictionary<StaticNPC, NpcBody> flats = new System.Collections.Generic.Dictionary<StaticNPC, NpcBody>();

        /// <summary>True for a picture NPC Minds put up for one of its people (not a flat of the game's own layout).</summary>
        public static bool IsFlatBody(StaticNPC npc)
        {
            return npc != null && flats.ContainsKey(npc);
        }

        /// <summary>The person a picture body stands for, or null.</summary>
        public static NpcProfile ProfileOf(StaticNPC npc)
        {
            NpcBody b;
            return npc != null && flats.TryGetValue(npc, out b) && b.Key != null ? NpcProfileStore.FindByKey(b.Key) : null;
        }

        /// <summary>The name the room knows this standing figure by: the person's own, not the one the game would roll for a stock flat.</summary>
        public static string NameOf(StaticNPC npc)
        {
            NpcProfile p = ProfileOf(npc);
            return p != null ? p.Name : npc.DisplayName;
        }

        /// <summary>Reason: the body is never destroyed, because the walker script it comes with throws when destroyed
        /// without a town grid. The motor stays disabled (NPC Minds moves the body), so no grid is needed either.</summary>
        public bool Ensure()
        {
            if (walker == null)
            {
                MobilePersonMotor prefab = DaggerfallUnity.Instance.Option_MobileNPCPrefab;
                if (prefab == null || NpcMindsMod.Instance == null)
                    return false;
                walker = GameObjectHelper.InstantiatePrefab(prefab.gameObject, "NpcMinds Body", NpcMindsMod.Instance.transform, Vector3.zero);
                walker.SetActive(false);
                Npc = walker.GetComponent<MobilePersonNPC>();
                MobilePersonMotor motor = walker.GetComponent<MobilePersonMotor>();
                Npc.Motor = motor;
                Npc.Asset = motor.MobileAsset;
                motor.enabled = false;
                Go = walker;
            }
            CityNavigation nav = CurrentNav();
            if (nav != null)
                Npc.Motor.cityNavigation = nav;
            return Npc != null;
        }

        /// <summary>Dresses the body as this person and puts it at the spot (or beside the player, slot = place in line).</summary>
        public void Show(NpcProfile p, int scene, Vector3? at, int slot)
        {
            Key = p.Key;
            Scene = scene;
            NpcLook.Ensure(p);
            DropFlat();
            // Reason: a child is never drawn as a grown walking sprite; without their own picture nothing is put up.
            if (NpcLifeStage.IsChild(p) && !NpcLook.HasFlat(p))
            {
                Hide();
                return;
            }
            if (NpcLook.HasFlat(p))
                ShowFlat(p);
            else
                ShowWalker(p);

            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 beside = player.position + player.forward * (1.6f + slot * 0.4f) + player.right * (slot == 0 ? 0f : slot % 2 == 1 ? 1.4f : -1.4f);
            Place(at.HasValue && Vector3.Distance(at.Value, player.position) < CatchUpDistance ? at.Value : beside);
            Shown = true;
            murderBefore = GameManager.Instance.PlayerEntity.CrimeCommitted == PlayerEntity.Crimes.Murder;
        }

        /// <summary>Puts the body at a spot of its own in the world (a child at play by their door), not beside the player.</summary>
        public void ShowAt(NpcProfile p, int scene, Vector3 at)
        {
            Show(p, scene, null, 0);
            Go.transform.position = at + Vector3.up * 0.5f;
            GameObjectHelper.AlignBillboardToGround(Go, new Vector2(0, height), 5f);
        }

        void ShowWalker(NpcProfile p)
        {
            // Reason: the body indoors wears the very sprite they wear in the street, not one picked from their story race.
            Npc.raceToBeSet = NpcLooks.SpriteRace(p, DisplayRace(p.Race));
            Npc.genderToBeSet = p.Gender == "Male" ? Genders.Male : Genders.Female;
            Npc.outfitVariantToBeSet = p.Outfit;
            Go = walker;
            Go.SetActive(true);
            Npc.ApplyPersonSettingsViaInspector();
            Npc.NameNPC = p.Name;
            if (p.FaceRecord >= 0)
                Npc.PersonFaceRecordId = p.FaceRecord;
            else
                p.FaceRecord = Npc.PersonFaceRecordId;
            Npc.IsGuard = false;
            height = 2f;
        }

        /// <summary>
        /// Puts up the person's own picture, as the game does for the people of its houses: a flat that can be talked
        /// to and that no blade can strike. Reason: a shopkeeper or a child shown as a walking sprite would be another
        /// body than the one the player knows them by (Request M: a person's picture is never replaced).
        /// </summary>
        void ShowFlat(NpcProfile p)
        {
            walker.SetActive(false);
            Go = GameObjectHelper.CreateDaggerfallBillboardGameObject(p.FlatArchive, p.FlatRecord, NpcMindsMod.Instance.transform);
            Go.name = "NpcMinds Picture Body";
            Flat = Go.AddComponent<StaticNPC>();
            // Reason: the children's faction makes the game treat the flat as a child (no quest offers, a child's greeting).
            Flat.SetLayoutData(NpcLook.FlatHash(p), p.Gender == "Male" ? Genders.Male : Genders.Female,
                               NpcLifeStage.IsChild(p) ? ChildrenFaction : 0, -1);
            flats[Flat] = this;
            Billboard b = Go.GetComponent<Billboard>();
            height = b != null && b.Summary.Size.y > 0.1f ? b.Summary.Size.y : 2f;
        }

        void DropFlat()
        {
            if (Flat != null)
            {
                flats.Remove(Flat);
                UnityEngine.Object.Destroy(Flat.gameObject);
            }
            Flat = null;
            Go = walker;
        }

        /// <summary>True only for a real kill: vanilla sets the civilian's health to 0 and records Murder when struck down.</summary>
        public bool WasKilled()
        {
            if (Flat != null)
                return false;   // a picture cannot be struck down
            DaggerfallEntityBehaviour e = Go != null ? Go.GetComponent<DaggerfallEntityBehaviour>() : null;
            if (e != null && e.Entity != null && e.Entity.CurrentHealth <= 0)
                return true;
            // Reason: a murder from before this body appeared (someone else, earlier) says nothing about them.
            return !murderBefore && GameManager.Instance.PlayerEntity.CrimeCommitted == PlayerEntity.Crimes.Murder;
        }

        public void Hide()
        {
            DropFlat();
            if (Go != null && Go.activeSelf)
                Go.SetActive(false);
            Shown = false;
            Key = null;
        }

        /// <summary>Walks behind the player along their own footsteps.</summary>
        public void Follow()
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            NpcPlanParty.NoBlock(Go);
            Vector3 to = player.position - Go.transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            bool walking = false;
            if (distance > CatchUpDistance)
            {
                Place(player.position - player.forward * 1.2f + player.right * 1.4f);
                NpcTrail.Clear();
            }
            else if (distance > KeepDistance)
            {
                // Reason: walking straight at the player goes through walls; the player's own footsteps never do.
                Vector3 goal = NpcTrail.NextPoint(Go.transform.position, player.position);
                Vector3 way = goal - Go.transform.position;
                way.y = 0f;
                float stepLength = Mathf.Min(goal == player.position ? distance - KeepDistance : way.magnitude, WalkSpeed * Time.deltaTime);
                Vector3 step = way.sqrMagnitude > 0.0001f ? way.normalized * stepLength : Vector3.zero;
                Go.transform.position = new Vector3(Go.transform.position.x + step.x, player.position.y, Go.transform.position.z + step.z);
                GameObjectHelper.AlignBillboardToGround(Go, new Vector2(0, height), 3f);
                if (way.sqrMagnitude > 0.0001f)
                    to = way;
                walking = true;
            }
            if (Flat != null)
                return;   // a picture turns to the viewer by itself
            if (Npc.Asset != null)
                Npc.Asset.IsIdle = !walking;
            if (distance > 0.01f)
                Go.transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        /// <summary>Stands still and turns to the player when they come near.</summary>
        public void Idle()
        {
            if (Flat != null)
                return;
            if (Npc.Asset != null)
                Npc.Asset.IsIdle = true;
            Vector3 to = GameManager.Instance.PlayerObject.transform.position - Go.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f && to.magnitude < 8f)
                Go.transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        void Place(Vector3 pos)
        {
            Go.transform.position = new Vector3(pos.x, GameManager.Instance.PlayerObject.transform.position.y, pos.z);
            GameObjectHelper.AlignBillboardToGround(Go, new Vector2(0, height), 3f);
        }

        static CityNavigation CurrentNav()
        {
            GameObject loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject != null
                ? GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject.gameObject : null;
            return loc != null ? loc.GetComponent<CityNavigation>() : null;
        }

        static Races DisplayRace(string race)
        {
            if (race == "Redguard") return Races.Redguard;
            if (race == "Nord") return Races.Nord;
            return Races.Breton;
        }
    }
}
