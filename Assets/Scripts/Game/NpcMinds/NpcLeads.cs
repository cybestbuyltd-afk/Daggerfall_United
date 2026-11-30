// NPC Minds - rumours about dungeons are true. A lead ("treasure lies deep in Castle Masterwing", "orcs went into the
// old mine") is saved with the world; the first time the player enters that dungeon the treasure is really in its
// farthest treasure pile and the creatures are really inside. Finding the treasure goes into the town's record.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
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
    public static class NpcLeads
    {
        public const string Treasure = "treasure", Foes = "foes";
        // Reason: F-loot-first-open — waiting 2s left piles empty on first activate; fill as soon as piles exist.
        const float SettleSeconds = 0.15f;
        const float FoundDistance = 2.5f;

        static string appliedIn;
        static float enteredAt = -1f;
        static DaggerfallLoot treasurePile;
        static int treasureItems = -1;          // items in the pile when placed; -1 = no pile out
        static string treasureLead;

        /// <summary>Saves a lead about a real dungeon. Returns false when the same lead is already open.</summary>
        public static bool Add(NpcProfile teller, NpcWorldPlaces.Place place, string kind, MobileTypes type, int count)
        {
            if (teller == null || place == null)
                return false;
            List<string> leads = NpcWorldStore.World.Leads;
            string head = teller.Region + "|" + place.Name + "|" + kind + "|";
            foreach (string l in leads)
                if (l.StartsWith(head) && l.EndsWith("|open"))
                    return false;
            leads.Add(head + (int)type + "|" + count + "|" + teller.Name + "|" + teller.Town + "|" + NpcWorldStore.Today() + "|open");
            NpcWorldStore.Save();
            return true;
        }

        /// <summary>The creatures that fit a dungeon of this kind - what an NPC would really see go in there.</summary>
        public static void FoesFor(string dungeonKind, out MobileTypes type, out string label, out int count)
        {
            string k = dungeonKind ?? "";
            type = MobileTypes.Rat; label = "giant rats"; count = 3;
            if (k.Contains("orc")) { type = MobileTypes.Orc; label = "orcs"; count = 3; }
            else if (k.Contains("crypt") || k.Contains("cemetery") || k.Contains("graveyard")) { type = MobileTypes.SkeletalWarrior; label = "skeletons"; count = 2; }
            else if (k.Contains("cave")) { type = MobileTypes.GiantBat; label = "giant bats"; count = 3; }
            else if (k.Contains("spider")) { type = MobileTypes.Spider; label = "giant spiders"; count = 3; }
            else if (k.Contains("scorpion")) { type = MobileTypes.GiantScorpion; label = "giant scorpions"; count = 2; }
            else if (k.Contains("harpy")) { type = MobileTypes.Harpy; label = "harpies"; count = 2; }
            else if (k.Contains("human") || k.Contains("barbarian") || k.Contains("prison")) { type = MobileTypes.Rogue; label = "bandits"; count = 3; }
            else if (k.Contains("vampire") || k.Contains("ruined") || k.Contains("temple")) { type = MobileTypes.Ghost; label = "ghosts"; count = 2; }
            else if (k.Contains("coven") || k.Contains("laboratory")) { type = MobileTypes.Imp; label = "imps"; count = 2; }
            else if (k.Contains("giant")) { type = MobileTypes.Giant; label = "a giant"; count = 1; }
            else if (k.Contains("dragon")) { type = MobileTypes.Dragonling; label = "a dragonling"; count = 1; }
        }

        /// <summary>Makes the leads of the dungeon the player just entered real, and notices when the treasure is found.</summary>
        public static void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerEnterExit == null || !gm.PlayerEnterExit.IsPlayerInsideDungeon || !gm.PlayerGPS.CurrentLocation.Loaded)
            {
                appliedIn = null;
                enteredAt = -1f;
                treasurePile = null;
                treasureItems = -1;
                return;
            }
            string here = gm.PlayerGPS.CurrentLocation.Name;
            if (appliedIn != here)
            {
                // Reason: rooms/piles appear a beat after the transition; fill the moment a pile exists (or after settle).
                if (enteredAt < 0f)
                    enteredAt = Time.realtimeSinceStartup;
                bool piles = HasTreasurePile();
                if (!piles && Time.realtimeSinceStartup - enteredAt < SettleSeconds)
                    return;
                if (!piles && Time.realtimeSinceStartup - enteredAt < 2f)
                    return;
                appliedIn = here;
                MakeReal(gm, here);
            }
            // Reason: looting from a step away, or emptying the pile (which destroys it), is finding it too -
            // otherwise the lead stayed open and refilled the treasure on every visit.
            if (treasureItems >= 0 && (treasurePile == null || treasurePile.Items.Count < treasureItems ||
                Vector3.Distance(treasurePile.transform.position, gm.PlayerObject.transform.position) < FoundDistance))
                Found(gm);
        }

        static void MakeReal(GameManager gm, string dungeon)
        {
            string region = gm.PlayerGPS.CurrentRegionName;
            List<string> leads = NpcWorldStore.World.Leads;
            for (int i = 0; i < leads.Count; i++)
            {
                string[] f = leads[i].Split('|');
                if (f.Length < 9 || f[0] != region || f[1] != dungeon || f[8] != "open")
                    continue;
                if (f[2] == Treasure && treasurePile == null)
                    PlaceTreasure(gm, leads[i]);
                else if (f[2] == Foes)
                {
                    int count;
                    int.TryParse(f[4], out count);
                    MobileTypes told = (MobileTypes)int.Parse(f[3]);
                    MobileTypes fit = NpcFoeBalance.Fit(told);
                    int n = NpcFoeBalance.Count(fit, Mathf.Clamp(count, 1, 4));
                    // #region agent log
                    NpcFoeBalance.Log("lead", told, fit, count, n);
                    // #endregion
                    if (n == 0)
                        continue;
                    SpawnFoes(fit, n);
                    // Reason: when the balance swaps the foe, the player hears it - not the old tale of what was promised.
                    NpcHud.Say(fit == told ? f[5] + " was right - they are in here." :
                               f[5] + " spoke of " + NpcFoeBalance.Label(told, count) + ", but it is " + NpcFoeBalance.Label(fit, n) + " lurking in here.", 5f);
                    leads[i] = string.Join("|", f, 0, 8) + "|found";
                }
            }
            NpcCaptives.Entered(dungeon);
            NpcWorldStore.Save();
        }

        static bool HasTreasurePile()
        {
            foreach (DaggerfallLoot loot in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveLoot())
                if (loot != null && loot.ContainerType == LootContainerTypes.RandomTreasure)
                    return true;
            return false;
        }

        static void PlaceTreasure(GameManager gm, string lead)
        {
            Vector3 me = gm.PlayerObject.transform.position;
            DaggerfallLoot best = null;
            float far = -1f;
            foreach (DaggerfallLoot loot in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveLoot())
            {
                if (loot.ContainerType != LootContainerTypes.RandomTreasure)
                    continue;
                // Reason: prefer a pile that already has vanilla loot so first open is never an empty marker we just filled mid-UI.
                if (loot.Items != null && loot.Items.Count == 0)
                    continue;
                float d = Vector3.Distance(loot.transform.position, me);
                if (d > far)
                {
                    far = d;
                    best = loot;
                }
            }
            if (best == null)
            {
                foreach (DaggerfallLoot loot in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveLoot())
                {
                    if (loot.ContainerType != LootContainerTypes.RandomTreasure)
                        continue;
                    float d = Vector3.Distance(loot.transform.position, me);
                    if (d > far)
                    {
                        far = d;
                        best = loot;
                    }
                }
            }
            // Reason: a dungeon with no treasure pile still gets one - where the farthest foe waits, deep inside.
            if (best == null)
            {
                Vector3 at = me;
                foreach (DaggerfallEnemy e in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyEntities())
                {
                    float d = Vector3.Distance(e.transform.position, me);
                    if (d > far) { far = d; at = e.transform.position; }
                }
                best = GameObjectHelper.CreateDroppedLootContainer(gm.PlayerObject, DaggerfallUnity.NextUID);
                best.transform.position = at;
            }
            PlayerEntity pe = gm.PlayerEntity;
            best.Items.AddItem(DaggerfallWorkshop.Game.Items.ItemBuilder.CreateGoldPieces(150 + 60 * pe.Level + UnityEngine.Random.Range(0, 200)));
            best.Items.AddItem(DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomMagicItem(pe.Level, pe.Gender, pe.Race));
            best.Items.AddItem(DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomGem());
            treasurePile = best;
            treasureItems = best.Items.Count;
            treasureLead = lead;
        }

        static void SpawnFoes(MobileTypes type, int count)
        {
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, type, count, MobileReactions.Hostile, null, false);
            if (gos == null || gos.Length == 0)
                return;
            NpcFoeBalance.Track(gos);
            foreach (GameObject go in gos)
            {
                go.name = "NpcMinds Lead Foe";
                NpcPlanParty.KeepOutOfSaves(go);
            }
            var spawner = new GameObject("NpcMinds Lead Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = true;
            spawner.MinDistance = 10f;
            spawner.MaxDistance = 30f;
            spawner.SetFoeGameObjects(gos);
        }

        static void Found(GameManager gm)
        {
            treasurePile = null;
            treasureItems = -1;
            List<string> leads = NpcWorldStore.World.Leads;
            int i = leads.IndexOf(treasureLead);
            if (i < 0)
                return;
            string[] f = treasureLead.Split('|');
            leads[i] = string.Join("|", f, 0, 8) + "|found";
            NpcHud.Say("The treasure " + f[5] + " spoke of - it was real!", 5f);
            TownState town = NpcWorldStore.Town(f[0], f[6]);
            if (town != null)
                NpcWorldStore.Record(town, "The stranger found the treasure in " + f[1] + " that " + f[5] + " told of.");
            NpcProfile teller = NpcProfileStore.FindByName(f[0], f[6], f[5]);
            if (teller != null)
                NpcProfileStore.AddMemory(teller, "The stranger found the treasure in " + f[1] + " that I told them of.");
            NpcWorldStore.Save();
        }

        public static void Reset()
        {
            appliedIn = null;
            enteredAt = -1f;
            treasurePile = null;
            treasureItems = -1;
        }

        /// <summary>F-loot-first-open: dungeon lead pile already holds items before any activate.</summary>
        public static string TestFirstOpen()
        {
            string result = "loot ok=False";
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.PlayerEnterExit == null || !gm.PlayerEnterExit.IsPlayerInsideDungeon ||
                    !gm.PlayerGPS.CurrentLocation.Loaded)
                    return WriteLoot("loot ok=False need dungeon");
                string here = gm.PlayerGPS.CurrentLocation.Name;
                string region = gm.PlayerGPS.CurrentRegionName;
                List<string> leads = NpcWorldStore.World.Leads;
                string lead = null;
                for (int i = 0; i < leads.Count; i++)
                {
                    string[] f = leads[i].Split('|');
                    if (f.Length >= 9 && f[0] == region && f[1] == here && f[2] == Treasure && f[8] == "open")
                    { lead = leads[i]; break; }
                }
                if (lead == null)
                {
                    // Reason: GoDungeon may land in a site with no open treasure tale — seed one so fill can run.
                    leads.Add(region + "|" + here + "|" + Treasure + "|0|0|loot-test|Gothway Garden|" +
                              NpcWorldStore.Today() + "|open");
                    lead = leads[leads.Count - 1];
                    NpcWorldStore.Save();
                }
                Reset();
                appliedIn = here;
                PlaceTreasure(gm, lead);
                bool filled = treasurePile != null && treasureItems > 0 && treasurePile.Items != null &&
                              treasurePile.Items.Count > 0;
                int n = treasurePile != null && treasurePile.Items != null ? treasurePile.Items.Count : 0;
                // Reason: put the filled pile in arm's reach so a first activate can prove the UI is not empty.
                if (treasurePile != null && gm.PlayerObject != null)
                {
                    Transform pl = gm.PlayerObject.transform;
                    treasurePile.transform.position = pl.position + pl.forward * 1.2f + Vector3.up * 0.2f;
                }
                bool ok = filled && n >= 1;
                result = "loot dungeon=" + here + " filled=" + filled + " items=" + n + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Loot test: pile ahead has " + n + " items - open it once", 6f);
            }
            catch (Exception ex)
            {
                result = "loot ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteLoot(result);
        }

        static string WriteLoot(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "loot_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
