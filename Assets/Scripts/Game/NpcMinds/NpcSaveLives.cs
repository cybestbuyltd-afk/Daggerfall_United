// NPC Minds - the lives of everyone in the simulated towns, kept inside each game save. NpcSaveMinds keeps the people the
// player met in full; this keeps the rest of society in brief: alive or dead, where they live, who they married, what
// they need, how much they remember. Loading a save puts every life back to that moment.
// Reason: only the 13 people the player had met were rewound on load, so a woman killed in a brawl on day 395 of an
// abandoned timeline stayed dead on day 383, her widower asked the player to avenge her, and a neighbour remembered
// a murder that, in this timeline, nobody had committed.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    [Serializable]
    public class NpcLifeMark
    {
        public string Key = "";
        public string Status = "home", AwayPlace = "", Region = "", Town = "", Spouse = "", Occupation = "", Home = "", HomeName = "", Guild = "";
        public string WorkName = "", WorkPlace = "";
        public int StatusUntilDay = -1, Gold, HomeKey, WorkKey;
        public string NeedKind = "", NeedFoe = "", NeedText = "", NeedQuest = "";
        public int NeedDay = -1;
        public List<string> Relations;
        public int MemoryCount;
        public string LastMemory = "";
        public bool HasShop, ShopKnown;         // ShopKnown false: a save made before shops were kept
        public string ShopName = "";
        // Reason: T4.05/T4.06 - till, hours, staff roster and employment contract travel with the life mark.
        public bool ShopBooksKnown;
        public int ShopAccount, ShopOpenHour = 8, ShopCloseHour = 18, WageDay;
        public List<string> ShopWorkers;
        public string EmployerKey = "";
    }

    public static class NpcSaveLives
    {
        /// <summary>Everyone in the profile store, in brief.</summary>
        public static List<NpcLifeMark> Take()
        {
            var all = new List<NpcLifeMark>();
            foreach (NpcProfile p in NpcProfileStore.All())
                all.Add(new NpcLifeMark
                {
                    Key = p.Key, Status = p.Status, StatusUntilDay = p.StatusUntilDay, AwayPlace = p.AwayPlace, Region = p.Region, Town = p.Town,
                    Spouse = p.Spouse, Occupation = p.Occupation, Home = p.Home, HomeName = p.HomeName, HomeKey = p.HomeKey,
                    WorkKey = p.WorkKey, WorkName = p.WorkName, WorkPlace = p.WorkPlace, Guild = p.Guild, Gold = p.Gold,
                    NeedKind = p.NeedKind, NeedFoe = p.NeedFoe, NeedText = p.NeedText, NeedDay = p.NeedDay, NeedQuest = p.NeedQuest,
                    Relations = new List<string>(p.Relations),
                    MemoryCount = p.Memories.Count, LastMemory = p.Memories.Count > 0 ? p.Memories[p.Memories.Count - 1] : "",
                    HasShop = p.HasShop, ShopName = p.ShopName, ShopKnown = true,
                    ShopBooksKnown = true, ShopAccount = p.ShopAccount,
                    ShopOpenHour = p.ShopOpenHour, ShopCloseHour = p.ShopCloseHour,
                    ShopWorkers = p.ShopWorkers == null ? new List<string>() : new List<string>(p.ShopWorkers),
                    EmployerKey = p.EmployerKey ?? "", WageDay = p.WageDay,
                });
            return all;
        }

        /// <summary>
        /// Puts every life back as the save knew it. Runs before NpcSaveMinds, which then restores the people the player met
        /// in full. Null (older saves) leaves everyone as they are.
        /// </summary>
        public static void Restore(List<NpcLifeMark> saved)
        {
            if (saved == null)
                return;
            var byKey = new Dictionary<string, NpcLifeMark>();
            foreach (NpcLifeMark m in saved)
                if (m != null && !string.IsNullOrEmpty(m.Key))
                    byKey[m.Key] = m;
            int restored = 0, revived = 0, forgot = 0, missing, rekeyed;
            Unborn(byKey, out missing, out rekeyed);
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                NpcLifeMark m;
                if (!byKey.TryGetValue(p.Key, out m))
                    continue;
                if (p.Status == "dead" && m.Status != "dead")
                    revived++;
                p.Status = m.Status ?? "home"; p.StatusUntilDay = m.StatusUntilDay; p.AwayPlace = m.AwayPlace ?? "";
                p.Region = m.Region ?? p.Region; p.Town = m.Town ?? p.Town; p.Spouse = m.Spouse ?? ""; p.Occupation = m.Occupation ?? "";
                p.Home = m.Home ?? ""; p.HomeName = m.HomeName ?? ""; p.HomeKey = m.HomeKey;
                p.WorkKey = m.WorkKey; p.WorkName = m.WorkName ?? ""; p.WorkPlace = m.WorkPlace ?? "";
                p.Guild = m.Guild ?? ""; p.Gold = m.Gold;
                p.NeedKind = m.NeedKind ?? ""; p.NeedFoe = m.NeedFoe ?? ""; p.NeedText = m.NeedText ?? ""; p.NeedDay = m.NeedDay; p.NeedQuest = m.NeedQuest ?? "";
                if (m.Relations != null)
                    p.Relations = new List<string>(m.Relations);
                if (m.ShopKnown) { p.HasShop = m.HasShop; p.ShopName = m.ShopName ?? ""; }
                if (m.ShopBooksKnown)
                {
                    p.ShopAccount = m.ShopAccount;
                    p.ShopOpenHour = m.ShopOpenHour > 0 ? m.ShopOpenHour : 8;
                    p.ShopCloseHour = m.ShopCloseHour > p.ShopOpenHour ? m.ShopCloseHour : 18;
                    p.ShopWorkers = m.ShopWorkers == null ? new List<string>() : new List<string>(m.ShopWorkers);
                    p.EmployerKey = m.EmployerKey ?? "";
                    p.WageDay = m.WageDay;
                }
                forgot += CutMemories(p, m);
                restored++;
            }
            // #region agent log
            NpcHandover.Dbg("H131", "lives restored", "{\"saved\":" + byKey.Count + ",\"restored\":" + restored + ",\"revived\":" + revived +
                ",\"forgot\":" + forgot + ",\"bornAfter\":" + missing + ",\"rekeyed\":" + rekeyed + "}");
            // #endregion
        }

        /// <summary>
        /// People the save never knew. One archived ("|past") or moved after the save gets their saved key back - the
        /// stranger who took it goes; anyone else first came into the town's life later and is dropped. The sim, habits
        /// and world restored next hold the saved state of those keys.
        /// </summary>
        static void Unborn(Dictionary<string, NpcLifeMark> byKey, out int dropped, out int rekeyed)
        {
            dropped = 0;
            rekeyed = 0;
            List<NpcProfile> all = NpcProfileStore.All();
            var orphans = new List<string>(byKey.Keys);
            orphans.RemoveAll(k => all.Exists(x => x.Key == k));
            foreach (NpcProfile p in all.ToArray())
            {
                if (byKey.ContainsKey(p.Key))
                    continue;
                int past = p.Key.IndexOf("|past");
                string was = past > 0 && byKey.ContainsKey(p.Key.Substring(0, past)) ? p.Key.Substring(0, past)
                           : orphans.Find(k => k.EndsWith("|" + p.Name));
                if (was != null)
                {
                    // Reason: the newcomer under the old key arrived in a timeline this save never reached.
                    all.RemoveAll(x => x != p && x.Key == was);
                    orphans.Remove(was);
                    p.Key = was;
                    rekeyed++;
                    continue;
                }
                all.Remove(p);
                dropped++;
            }
        }

        /// <summary>Drops memories written after the save. Returns how many were dropped.</summary>
        static int CutMemories(NpcProfile p, NpcLifeMark m)
        {
            if (m.MemoryCount <= 0)
            {
                int all = p.Memories.Count;
                p.Memories.Clear();
                return all;
            }
            // Reason: old memories are trimmed from the front, so the saved last memory may sit earlier than its saved index.
            int at = p.Memories.LastIndexOf(m.LastMemory ?? "");
            if (at < 0 || at + 1 >= p.Memories.Count)
                return 0;
            int cut = p.Memories.Count - at - 1;
            p.Memories.RemoveRange(at + 1, cut);
            return cut;
        }
    }
}
