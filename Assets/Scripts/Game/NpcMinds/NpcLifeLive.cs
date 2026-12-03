// NPC Minds - life checks in the world itself (Request M), run by "-npclife" after the checks on the copy: children
// really stand in the street by their door at play hours and go in again, a baby is never shown, a person shown by
// a body wears their own look every time, and a townsperson who fights keeps their own picture.
// The launcher calls the steps in order with some seconds between them, inside NpcChordSandbox.Begin/End.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcLifeLive
    {
        static readonly List<string> lines = new List<string>();
        static int fails;
        internal static NpcProfile girl, boy, baby, parent;
        static Vector3 door;
        static int hour0 = -1, minute0;
        internal static string region, town;

        internal static void Say(string line)
        {
            lines.Add(line);
        }

        internal static void Check(string what, bool ok, string detail)
        {
            if (!ok)
                fails++;
            lines.Add("check '" + what + "': " + (ok ? "PASS" : "FAIL") + " - " + detail);
        }

        // Reason: the player's own bookkeeping counts minutes forward only and throws every frame when the clock
        // is put back; a check that moves the hour moves that count with it.
        internal static void SetClock(int hour, int minute)
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            now.Hour = hour;
            now.Minute = minute;
            GameManager.Instance.PlayerEntity.LastGameMinutes = now.ToClassicDaggerfallTime();
        }

        public static string Result()
        {
            if (hour0 >= 0)
            {
                SetClock(hour0, minute0);
                hour0 = -1;
            }
            foreach (GameObject go in kept)
                if (go != null)
                    UnityEngine.Object.Destroy(go);
            kept.Clear();
            keptOf.Clear();
            keptKind.Clear();
            NpcChildPlay.Reset();
            lines.Add("Result: " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
            string text = string.Join("\n", lines.ToArray());
            lines.Clear();
            fails = 0;
            return text;
        }

        static NpcProfile Child(string name, string gender, int age)
        {
            NpcProfile c = NpcProfileStore.GetOrCreate(new NpcTarget
            {
                Key = region + "|" + town + "|born|" + name, Name = name, Race = "Breton", Gender = gender,
                Role = "Child", Town = town, Region = region, Place = town
            });
            c.Occupation = "child";
            c.Protected = true;
            c.Status = "home";
            c.Age = age;
            c.AgeDay = NpcWorldStore.Today();
            // Reason: as at a real birth (NpcFamily) - the child lives where the mother lives, under the same house name.
            c.HomeKey = parent.HomeKey;
            c.HomeName = parent.HomeName;
            NpcLook.Ensure(c);
            NpcSimStore.Life(c).Activity = "play";
            // Reason: a child is somebody's child - a youth who is no kin of the house is (rightly) given a house of
            // their own by the town the day they are grown, and the check would look for them in the wrong house.
            NpcProfileStore.SetRelation(c, "parent", parent.Name);
            NpcProfileStore.SetRelation(parent, "child", name);
            return c;
        }

        /// <summary>Step 1: two children and a baby of the nearest house are given a day that says "play", at noon.</summary>
        public static bool Setup(string r, string t)
        {
            region = r;
            town = t;
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                // Reason: which house is nearest changes from run to run (the town's built houses come up over the
                // first seconds), so the kind of house is chosen (NpcLifeHouse), not left to chance.
                int home;
                float best;
                TownSim sim = NpcSimStore.Town(region, town);
                if (!NpcLifeHouse.Pick(BuiltHouse, loc, sim, out home, out door, out best))
                {
                    lines.Add("the checks in the street were NOT RUN - " + NpcLifeHouse.Why);
                    return false;
                }
                Project site = NpcLifeHouse.Site;
                DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
                hour0 = now.Hour;
                minute0 = now.Minute;
                SetClock(12, 0);    // only for the check: the hour children play; put back in Result()
                homeKey = home;
                List<NpcProfile> residents = NpcProfileStore.AllInTown(region, town).FindAll(
                    p => p.Status != "dead" && !NpcLifeStage.IsChild(p) && !p.Key.Contains("|past") && NpcLifeHouse.Lives(p, home));
                if (residents.Count > 0)
                    parent = NpcHouseholds.Owner(residents, sim);
                else
                {
                    parent = NpcProfileStore.GetOrCreate(new NpcTarget
                    {
                        Key = region + "|" + town + "|987655|n2", Name = "Check Mother", Race = "Breton", Gender = "Female",
                        Role = "Townsperson", Town = town, Region = region, Place = town
                    });
                    parent.Occupation = "weaver";
                    parent.Status = "home";
                    parent.Age = 34;
                    parent.AgeDay = NpcWorldStore.Today();
                    // Reason: the family of a built house carries the borrowed plan's key and the house's own name.
                    parent.HomeKey = site != null ? site.TemplateKey : home;
                    parent.HomeName = site != null ? site.Name : "Check Mother's house";
                }
                girl = Child("Check Playgirl", "Female", 8);
                boy = Child("Check Playboy", "Male", 10);
                baby = Child("Check Cradlechild", "Male", 1);
                lines.Add("in the street: a door of " + (site != null ? "a house the town built (" + NpcLifeHouse.Why + ")" : "a house of the game's own") + " " + (int)best + " m away; " + girl.Name + " (8), " + boy.Name + " (10) and the baby " +
                          baby.Name + " (1) live there on the copy as the children of " + parent.Name +
                          (residents.Count > 0 ? ", who lives in that house" : " (made for the check: nobody lives in that house)") + "; the hour is set to noon");
                return true;
            }
            catch (Exception ex)
            {
                Check("the street checks could be set up", false, ex.ToString());
                return false;
            }
        }

        internal static StaticNPC BodyOf(NpcProfile p)
        {
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
                if (n != null && n.gameObject.activeInHierarchy && NpcBody.ProfileOf(n) == p)
                    return n;
            return null;
        }

        static string Standing(NpcProfile p, out bool ok)
        {
            StaticNPC n = BodyOf(p);
            ok = false;
            if (n == null)
                return p.Name + ": no picture stands in the street";
            Billboard b = n.GetComponent<Billboard>();
            NpcTarget t = NpcTarget.FromStatic(n);
            // Reason: a house can have a front and a back door; the child stands by one of them, whichever the check found first.
            Vector3 near = NearestDoor(n.transform.position);
            float far = Vector3.Distance(new Vector3(n.transform.position.x, near.y, n.transform.position.z), near);
            bool own = b != null && b.Summary.Archive == p.FlatArchive && b.Summary.Record == p.FlatRecord;
            bool childPicture = TextureReader.IsChildNPCTexture(p.FlatArchive, p.FlatRecord);
            ok = own && childPicture && n.IsChildNPC && t.Key == p.Key && t.Name == p.Name && t.Role == "Child" && far <= 9f;
            return p.Name + ": picture " + (b != null ? b.Summary.Archive + "_" + b.Summary.Record : "none") + " (their own: " + own +
                   ", a child's: " + childPicture + "), " + (int)far + " m from the door, talked to as '" + t.Name + "', " + t.Role;
        }

        /// <summary>The door of the check's house that lies nearest to a point.</summary>
        static Vector3 NearestDoor(Vector3 to)
        {
            Vector3 found = door;
            float best = float.MaxValue;
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (loc == null)
                return found;
            foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                foreach (StaticDoor d in collection.Doors)
                {
                    if (d.buildingKey != homeKey || d.doorType != DoorTypes.Building)
                        continue;
                    Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                    if (Vector3.Distance(pos, to) < best)
                    {
                        best = Vector3.Distance(pos, to);
                        found = pos;
                    }
                }
            }
            return found;
        }

        /// <summary>For a picture of the run: a place in the street six metres out from the children, looking back at them and their door.</summary>
        public static Vector3 PlayFrom()
        {
            Vector3 at = PlayAt();
            if (at == Vector3.zero)
                return at;
            Vector3 outward = at - NearestDoor(at);
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
                outward = Vector3.forward;
            return at + outward.normalized * 6f + Vector3.up * 0.4f;
        }

        /// <summary>For a picture of the run: where the children at play stand, or zero.</summary>
        public static Vector3 PlayAt()
        {
            StaticNPC g = girl != null ? BodyOf(girl) : null, b = boy != null ? BodyOf(boy) : null;
            if (g == null && b == null)
                return Vector3.zero;
            return g != null && b != null ? (g.transform.position + b.transform.position) * 0.5f : (g ?? b).transform.position;
        }

        // The check fighters stay, side by side, until Result().
        internal static int homeKey;
        /// <summary>The family of the check lives in a house the town built (true) or in one of the game's own (false).</summary>
        public static bool BuiltHouse;
        static readonly List<GameObject> kept = new List<GameObject>();
        static readonly List<NpcProfile> keptOf = new List<NpcProfile>();
        static readonly List<string> keptKind = new List<string>();

        /// <summary>Step 2, seconds later: the two children stand by their door as their own pictures; the baby does not.</summary>
        public static void CheckOut()
        {
            try
            {
                List<string> outNow = NpcChildPlay.Out();
                bool g, b;
                string gs = Standing(girl, out g), bs = Standing(boy, out b);
                bool stand = g && b && outNow.Contains(girl.Key) && outNow.Contains(boy.Key);
                // Reason: this check failed now and then with nothing to go on; a failed line names every condition.
                Check("children at play really stand in the street by their door", stand,
                      gs + "; " + bs + (stand ? "" : "; house " + homeKey + "; " + girl.Name + ": " + NpcChildPlay.Why(girl) +
                                                     "; " + boy.Name + ": " + NpcChildPlay.Why(boy)));
                Check("a baby is never shown", !outNow.Contains(baby.Key) && BodyOf(baby) == null && NpcLifeStage.IsBaby(baby),
                      baby.Name + " (" + baby.Age + "): stage=" + NpcLifeStage.Name(baby) + ", out=" + outNow.Contains(baby.Key) +
                      ", a body stands=" + (BodyOf(baby) != null));
                bool own;
                string kids = NpcLifeHouse.TownChildren(region, town, out own);
                Check("the town's own children are out when their day says play and their door is near, and only then", own, kids);
            }
            catch (Exception ex)
            {
                Check("children at play really stand in the street by their door", false, ex.ToString());
            }
        }

        /// <summary>Step 3: the hour goes on to evening and the children's day says home.</summary>
        public static void SendHome()
        {
            SetClock(18, DaggerfallUnity.Instance.WorldTime.Now.Minute);
            foreach (NpcProfile c in new[] { girl, boy, baby })
                if (c != null)
                    NpcSimStore.Life(c).Activity = "home";
        }

        /// <summary>Step 4, seconds later: nobody of them stands outside any more.</summary>
        public static void CheckIn()
        {
            try
            {
                List<string> outNow = NpcChildPlay.Out();
                bool gone = !outNow.Contains(girl.Key) && !outNow.Contains(boy.Key) && BodyOf(girl) == null && BodyOf(boy) == null;
                Check("when the day says home the children are in again", gone,
                      "out now: " + outNow.Count + "; pictures still standing: " + ((BodyOf(girl) != null ? 1 : 0) + (BodyOf(boy) != null ? 1 : 0)));
            }
            catch (Exception ex)
            {
                Check("when the day says home the children are in again", false, ex.ToString());
            }
        }

        /// <summary>Step 5: a body wears the person's own look every time; a fighter keeps the person's own picture.</summary>
        public static void Bodies()
        {
            try
            {
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                NpcProfile w = folk.Find(p => !NpcLifeStage.IsChild(p) && !NpcLook.HasFlat(p) && p.Status != "dead" && !NpcPlayerCouncil.IsPlayerKey(p.Key));
                var body = new NpcBody();
                if (w == null || !body.Ensure())
                    Check("a walking person's body wears their own look every time", false, "need a grown person without a standing picture");
                else
                {
                    body.Show(w, -5, null, 0);
                    string first = body.Npc.DisplayRace + "/outfit " + body.Npc.PersonOutfitVariant + "/face " + body.Npc.PersonFaceRecordId;
                    string kept = NpcLook.Sig(w);
                    body.Hide();
                    body.Show(w, -5, null, 0);
                    string second = body.Npc.DisplayRace + "/outfit " + body.Npc.PersonOutfitVariant + "/face " + body.Npc.PersonFaceRecordId;
                    bool same = first == second && body.Flat == null && body.Npc.PersonOutfitVariant == w.Outfit &&
                                body.Npc.PersonFaceRecordId == w.FaceRecord && NpcLook.Sig(w) == kept;
                    body.Hide();
                    Check("a walking person's body wears their own look every time", same,
                          w.Name + ": shown as " + first + ", hidden, shown again as " + second + "; on record: " + kept);
                    Fighter(w, "walking sprite");
                }

                // Someone the game draws as a standing picture is that picture wherever NPC Minds shows them.
                NpcProfile k = folk.Find(p => !NpcLifeStage.IsChild(p) && NpcLook.HasFlat(p) && p.Status != "dead");
                string whose = "one of the town";
                if (k == null)
                {
                    k = NpcProfileStore.GetOrCreate(new NpcTarget
                    {
                        Key = region + "|" + town + "|987654|n1", Name = "Check Keeper", Race = "Breton", Gender = "Male",
                        Role = "Townsperson", Town = town, Region = region, Place = town
                    });
                    k.Occupation = "merchant";
                    k.Status = "home";
                    k.FlatArchive = 182;
                    k.FlatRecord = 0;
                    whose = "made for the check (nobody of this town has been seen as a standing picture yet)";
                }
                body.Show(k, -5, null, 0);
                Billboard b = body.Flat != null ? body.Flat.GetComponent<Billboard>() : null;
                NpcTarget t = body.Flat != null ? NpcTarget.FromStatic(body.Flat) : null;
                bool picture = b != null && b.Summary.Archive == k.FlatArchive && b.Summary.Record == k.FlatRecord &&
                               !body.Npc.gameObject.activeSelf && t.Key == k.Key && t.Name == k.Name && t.Body && !body.WasKilled();
                StaticNPC was = body.Flat;
                body.Hide();
                Check("a person with a standing picture is shown as that picture, never as a walking sprite", picture && !NpcBody.IsFlatBody(was),
                      k.Name + " (" + whose + "): " + NpcLook.Sig(k) + ", shown as " + (b != null ? b.Summary.Archive + "_" + b.Summary.Record : "no picture") +
                      ", walking body hidden=" + !body.Npc.gameObject.activeSelf + ", talked to as '" + (t != null ? t.Name : "?") + "'");
                Fighter(k, "standing picture");
            }
            catch (Exception ex)
            {
                Check("bodies wear the person's own look", false, ex.ToString());
            }
        }

        static void Fighter(NpcProfile p, string kind)
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 at = player.position + player.forward * 4f + player.right * (kept.Count * 1.8f - 0.9f) + Vector3.up * 0.3f;
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(at, MobileTypes.Warrior, 1, MobileReactions.Hostile, null, true);
            if (gos == null || gos.Length == 0)
            {
                Check("a townsperson who fights keeps their own picture (" + kind + ")", false, "the game made no fighter");
                return;
            }
            GameObject go = gos[0];
            go.name = "NpcMinds Check Fighter";
            go.SetActive(true);
            NpcBrawlerLook.MatchGender(go, MobileTypes.Warrior, p);
            // Reason: the fighters stand side by side and peaceful for a second - what is drawn is judged at the end of
            // a later frame (Fighters), because the game's own rules have their say on the sprite in every frame.
            EnemyMotor motor = go.GetComponent<EnemyMotor>();
            if (motor != null)
                motor.IsHostile = false;
            kept.Add(go);
            keptOf.Add(p);
            keptKind.Add(kind);
        }

        /// <summary>Call at the end of a frame, a second after Bodies(): what is really drawn for each fighter.</summary>
        public static void Fighters()
        {
            for (int i = 0; i < kept.Count; i++)
            {
                GameObject go = kept[i];
                NpcProfile p = keptOf[i];
                string kind = keptKind[i];
                try
                {
                    Transform own = go != null ? go.transform.Find("NpcMinds Own Picture") : null;
                    MobileUnit unit = go != null ? go.GetComponentInChildren<MobileUnit>(true) : null;
                    MeshRenderer enemySprite = unit != null ? unit.GetComponent<MeshRenderer>() : null;
                    MeshRenderer ownSprite = own != null ? own.GetComponent<MeshRenderer>() : null;
                    Billboard flat = own != null ? own.GetComponent<Billboard>() : null;
                    bool right = NpcLook.HasFlat(p) ? flat != null && flat.Summary.Archive == p.FlatArchive && flat.Summary.Record == p.FlatRecord
                                                   : own != null && own.GetComponent<MobilePersonBillboard>() != null;
                    bool ok = NpcFighterLook.Wears(go) && right && ownSprite != null && ownSprite.enabled && enemySprite != null && !enemySprite.enabled;
                    Check("a townsperson who fights keeps their own picture (" + kind + ")", ok,
                          p.Name + " as a fighter, a second on: the warrior's sprite drawn=" + (enemySprite != null && enemySprite.enabled) +
                          ", their own " + kind + " drawn=" + (ownSprite != null && ownSprite.enabled) + ", it is theirs=" + right);
                }
                catch (Exception ex)
                {
                    Check("a townsperson who fights keeps their own picture (" + kind + ")", false, ex.ToString());
                }
            }
        }
    }
}
