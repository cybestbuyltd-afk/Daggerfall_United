// NPC Minds - what each person the player met remembers, kept inside each game save. Loading an older save brings back
// what they knew at that moment: talk, deals and gifts from a timeline the player walked away from never happened.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    [Serializable]
    public class NpcMoment
    {
        public string Key = "";
        public int Disposition, TimesMet, LastMetDay = -1, LastMetMinute = -1, QuestsGiven, GoldGiven, Gold, BondSinceDay = -1;
        public string Mood = "calm", Story = "", Bond = "";
        public string Status;                 // null in saves made before it was kept
        public int StatusUntilDay = -1, RefuseUntil = -2;   // -2: a save made before it was kept
        public bool Seeded;
        public List<string> Memories, Chat, Beliefs, Witnessed;
        public List<NpcPromise> Promises;
        public List<DaggerfallWorkshop.Game.Serialization.ItemData_v1> Held;
    }

    public static class NpcSaveMinds
    {
        /// <summary>Everyone the player has met, as they are right now.</summary>
        public static List<NpcMoment> Take()
        {
            var all = new List<NpcMoment>();
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.TimesMet > 0)
                    all.Add(new NpcMoment
                    {
                        Key = p.Key, Disposition = p.Disposition, TimesMet = p.TimesMet, LastMetDay = p.LastMetDay, LastMetMinute = p.LastMetMinute,
                        QuestsGiven = p.QuestsGiven, GoldGiven = p.GoldGiven, Gold = p.Gold, BondSinceDay = p.BondSinceDay,
                        Mood = p.Mood, Story = p.Story, Bond = p.Bond, Seeded = p.Seeded, Status = p.Status, StatusUntilDay = p.StatusUntilDay, RefuseUntil = p.RefuseUntil,
                        Memories = new List<string>(p.Memories), Chat = new List<string>(p.Chat),
                        Beliefs = new List<string>(p.Beliefs), Witnessed = new List<string>(p.Witnessed),
                        Promises = new List<NpcPromise>(p.Promises), Held = new List<DaggerfallWorkshop.Game.Serialization.ItemData_v1>(p.Held),
                    });
            return all;
        }

        /// <summary>Puts everyone back as the save knew them. Null (older saves) leaves everyone as they are.</summary>
        public static void Restore(List<NpcMoment> saved)
        {
            if (saved == null)
                return;
            var byKey = new Dictionary<string, NpcMoment>();
            foreach (NpcMoment m in saved)
                if (m != null && !string.IsNullOrEmpty(m.Key))
                    byKey[m.Key] = m;
            int restored = 0, unmet = 0;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                NpcMoment m;
                if (byKey.TryGetValue(p.Key, out m))
                {
                    p.Disposition = m.Disposition; p.TimesMet = m.TimesMet; p.LastMetDay = m.LastMetDay; p.LastMetMinute = m.LastMetMinute;
                    p.QuestsGiven = m.QuestsGiven; p.GoldGiven = m.GoldGiven; p.Gold = m.Gold; p.BondSinceDay = m.BondSinceDay;
                    p.Mood = m.Mood ?? "calm"; p.Story = m.Story ?? ""; p.Bond = m.Bond ?? ""; p.Seeded = m.Seeded;
                    // Reason: a brawl death after the save stayed after loading it - the person was gone in a timeline where they lived.
                    if (m.Status != null) { p.Status = m.Status; p.StatusUntilDay = m.StatusUntilDay; }
                    // Reason: a threat after the save left them silent after loading it, in a timeline where it was never said.
                    if (m.RefuseUntil != -2) p.RefuseUntil = m.RefuseUntil;
                    p.Memories = m.Memories ?? new List<string>(); p.Chat = m.Chat ?? new List<string>();
                    p.Beliefs = m.Beliefs ?? new List<string>(); p.Witnessed = m.Witnessed ?? new List<string>();
                    p.Promises = m.Promises ?? new List<NpcPromise>(); p.Held = m.Held ?? new List<DaggerfallWorkshop.Game.Serialization.ItemData_v1>();
                    restored++;
                }
                else if (p.TimesMet > 0)
                {
                    // Reason: someone first met after this save has never seen the player - in this timeline they are a stranger.
                    p.TimesMet = 0; p.LastMetDay = -1; p.LastMetMinute = -1; p.Story = ""; p.Mood = "calm";
                    p.Memories.Clear(); p.Chat.Clear(); p.Promises.Clear();
                    unmet++;
                }
            }
            // #region agent log
            NpcHandover.Dbg("H65", "minds restored", "{\"saved\":" + byKey.Count + ",\"restored\":" + restored + ",\"unmet\":" + unmet + "}");
            // #endregion
            NpcProfileStore.Save();
        }
    }
}
