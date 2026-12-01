// NPC Minds - who changed house, and when: one log line per person whose home is another than the last time it
// was looked at. Reason: people were seen to leave a house and be back a day or two later, and the household
// steps only log counts - this says who, from where to where, and whether a repair step or something between
// two repairs moved them.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcHomeTrace
    {
        static readonly Dictionary<string, string> last = new Dictionary<string, string>();
        static string town = "";

        /// <summary>Logs everyone of this town whose house changed since the last look; "when" says what ran in between.</summary>
        public static int Note(List<NpcProfile> folk, string region, string townName, string when)
        {
            if (folk == null)
                return 0;
            string id = region + "|" + townName;
            if (id != town)
            {
                // Reason: keys repeat from town to town - a look at another town starts a new record.
                last.Clear();
                town = id;
            }
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || string.IsNullOrEmpty(p.Key))
                    continue;
                string now = p.Status == "dead" || p.Status == "exiled" ? "gone" : p.HomeKey + " '" + p.HomeName + "'";
                string was;
                if (last.TryGetValue(p.Key, out was) && was != now)
                {
                    UnityEngine.Debug.Log("NPC Minds home: " + p.Name + " " + was + " -> " + now + " (" + when + ", day " +
                                          NpcWorldStore.Today() + ")");
                    n++;
                }
                last[p.Key] = now;
            }
            return n;
        }
    }
}
