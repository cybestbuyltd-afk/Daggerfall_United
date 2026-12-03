// NPC Minds - a townsperson who fights keeps their own picture (Request M). The game can only make a fighter out of
// one of its class enemies (a warrior, a mage ...), which is another sprite than the person the player knows. The
// enemy stays as the thing that moves, strikes and takes blows, but its own sprite is switched off and the person's
// look - their walking sprite, or their standing picture - is drawn in its place.
using System;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcFighterLook
    {
        const string PictureName = "NpcMinds Own Picture";

        /// <summary>Call after the enemy was set up. Does nothing for a fighter that stands for no known person.</summary>
        public static void Wear(GameObject fighter, NpcProfile p)
        {
            if (fighter == null || p == null || string.IsNullOrEmpty(p.Key))
                return;
            // Reason: a click hits this body, not the picture. The talk must know which person it is.
            NpcFighterWho who = fighter.GetComponent<NpcFighterWho>() ?? fighter.AddComponent<NpcFighterWho>();
            who.Key = p.Key;
            try
            {
                MobileUnit unit = fighter.GetComponentInChildren<MobileUnit>(true);
                if (unit == null)
                    return;
                NpcLook.Ensure(p);
                Transform old = fighter.transform.Find(PictureName);
                if (old != null)
                    UnityEngine.Object.Destroy(old.gameObject);
                GameObject go;
                float height;
                if (NpcLook.HasFlat(p))
                {
                    go = GameObjectHelper.CreateDaggerfallBillboardGameObject(p.FlatArchive, p.FlatRecord, fighter.transform);
                    // Reason: the fighter's own collider takes the blows; a second one on the picture would be talked to as a flat.
                    Collider c = go.GetComponent<Collider>();
                    if (c != null)
                        UnityEngine.Object.Destroy(c);
                    Billboard b = go.GetComponent<Billboard>();
                    height = b != null && b.Summary.Size.y > 0.1f ? b.Summary.Size.y : 2f;
                }
                else
                {
                    go = new GameObject();
                    go.transform.SetParent(fighter.transform, false);
                    MobilePersonBillboard picture = go.AddComponent<MobilePersonBillboard>();
                    Races race = NpcLooks.SpriteRace(p, Races.Breton);
                    picture.SetPerson(race, p.Gender == "Male" ? Genders.Male : Genders.Female, p.Outfit, false, 0, p.FaceRecord);
                    picture.IsIdle = false;
                    height = picture.GetSize().y;
                }
                go.name = PictureName;
                // Reason: both sprites are centred on their own middle; the feet must stand where the enemy's feet stood.
                go.transform.localPosition = new Vector3(0, (height - unit.GetSize().y) * 0.5f, 0);
                MeshRenderer enemy = unit.GetComponent<MeshRenderer>();
                if (enemy != null)
                    enemy.enabled = false;
                // Reason: the game switches the enemy's sprite back on every frame; NpcOwnPicture keeps it off.
                NpcOwnPicture keep = fighter.GetComponent<NpcOwnPicture>() ?? fighter.AddComponent<NpcOwnPicture>();
                keep.Enemy = enemy;
                keep.Own = go.GetComponent<MeshRenderer>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds fighter picture: " + ex.Message);
            }
        }

        /// <summary>True when this fighter shows a person's own picture instead of the class enemy's sprite (for the checks).</summary>
        public static bool Wears(GameObject fighter)
        {
            if (fighter == null || fighter.transform.Find(PictureName) == null)
                return false;
            NpcOwnPicture keep = fighter.GetComponent<NpcOwnPicture>();
            return keep != null && keep.Enemy != null && keep.Own != null;
        }
    }
}
