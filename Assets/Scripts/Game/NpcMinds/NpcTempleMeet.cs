// NPC Minds - temple meet/mark path: a meet step at the temple finds the building, discovers it on the map,
// and sets a waypoint mark (the general path used for any named place meet).
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTempleMeet
    {
        /// <summary>Resolve "temple" → DiscoverBuilding + Waypoint; ok when key and mark exist.</summary>
        public static string TestMeetMark()
        {
            string name;
            int key = NpcTownGuide.FindPlace("the temple", out name);
            if (key == 0)
                key = NpcTownGuide.FindPlace("temple", out name);
            if (key == 0)
            {
                NpcHandover.Dbg("H254", "temple meet", "{\"found\":false,\"ok\":false}");
                return "no temple in town ok=False";
            }
            // Reason: same path as NpcPlan.Prepare for meet/go - discover then mark.
            GameManager.Instance.PlayerGPS.DiscoverBuilding(key);
            NpcWaypoint.Set(key, string.IsNullOrEmpty(name) ? "the temple" : name);
            bool marked = NpcWaypoint.FirstBuildingKey() == key || NpcWaypoint.Has(name) || NpcWaypoint.Active;
            bool ok = key != 0 && marked;
            NpcHandover.Dbg("H254", "temple meet", "{\"found\":true,\"key\":" + key +
                ",\"name\":" + NpcHandover.Q(name) + ",\"marked\":" + NpcHandover.B(marked) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "key=" + key + " name=" + name + " marked=" + marked + " ok=" + ok;
        }
    }
}
