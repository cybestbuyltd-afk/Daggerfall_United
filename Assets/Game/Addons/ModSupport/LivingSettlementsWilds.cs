// Living World - settlements, the wilds. The pack's own exterior pass reads every place of the whole Iliac Bay
// at each load, which doubles the loading time. Here the same swap is made only for the dungeons and graveyards
// near the player, as the player travels. Towns are never passed to it.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingSettlementsWilds
    {
        // Reason: the world builds places up to a few map squares away; 5 keeps the swap ahead of the building.
        const int Reach = 5;
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static bool hooked;
        static readonly HashSet<int> seen = new HashSet<int>();
        static readonly List<string> lastNames = new List<string>();
        static int looked, swappedPlaces, swappedBlocks;
        static string error = "";
        static long spentMs;
        static DFPosition firstAt = new DFPosition(0, 0);

        /// <summary>The map square of the first place that got a new exterior since the last load.</summary>
        public static DFPosition FirstSwappedAt { get { return firstAt; } }

        /// <summary>Starts following the player. Called once the settlement catalog is known to be loaded.</summary>
        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            // Reason: subscribed after the pack, so its own "put every place back" on load has already run.
            SaveLoadManager.OnStartLoad += OnStartLoad;
            StartGameBehaviour.OnNewGame += OnNewGame;
            PlayerGPS.OnMapPixelChanged += OnMapPixelChanged;
        }

        static void OnNewGame()
        {
            Forget();
        }

        static void OnStartLoad(SaveData_v1 saveData)
        {
            Forget();
            if (saveData == null || saveData.playerData == null || saveData.playerData.playerPosition == null)
                return;
            DFPosition at = MapsFile.WorldCoordToMapPixel(saveData.playerData.playerPosition.worldPosX, saveData.playerData.playerPosition.worldPosZ);
            Around(at.X, at.Y);
        }

        static void OnMapPixelChanged(DFPosition mapPixel)
        {
            // Reason: the title screen also has a place on the map; nothing is swapped before a game is running.
            if (GameManager.Instance == null || !GameManager.Instance.StateManager.GameInProgress)
                return;
            Around(mapPixel.X, mapPixel.Y);
        }

        static void Forget()
        {
            seen.Clear();
            lastNames.Clear();
            looked = 0;
            swappedPlaces = 0;
            swappedBlocks = 0;
            spentMs = 0;
        }

        /// <summary>Gives the dungeons and graveyards around this map square their new exteriors, once each.</summary>
        public static void Around(int x, int y)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady)
                    return;
                ContentReader reader = DaggerfallUnity.Instance.ContentReader;
                Type pass = Find("WaysideSettlementsMod.StructureVariantPass");
                Type modType = Find("WaysideSettlementsMod.WaysideSettlements");
                if (reader == null || pass == null || modType == null)
                    return;
                bool any = false;
                for (int dy = -Reach; dy <= Reach; dy++)
                {
                    for (int dx = -Reach; dx <= Reach; dx++)
                    {
                        ContentReader.MapSummary summary;
                        if (!reader.HasLocation(x + dx, y + dy, out summary) || !Wild(summary.LocationType) || !seen.Add(summary.MapID))
                            continue;
                        DFLocation place;
                        if (!reader.GetLocation(summary.RegionIndex, summary.MapIndex, out place) || !place.Loaded)
                            continue;
                        looked++;
                        int blocks;
                        if (!Swap(pass, modType, ref place, out blocks))
                            continue;
                        any = true;
                        swappedPlaces++;
                        swappedBlocks += blocks;
                        if (lastNames.Count == 0)
                            firstAt = new DFPosition(x + dx, y + dy);
                        if (lastNames.Count < 12)
                            lastNames.Add(place.Name);
                    }
                }
                // Reason: a layout already worked out for one of these places would still show the old blocks.
                if (any)
                    RMBLayout.ClearLocationCache();
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
            }
            spentMs += watch.ElapsedMilliseconds;
        }

        // Only places nobody of a town lives or works in.
        static bool Wild(DFRegion.LocationTypes type)
        {
            return type == DFRegion.LocationTypes.DungeonLabyrinth || type == DFRegion.LocationTypes.DungeonKeep ||
                   type == DFRegion.LocationTypes.DungeonRuin || type == DFRegion.LocationTypes.Graveyard;
        }

        static bool Swap(Type pass, Type modType, ref DFLocation place, out int blocks)
        {
            blocks = 0;
            object current = pass.GetField("Current", Any).GetValue(null);
            FieldInfo enabled = current.GetType().GetField("Enabled", Any);
            MethodInfo substitute = pass.GetMethod("TrySubstitute", Any);
            object mod = modType.GetField("instance", Any).GetValue(null);
            object bridge = mod != null ? modType.GetField("bridge", Any).GetValue(mod) : null;
            if (enabled == null || substitute == null || bridge == null)
            {
                error = "the pack's exterior pass was not found";
                return false;
            }
            // Reason: the pass stays off for the pack's own whole-world run; it is on only for this one place.
            enabled.SetValue(current, true);
            try
            {
                if (!Catalog(pass))
                    return false;
                object[] args = new object[] { place, 0 };
                if (!(bool)substitute.Invoke(null, args))
                    return false;
                place = (DFLocation)args[0];
                blocks = (int)args[1];
                Register(place);
                bridge.GetType().GetMethod("PutLocation", Any).Invoke(bridge, new object[] { place });
                return true;
            }
            finally
            {
                enabled.SetValue(current, false);
            }
        }

        // Reason: the pack's own "register" reads the file of all 2993 exterior blocks, about 80 seconds at every
        // start of the game. Its list of which block may stand in for which is built here without reading a file.
        static bool Catalog(Type pass)
        {
            FieldInfo registered = pass.GetField("registered", Any);
            FieldInfo byBase = pass.GetField("byBase", Any);
            Type catalog = Find("WaysideSettlementsMod.StructureVariantCatalog");
            if (registered == null || byBase == null || catalog == null)
            {
                error = "the pack's exterior list was not found";
                return false;
            }
            if ((bool)registered.GetValue(null))
                return true;
            Array all = catalog.GetField("All", Any).GetValue(null) as Array;
            if (all == null || all.Length == 0)
                return false;
            FieldInfo baseName = all.GetType().GetElementType().GetField("Base", Any);
            Type listType = byBase.FieldType.GetGenericArguments()[1];
            System.Collections.IDictionary pools = (System.Collections.IDictionary)Activator.CreateInstance(byBase.FieldType, new object[] { StringComparer.OrdinalIgnoreCase });
            foreach (object variant in all)
            {
                string key = (string)baseName.GetValue(variant);
                System.Collections.IList pool = pools.Contains(key) ? (System.Collections.IList)pools[key] : null;
                if (pool == null)
                {
                    pool = (System.Collections.IList)Activator.CreateInstance(listType);
                    pools[key] = pool;
                }
                pool.Add(variant);
            }
            byBase.SetValue(null, pools);
            registered.SetValue(null, true);
            return true;
        }

        // Tells the game about the new blocks of this one place only.
        static void Register(DFLocation place)
        {
            BlocksFile blocksFile = DaggerfallUnity.Instance.ContentReader.BlockFileReader;
            string[] names = place.Exterior.ExteriorData.BlockNames;
            if (blocksFile == null || names == null)
                return;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrEmpty(names[i]) || blocksFile.GetBlockIndex(names[i]) != -1)
                    continue;
                if (DaggerfallWorkshop.Utility.AssetInjection.WorldDataReplacement.GetNewDFBlockIndex(names[i]) == -1)
                    DaggerfallWorkshop.Utility.AssetInjection.WorldDataReplacement.AssignNewIndex(names[i]);
            }
        }

        /// <summary>What was done since the last load, for a test.</summary>
        public static string Status()
        {
            return "near the player: looked at=" + looked + " places swapped=" + swappedPlaces + " blocks=" + swappedBlocks + " time=" + spentMs + " ms" +
                   " | " + string.Join(", ", lastNames.ToArray()) + " | error=" + error;
        }

        /// <summary>The first place that got a new exterior since the last load, or empty.</summary>
        public static string FirstSwapped()
        {
            return lastNames.Count > 0 ? lastNames[0] : "";
        }

        static Type Find(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(name, false);
                if (type != null)
                    return type;
            }
            return null;
        }
    }
}
