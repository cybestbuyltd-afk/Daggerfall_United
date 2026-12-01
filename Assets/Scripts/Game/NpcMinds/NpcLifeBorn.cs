// NPC Minds - one more "-npclife" check in the world (Request M): a child the town itself has - born there or placed
// by the game, NOT made for the check - is looked for at their own door at the hour the town's own rule says "play".
// The check walks up to that door, as a player would, and looks at what stands there.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcLifeBorn
    {
        static NpcProfile child;
        static Vector3 from, door;
        static bool moved;

        /// <summary>Step 1: the nearest child of the town's own who is past the cradle; noon by the town's own rule; walk to their door.</summary>
        public static bool Go()
        {
            child = null;
            moved = false;
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                if (loc == null || gm.PlayerEnterExit.IsPlayerInside)
                {
                    NpcLifeLive.Say("the check on a child of the town's own was NOT RUN - the player does not stand in the street");
                    return false;
                }
                DaggerfallStaticDoors[] collections = loc.StaticDoorCollections;
                Vector3 at = gm.PlayerObject.transform.position, outward = Vector3.forward;
                int children = 0, babies = 0, noDoor = 0;
                float best = float.MaxValue;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town))
                {
                    if (!NpcLifeStage.IsChild(p) || p.Status == "dead" || p.Name.StartsWith("Check "))
                        continue;
                    children++;
                    if (NpcLifeStage.IsBaby(p))
                    {
                        babies++;
                        continue;
                    }
                    Vector3 d, o;
                    if (p.Status != "home" || !NpcChildPlay.Door(p, collections, out d, out o))
                    {
                        noDoor++;
                        continue;
                    }
                    if (Vector3.Distance(d, at) >= best)
                        continue;
                    best = Vector3.Distance(d, at);
                    child = p;
                    door = d;
                    outward = o;
                }
                if (child == null)
                {
                    NpcLifeLive.Say("the check on a child of the town's own was NOT RUN - no child past the cradle has a door standing here (children of the town's own: " +
                                    children + ", babies: " + babies + ", away or without a standing door: " + noDoor + ")");
                    return false;
                }
                NpcLifeLive.SetClock(12, 0);
                // Reason: nothing is set by hand here - the town's own rule for the hour decides what the child does.
                NpcSchedule.Apply(child, NpcSimStore.Life(child), NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town), 12);
                from = at;
                string put = NpcLifeHouse.StandBefore(door, outward);
                moved = true;
                NpcLifeLive.Say("a child of the town's own: " + child.Name + " (" + child.Age + "), " +
                                (child.Key.Contains("|born|") ? "born in this town" : "placed in a house by the game") + ", home '" + child.HomeName +
                                "'" + (NpcChildPlay.BuiltHome(child) != null ? " (a house the town built)" : "") + ", " + (int)best +
                                " m from where the save stands; at noon the town's own rule says '" + (NpcSimStore.Life(child).Activity ?? "") +
                                "'; " + put);
                return true;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("a child of the town's own could be looked for", false, ex.ToString());
                return false;
            }
        }

        /// <summary>For the picture: where that child stands, or zero.</summary>
        public static Vector3 At()
        {
            StaticNPC n = child != null ? NpcLifeLive.BodyOf(child) : null;
            return n != null ? n.transform.position : Vector3.zero;
        }

        /// <summary>For the picture: a place six metres further out from the door than the child.</summary>
        public static Vector3 ViewFrom()
        {
            Vector3 at = At(), outward = at - door;
            outward.y = 0f;
            if (at == Vector3.zero || outward.sqrMagnitude < 0.01f)
                return Vector3.zero;
            return at + outward.normalized * 5f + Vector3.up * 1.5f;   // above the grass
        }

        /// <summary>Step 2, seconds later: what really stands by that door.</summary>
        public static void Check()
        {
            const string what = "a child of the town's own stands at play by their own door as their own picture";
            try
            {
                StaticNPC n = NpcLifeLive.BodyOf(child);
                Billboard b = n != null ? n.GetComponent<Billboard>() : null;
                NpcTarget t = n != null ? NpcTarget.FromStatic(n) : null;
                float far = n != null ? Vector3.Distance(new Vector3(n.transform.position.x, door.y, n.transform.position.z), door) : -1f;
                bool own = b != null && b.Summary.Archive == child.FlatArchive && b.Summary.Record == child.FlatRecord;
                bool childPicture = TextureReader.IsChildNPCTexture(child.FlatArchive, child.FlatRecord);
                bool ok = n != null && own && childPicture && n.IsChildNPC && t.Key == child.Key && t.Name == child.Name && t.Role == "Child" &&
                          far <= 9f && NpcChildPlay.Out().Contains(child.Key);
                NpcLifeLive.Check(what, ok, child.Name + " (" + child.Age + "): day says '" + (NpcSimStore.Life(child).Activity ?? "") + "', on record: " +
                                  NpcLook.Sig(child) + ", " + (n == null ? "nothing of them stands in the street (" + NpcChildPlay.Why(child) + "; the player stands " +
                                  (int)Vector3.Distance(GameManager.Instance.PlayerObject.transform.position, door) + " m from that door, " +
                                  (int)(GameManager.Instance.PlayerObject.transform.position.y - door.y) + " m above it)" :
                                  "stands as picture " + (b != null ? b.Summary.Archive + "_" + b.Summary.Record : "none") + " (their own: " + own +
                                  ", a child's: " + childPicture + "), " + (int)far + " m from their door, talked to as '" + t.Name + "', " + t.Role));
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(what, false, ex.ToString());
            }
        }

        /// <summary>Step 3: the player goes back to where the save stood and the hour to the evening of the other checks.</summary>
        public static void Back()
        {
            if (!moved)
                return;
            moved = false;
            GameManager.Instance.PlayerObject.transform.position = from;
            NpcLifeLive.SetClock(18, 0);
            if (child != null)
                NpcSchedule.Apply(child, NpcSimStore.Life(child), NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town), 18);
        }
    }
}
