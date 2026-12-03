// NPC Minds - a promise between the player and a person: who gave it, what, by when, and how it ended.
using System;

namespace NpcMinds
{
    [Serializable]
    public class NpcPromise
    {
        public string By = "player";              // player | npc
        public string Text = "";
        public int Day;
        public int DueDay;
        public bool Done;
        public string Outcome = "";               // how the person's own word ended: "" | kept | broken | lapsed (NpcOwnWordKeep)
        public int DoneDay = -1;
        public string Ready = "";                 // the real thing in their goods set aside for this promise (NpcOwnWordDeed)
    }
}
