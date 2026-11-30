// NPC Minds - a person's key changed (archived as "|past" when a stranger takes their street name, or moved to the key
// of another town): everything the simulation keeps under the old key goes with them - body and character, debts,
// works they own, deeds, habits, their record in the ledger - so whoever is met under the old key next starts fresh.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcKeyMove
    {
        /// <summary>Moves what belongs to the person from oldKey to newKey; leaving the town ("why") ends their seat.</summary>
        public static void Move(NpcProfile p, string oldKey, string newKey, string why)
        {
            if (p == null || string.IsNullOrEmpty(oldKey) || oldKey == newKey)
                return;
            SimState s = NpcSimStore.State;
            int seats = 0, loans = 0, works = 0, deeds = 0, events = 0;
            LifeState l = s.People.Find(x => x.Key == oldKey);
            if (l != null)
                NpcSimStore.Rekey(l, newKey);
            foreach (LifeState o in s.People)
            {
                if (o.AdventureWith == oldKey) o.AdventureWith = newKey;
                if (o.Escort == oldKey) o.Escort = newKey;
            }
            foreach (TownSim t in s.Towns)
            {
                // Reason: the seat was given to this person, not to the key - a newcomer under the old key never stood
                // for election. The council runs short until the next vote (NpcCouncil refills an empty one).
                if (t.Council.Remove(oldKey))
                {
                    seats++;
                    NpcSimStore.Remember(t, "council", p.Name + " left the council: " + why + ".", p.Name);
                }
                foreach (CouncilMotion m in t.Motions)
                    if (m.ByKey == oldKey) m.ByKey = newKey;
                foreach (Project w in t.Projects)
                {
                    if (w.OwnerKey == oldKey) { w.OwnerKey = newKey; works++; }
                    if (w.Workers.Remove(oldKey)) works++;
                }
                foreach (Loan n in t.Loans)
                    if (n.BorrowerKey == oldKey) { n.BorrowerKey = newKey; loans++; }
                if (t.BlockedBy == oldKey) t.BlockedBy = newKey;
            }
            foreach (LedgerEvent e in s.Ledger)
            {
                if (e.ActorKey == oldKey) { e.ActorKey = newKey; events++; }
                if (e.TargetKey == oldKey) e.TargetKey = newKey;
            }
            HabitState h = NpcHabits.State;
            foreach (ActionTemplate a in h.Habits)
                if (a.OwnerKey == oldKey) a.OwnerKey = newKey;
            foreach (ActivePlan d in h.OwnDeeds.ToArray())
            {
                if (d.OwnerKey != oldKey)
                    continue;
                // Reason: a deed of someone who no longer lives here will not be carried out - it is called off, not failed.
                d.OwnerKey = newKey;
                NpcLedger.Ended(d, "cancelled", "called off: " + why);
                h.OwnDeeds.Remove(d);
                deeds++;
            }
            h.Acted.RemoveAll(x => x.StartsWith(oldKey + "|"));
            WorldState w0 = NpcWorldStore.World;
            if (w0.Rival != null && w0.Rival.Key == oldKey) w0.Rival.Key = newKey;
            if (w0.Nemeses != null)
                foreach (Nemesis n in w0.Nemeses)
                    if (n.Key == oldKey) n.Key = newKey;
            if (w0.Stakes != null)
                foreach (Stake st in w0.Stakes)
                    if (st.Key == oldKey) st.Key = newKey;
            NpcSimStore.MarkDirty();
            NpcHabits.MarkDirty();
            NpcWorldStore.Save();
            // #region agent log
            NpcHandover.Dbg("H176", "key moved", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"from\":" + NpcHandover.Q(oldKey) + ",\"to\":" + NpcHandover.Q(newKey) +
                            ",\"why\":" + NpcHandover.Q(why) + ",\"life\":" + NpcHandover.B(l != null) + ",\"seats\":" + seats + ",\"loans\":" + loans +
                            ",\"works\":" + works + ",\"deeds\":" + deeds + ",\"events\":" + events + "}");
            // #endregion
        }
    }
}
