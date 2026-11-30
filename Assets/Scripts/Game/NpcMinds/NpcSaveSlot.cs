// NPC Minds - keeps "who is with the player right now" inside each game save, so loading a save brings back the
// person walking with the player, the agreed date and where they stood.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class NpcMindsSaveData
    {
        public bool Has;                         // false for saves made before this existed: leave the current state alone
        public string WorldId = "";              // which playthrough's files this save belongs to ("" = the character's name only)
        public string OutingKey = "";
        public string OutingDest = "";
        public int OutingBuilding;
        public int OutingUntilMinute = -1;
        public bool OutingArrived;
        public string DateKey = "";
        public string DateDest = "";
        public string DatePlace = "";
        public int DateBuilding;
        public int DateAtMinute = -1;
        public bool DateMet;
        public string CompanionKey = "";
        public int CompanionUntilDay = -1;
        public string BodyKey = "";
        public int BodyScene;
        public float BodyX, BodyY, BodyZ;
        public ActivePlan Plan;                  // saves before 1.6 (one plan)
        public List<ActivePlan> Plans;
        public List<Nemesis> Nemeses;            // null in saves made before 1.7: the world's list is kept
        public bool HomeSaved;                   // false in older saves: the shared-home record is kept as it is
        public string SharedHomeOwner = "";
        public int SharedHomeRegion = -1, SharedHomeKey;
        public List<string> Nearby;              // known street people standing by the player ("key|dx|dy|dz")
        public List<SagaState> Sagas;            // null in older saves: the world's stories are kept
        public List<NpcMoment> Minds;            // null in older saves: what people remember is kept
        public List<NpcLifeMark> Lives;          // null in older saves: the lives of people never met are kept
        public List<string> WorldMarks;          // null in older saves: town journals, gossip and news are kept
        public SimState Sim;                     // null in older saves: the living towns are only rewound to the save's day
        public HabitState Habits;                // null in older saves: the habits on disk are kept
        // Reason: the save owns the NPC world - the four stores whole, as text (NpcSaveSnapshot). When Snap is set the
        // five lists above are left null: they were marks to cut the live files back with, and are not needed.
        public int Snap;
        public string SnapProfiles, SnapWorld, SnapSim, SnapHabits;
    }

    public class NpcSaveSlot : IHasModSaveData
    {
        public Type SaveDataType
        {
            get { return typeof(NpcMindsSaveData); }
        }

        public object NewSaveData()
        {
            return new NpcMindsSaveData();
        }

        public object GetSaveData()
        {
            NpcPartnerBody.RememberSpot();
            NpcWorldStore.SaveIfDirty();
            WorldState w = NpcWorldStore.World;
            var d = new NpcMindsSaveData
            {
                Has = true,
                WorldId = NpcProfileStore.WorldId ?? "",
                OutingKey = w.OutingKey, OutingDest = w.OutingDest, OutingBuilding = w.OutingBuilding,
                OutingUntilMinute = w.OutingUntilMinute, OutingArrived = w.OutingArrived,
                DateKey = w.DateKey, DateDest = w.DateDest, DatePlace = w.DatePlace, DateBuilding = w.DateBuilding,
                DateAtMinute = w.DateAtMinute, DateMet = w.DateMet,
                CompanionKey = w.CompanionKey, CompanionUntilDay = w.CompanionUntilDay,
                BodyKey = w.BodyKey, BodyScene = w.BodyScene, BodyX = w.BodyX, BodyY = w.BodyY, BodyZ = w.BodyZ,
                Plans = new List<ActivePlan>(NpcPlan.All),
                Nemeses = new List<Nemesis>(w.Nemeses),
                HomeSaved = true,
                SharedHomeOwner = w.SharedHomeOwner ?? "", SharedHomeRegion = w.SharedHomeRegion, SharedHomeKey = w.SharedHomeKey,
                Nearby = NpcLooks.Nearby(),
                Sagas = new List<SagaState>(w.Sagas),
            };
            // Reason: the whole NPC world goes into the save, so loading it brings back exactly this moment and
            // nothing played after it. Only if that fails are the older marks written instead.
            if (!NpcSaveSnapshot.Take(d))
            {
                d.Minds = NpcSaveMinds.Take();
                d.Lives = NpcSaveLives.Take();
                d.WorldMarks = NpcSaveWorld.Take();
                d.Sim = NpcSimStore.State;
                d.Habits = NpcHabits.State;
            }
            return d;
        }

        public void RestoreSaveData(object saveData)
        {
            NpcMindsSaveData d = saveData as NpcMindsSaveData;
            if (d == null || !d.Has)
            {
                // Reason: a save made without NPC Minds kept whatever was on disk - also talks it never saw.
                NpcSaveSnapshot.Legacy("");
                NpcTruthSweep.AfterLoad();
                return;
            }
            NpcProfileStore.SetWorld(d.WorldId);
            // Reason: talking to someone and then loading without saving left the talk remembered - the live files
            // ran ahead of the save. The save's own copy now replaces them before anything else is read.
            if (!NpcSaveSnapshot.Restore(d) && d.Minds == null && d.Lives == null && d.Sim == null)
                NpcSaveSnapshot.Legacy(d.WorldId);
            WorldState w = NpcWorldStore.World;
            w.OutingKey = d.OutingKey ?? ""; w.OutingDest = d.OutingDest ?? ""; w.OutingBuilding = d.OutingBuilding;
            w.OutingUntilMinute = d.OutingUntilMinute; w.OutingArrived = d.OutingArrived;
            w.DateKey = d.DateKey ?? ""; w.DateDest = d.DateDest ?? ""; w.DatePlace = d.DatePlace ?? "";
            w.DateBuilding = d.DateBuilding; w.DateAtMinute = d.DateAtMinute; w.DateMet = d.DateMet;
            // Reason: the agreed meeting place lost its map marker on load, so the date looked forgotten.
            if (!string.IsNullOrEmpty(w.DateKey) && !w.DateMet && w.DateBuilding != 0)
                NpcWaypoint.Set(w.DateBuilding, w.DatePlace, true);
            w.CompanionKey = d.CompanionKey ?? ""; w.CompanionUntilDay = d.CompanionUntilDay;
            w.BodyKey = d.BodyKey ?? ""; w.BodyScene = d.BodyScene; w.BodyX = d.BodyX; w.BodyY = d.BodyY; w.BodyZ = d.BodyZ;
            var saved = d.Plans ?? new List<ActivePlan>();
            if (d.Plan != null && !saved.Exists(x => x.OwnerKey == d.Plan.OwnerKey))
                saved.Add(d.Plan);
            // Reason: a plan running now but not in that save is over - its people go back to their lives.
            foreach (ActivePlan now in NpcPlan.All.ToArray())
                if (!saved.Exists(x => x.OwnerKey == now.OwnerKey))
                    NpcPlan.Release(now);
            w.Plan = null;
            w.Plans = saved;
            if (d.Nemeses != null)
                w.Nemeses = d.Nemeses;
            // Reason: a story begun after this save (its plan is gone too) kept running and told of a deal never made.
            if (d.Sagas != null)
                w.Sagas = d.Sagas;
            NpcSaveLives.Restore(d.Lives);
            // Reason: after reloading an older save, people still spoke of watching a hold for a job the player had walked away from.
            NpcSaveMinds.Restore(d.Minds);
            // Reason: a murder case opened on day 390 of an abandoned timeline stayed open after loading a day-383 save.
            if (w.Case != null && w.Case.StartDay > NpcProfileStore.CurrentDay())
                w.Case = null;
            // Reason: a fire begun on day 396 of an abandoned timeline showed as "happening now" after loading a day-383 save.
            int crisesCut = w.Crises.RemoveAll(c => c.StartDay > NpcProfileStore.CurrentDay());
            // #region agent log
            NpcHandover.Dbg("J7", "crises rewound", "{\"today\":" + NpcProfileStore.CurrentDay() + ",\"cut\":" + crisesCut + ",\"left\":" + w.Crises.Count + "}");
            // #endregion
            // Reason: a reloaded person told of handing over a message that, in this timeline, was never carried.
            NpcSaveWorld.Restore(d.WorldMarks);
            // Reason: the towns' purses, works, councils and feasts must be those of this save's day, not of a later timeline.
            NpcSimStore.Restore(d.Sim);
            // Reason: "she knows how to do this - she has done it before" after a reload, for a deed done only in the
            // abandoned timeline.
            NpcHabits.Restore(d.Habits);
            // Reason: the house the game save owns and the home the partner lent must agree - an older save, made before the
            // home was shared, looked like the player had sold it, and the partner left.
            if (d.HomeSaved)
            {
                w.SharedHomeOwner = d.SharedHomeOwner ?? "";
                w.SharedHomeRegion = d.SharedHomeRegion;
                w.SharedHomeKey = d.SharedHomeKey;
            }
            foreach (ActivePlan a in saved)
            {
                NpcProfile owner = a.OwnerComes && !a.Waiting ? NpcProfileStore.FindByKey(a.OwnerKey) : null;
                if (owner != null && owner.Status == "home")
                    owner.Status = "with_player";
            }
            FreeStray();
            // Reason: T8.05 - after rewind/load, drop jobs/deals/plans that cannot happen in this timeline.
            NpcRecover.AfterLoad();
            // Reason: older worlds hold memories of weddings and kin that the loaded state does not back.
            NpcTruthSweep.AfterLoad();
            NpcLooks.Restore(d.Nearby);
            NpcWorldStore.Save();
        }

        /// <summary>
        /// Sends home anyone marked as with the player who is not: on the outing, the companion, a plan owner who came along,
        /// or a plan's helper. Reason: a load or a plan that ended without releasing them left them gone from town forever.
        /// </summary>
        public static void FreeStray()
        {
            WorldState w = NpcWorldStore.World;
            var keep = new HashSet<string> { w.OutingKey ?? "", w.CompanionKey ?? "" };
            foreach (ActivePlan a in NpcPlan.All)
            {
                // Reason: an owner away on an errand, at the meeting place or doing the deed is with the plan too -
                // sending them home mid-errand made them vanish from the meeting they were waiting at.
                if (!a.Waiting)
                    keep.Add(a.OwnerKey);
                foreach (string ally in a.Allies)
                {
                    string[] parts = NpcCrew.Parts(ally);
                    if (parts.Length > 3)
                        keep.Add(parts[3]);
                }
            }
            bool changed = false;
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.Status == "with_player" && !keep.Contains(p.Key))
                {
                    p.Status = "home";
                    p.AwayPlace = "";
                    p.StatusUntilDay = -1;
                    changed = true;
                }
            if (changed)
                NpcProfileStore.Save();
        }
    }
}
