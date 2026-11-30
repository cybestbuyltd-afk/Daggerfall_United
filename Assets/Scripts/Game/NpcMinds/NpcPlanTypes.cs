// NPC Minds - the saved shape of a plan and its steps.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    [Serializable]
    public class PlanStep
    {
        public string Do = "";       // follow | rally | guards | go | fight | talk | spread | quest | report | errand | meet | accuse | tell | give
        public string Place = "";    // real place name (go / fight)
        public int Building;         // its building key in the plan's town (0 = wherever the player is)
        public string Foe = "";      // enemy type (fight / quest)
        public int Count;            // allies to rally / foes to fight
        public int Left = -1;        // foes still standing
        public string Who = "";      // "guildmates", "the thieves"
        public string Name = "";     // townsperson to talk to
        public string Kind = "";     // quest kind
        public string Title = "";
        public string Text = "";
        public string QuestName = "";
        public int Hour = -1;        // meet: hour of the day they agreed on (-1 = after the errand)
        public int AtMinute = -1;    // errand: when it is done; meet: when they will be there
        public bool Done;
        public bool Skipped;         // done only in the sense that it cannot happen (nobody / no place / no gold): not an achievement
        public int EventId;          // errand: ledger event of reaching its person (0 = not yet), so the effect lands once
        public bool HadSet;          // bring: Had was recorded
        public List<ulong> Had = new List<ulong>(); // bring: uids of matching items the owner already held when it began
    }

    [Serializable]
    public class ActivePlan
    {
        public string OwnerKey = "";
        public string OwnerName = "";
        public bool OwnerComes;
        public string Goal = "";
        public string Outcome = "";                        // what success will bring, as agreed ("the noble notices Barbyn's work")
        public string Region = "";
        public string Town = "";
        public List<PlanStep> Steps = new List<PlanStep>();
        public int Index;
        public int UntilMinute = -1;
        public List<string> Allies = new List<string>();   // "Name|MobileType|Gender" fighting beside the player
        public bool Story;                                 // part of the story the player is living
        public List<string> Choices = new List<string>();  // what the player chose along the way ("spared the leader")
        public List<string> Progress = new List<string>(); // "17:06 Barbyn is back with three helpers" - what really happened so far
        public bool PartyAway;                             // the owner (and helpers) are off on an errand / at the meeting place
        public int MetBuilding;                            // where the player met them again (they wait there to report)
        public bool Waiting;                               // agreed, but starts after another plan (AfterKey = its owner)
        public string AfterKey = "";
        public bool Paid;                                  // the deal was already paid in kind (potion, made item, job reward)
        public bool Own;                                   // the NPC's own deed, thought up by them - the stranger had no part in it
        public string HabitId = "";                        // the habit this plan was copied from ("" = newly made)
        public string Source = "";                         // player_asked | feeling | need - what set it off
        public string Situation = "";                      // the words or feeling that set it off, for matching later
        public int StartJoy, StartAnger, StartFear;        // the owner's feelings when it began, to learn how it changed them
        public int LedgerId;                               // the ledger event of its start (NpcLedger), 0 = not recorded
    }
}
