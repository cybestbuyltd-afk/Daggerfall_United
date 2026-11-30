// NPC Minds - one visible townsperson driven by NPC Minds (a date, someone out with the player, a partner at home,
// a plan member waiting at the meeting place, a tavern regular). NpcPartnerBody keeps a few of these and decides
// who stands where.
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
        const int Outfits = 4;
        const float WalkSpeed = 3.2f, KeepDistance = 2.2f, CatchUpDistance = 18f;

        public GameObject Go;
        public MobilePersonNPC Npc;
        public string Key;
        public bool Shown;
        bool murderBefore;                    // a murder was already on record when this body appeared
        public int Scene = -2;

        /// <summary>Reason: the body is never destroyed, because the walker script it comes with throws when destroyed
        /// without a town grid. The motor stays disabled (NPC Minds moves the body), so no grid is needed either.</summary>
        public bool Ensure()
        {
            if (Go == null)
            {
                MobilePersonMotor prefab = DaggerfallUnity.Instance.Option_MobileNPCPrefab;
                if (prefab == null || NpcMindsMod.Instance == null)
                    return false;
                Go = GameObjectHelper.InstantiatePrefab(prefab.gameObject, "NpcMinds Body", NpcMindsMod.Instance.transform, Vector3.zero);
                Go.SetActive(false);
                Npc = Go.GetComponent<MobilePersonNPC>();
                MobilePersonMotor motor = Go.GetComponent<MobilePersonMotor>();
                Npc.Motor = motor;
                Npc.Asset = motor.MobileAsset;
                motor.enabled = false;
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
            // Reason: the body indoors wears the very sprite they wear in the street, not one picked from their story race.
            Npc.raceToBeSet = NpcLooks.SpriteRace(p, DisplayRace(p.Race));
            Npc.genderToBeSet = p.Gender == "Male" ? Genders.Male : Genders.Female;
            if (p.Outfit < 0)
                p.Outfit = (p.Key.GetHashCode() & 0x7fffffff) % Outfits;
            Npc.outfitVariantToBeSet = p.Outfit;
            Go.SetActive(true);
            Npc.ApplyPersonSettingsViaInspector();
            Npc.NameNPC = p.Name;
            if (p.FaceRecord >= 0)
                Npc.PersonFaceRecordId = p.FaceRecord;
            else
                p.FaceRecord = Npc.PersonFaceRecordId;
            Npc.IsGuard = false;

            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 beside = player.position + player.forward * (1.6f + slot * 0.4f) + player.right * (slot == 0 ? 0f : slot % 2 == 1 ? 1.4f : -1.4f);
            Place(at.HasValue && Vector3.Distance(at.Value, player.position) < CatchUpDistance ? at.Value : beside);
            Shown = true;
            murderBefore = GameManager.Instance.PlayerEntity.CrimeCommitted == PlayerEntity.Crimes.Murder;
        }

        /// <summary>True only for a real kill: vanilla sets the civilian's health to 0 and records Murder when struck down.</summary>
        public bool WasKilled()
        {
            DaggerfallEntityBehaviour e = Go != null ? Go.GetComponent<DaggerfallEntityBehaviour>() : null;
            if (e != null && e.Entity != null && e.Entity.CurrentHealth <= 0)
                return true;
            // Reason: a murder from before this body appeared (someone else, earlier) says nothing about them.
            return !murderBefore && GameManager.Instance.PlayerEntity.CrimeCommitted == PlayerEntity.Crimes.Murder;
        }

        public void Hide()
        {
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
                GameObjectHelper.AlignBillboardToGround(Go, new Vector2(0, 2f), 3f);
                if (way.sqrMagnitude > 0.0001f)
                    to = way;
                walking = true;
            }
            if (Npc.Asset != null)
                Npc.Asset.IsIdle = !walking;
            if (distance > 0.01f)
                Go.transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        /// <summary>Stands still and turns to the player when they come near.</summary>
        public void Idle()
        {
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
            GameObjectHelper.AlignBillboardToGround(Go, new Vector2(0, 2f), 3f);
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
