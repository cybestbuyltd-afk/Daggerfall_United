// NPC Minds - build a site mesh and (for enterable works) copy the matching town building's doors/rooms.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSiteBuild
    {
        struct TemplateCache
        {
            public StaticBuilding Building;
            public List<StaticDoor> Doors;
            public bool Found;
        }
        static readonly Dictionary<int, TemplateCache> templates = new Dictionary<int, TemplateCache>();
        static DaggerfallLocation templatesFor;
        // Reason: FindTemplate called GetComponentsInChildren per key → N scene walks ≈ sites 4s on load.
        static DaggerfallStaticBuildings[] buildingsCached;

        /// <summary>Town building components for this location (one scene walk, shared with plot Occupied).</summary>
        public static DaggerfallStaticBuildings[] Buildings(DaggerfallLocation loc)
        {
            if (loc == null)
                return new DaggerfallStaticBuildings[0];
            if (loc != templatesFor || buildingsCached == null)
            {
                templates.Clear();
                buildingsCached = loc.GetComponentsInChildren<DaggerfallStaticBuildings>();
                templatesFor = loc;
            }
            return buildingsCached;
        }

        /// <summary>The borrowed building's hit record and its outside doors, as the town's blocks hold them.</summary>
        public static bool FindTemplate(DaggerfallLocation loc, int key, out StaticBuilding building, out List<StaticDoor> doors)
        {
            building = new StaticBuilding();
            doors = new List<StaticDoor>();
            if (key == 0 || loc == null)
                return false;
            TemplateCache hit;
            if (loc == templatesFor && templates.TryGetValue(key, out hit))
            {
                building = hit.Building;
                doors = hit.Doors;
                return hit.Found;
            }
            bool found = false;
            foreach (DaggerfallStaticBuildings sb in Buildings(loc))
                if (!found && sb != null && sb.Buildings != null)
                    foreach (StaticBuilding b in sb.Buildings)
                        if (b.buildingKey == key)
                        {
                            building = b;
                            found = true;
                            break;
                        }
            doors = new List<StaticDoor>();
            foreach (DaggerfallStaticDoors c in loc.StaticDoorCollections)
                if (c != null && c.Doors != null)
                    foreach (StaticDoor d in c.Doors)
                        if (d.buildingKey == key && d.doorType == DoorTypes.Building)
                            doors.Add(d);
            templates[key] = new TemplateCache { Building = building, Doors = doors, Found = found };
            return found;
        }

        /// <summary>
        /// Mesh on an owner placed as the borrowed building's block would be, so copied doors line up with this plot.
        /// </summary>
        public static GameObject Build(Project pr, DaggerfallLocation loc, StaticBuilding? template, List<StaticDoor> doors)
        {
            var owner = new GameObject("NpcMinds site " + pr.Name);
            owner.transform.parent = loc.transform;
            owner.transform.rotation = Quaternion.identity;
            GameObject mesh = GameObjectHelper.CreateDaggerfallMeshGameObject(pr.ModelId, owner.transform, false, null, false);
            if (mesh == null)
            {
                UnityEngine.Object.Destroy(owner);
                return null;
            }
            if (template.HasValue)
            {
                Matrix4x4 m = template.Value.modelMatrix;
                mesh.transform.localPosition = m.GetColumn(3);
                mesh.transform.localRotation = GameObjectHelper.QuaternionFromMatrix(m);
                if (doors != null && doors.Count > 0)
                {
                    // Reason: copy the layout (block/record) but stamp our own key so this door is not the vanilla building.
                    int key = NpcSiteDoors.KeyOf(pr);
                    StaticBuilding block = template.Value;
                    block.buildingKey = key;
                    var stamped = new StaticDoor[doors.Count];
                    for (int i = 0; i < doors.Count; i++)
                    {
                        stamped[i] = doors[i];
                        stamped[i].buildingKey = key;
                    }
                    owner.AddComponent<DaggerfallStaticBuildings>().Buildings = new[] { block };
                    owner.AddComponent<DaggerfallStaticDoors>().Doors = stamped;
                    NpcSiteDoors.Mark(pr);
                }
            }
            else
            {
                mesh.transform.localPosition = Vector3.zero;
                mesh.transform.localRotation = Quaternion.Euler(0, (pr.Id % 4) * 90, 0);
            }
            return owner;
        }

        public static void ClearCache()
        {
            templates.Clear();
            templatesFor = null;
            buildingsCached = null;
        }
    }
}
