// NPC Minds - the game's own service windows, opened from a talk. Each one is the game's window for that person
// with its button menu left out: it does the one thing the reply asked for (the guild's quest offer, joining,
// training, a room at the inn, the coven's task...) through the game's own code, then steps aside.
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    /// <summary>What the four windows share: the click the quest machine expects, what is drawn behind, what is remembered.</summary>
    public static class NpcOfficeDoor
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo WorkField = typeof(TalkManager).GetField("npcsWithWork", Hidden);

        /// <summary>Tells the quest machine the player came to this person, exactly as a click on them does.</summary>
        public static void Click(StaticNPC npc)
        {
            if (npc == null || QuestMachine.Instance == null)
                return;
            QuestMachine.Instance.LastNPCClicked = npc;
            QuestResourceBehaviour qrb = npc.GetComponent<QuestResourceBehaviour>();
            if (qrb != null)
                qrb.DoClick();
        }

        /// <summary>
        /// The game's message boxes for quests are made with nothing behind them. From a talk that would blank the
        /// talk screen, so the box on top is given the talk to draw behind itself.
        /// </summary>
        public static void Behind(IUserInterfaceManager ui, IUserInterfaceWindow self, IUserInterfaceWindow behind)
        {
            DaggerfallPopupWindow top = ui.TopWindow as DaggerfallPopupWindow;
            if (top != null && top != self && top != behind && top.PreviousWindow == null)
                top.PreviousWindow = behind;
        }

        /// <summary>A real event of the game, kept by the person and shown in the talk as the game's own note.</summary>
        public static void Happened(NpcProfile p, string memory, string note)
        {
            if (p == null)
                return;
            NpcProfileStore.AddMemory(p, memory);
            NpcProfileStore.MarkDirty();
            Debug.Log("NPC Minds office: " + p.Name + " - " + memory);
            if (!string.IsNullOrEmpty(note))
                TalkWindowBridge.Note(p, note);
        }

        public static string Name(Quest q)
        {
            return q == null ? "a task" : string.IsNullOrEmpty(q.DisplayName) ? "a task" : "\"" + q.DisplayName + "\"";
        }

        public static void Offer(NpcProfile p, Quest q, bool taken)
        {
            if (taken)
            {
                Happened(p, "I gave the stranger the task " + Name(q) + " and they took it.", "(You took the task " + Name(q) + ". It is in your quest log.)");
                // Reason: the title alone left him saying "a wild animal" and "a home" (user, Dec 2). The offer's own words stay.
                string told = q == null ? "" : NpcOfficeQuests.Told(q);
                if (told.Length > 0)
                    Happened(p, "What I told them of " + Name(q) + ": " + told, "");
            }
            else
                Happened(p, "I offered the stranger the task " + Name(q) + " and they turned it down.", "(You turned the task " + Name(q) + " down.)");
        }

        /// <summary>The game's offer of the task it holds for a townsperson with work.</summary>
        public static void OfferWork(IUserInterfaceManager ui, StaticNPC npc, IUserInterfaceWindow behind, NpcProfile p)
        {
            TalkManager tm = GameManager.Instance.TalkManager;
            var work = WorkField != null ? WorkField.GetValue(tm) as System.Collections.Generic.Dictionary<int, TalkManager.NpcWorkEntry> : null;
            TalkManager.NpcWorkEntry entry;
            if (work == null || !work.TryGetValue(npc.Data.nameSeed, out entry))
                return;
            QuestMachine.Instance.LastNPCClicked = npc;
            ui.PushWindow(new NpcWorkWindow(ui, entry.npc, entry.socialGroup, behind, p));
        }
    }

    /// <summary>A guild officer's service or the joining of their guild, with no menu in between.</summary>
    public class NpcOfficeWindow : DaggerfallGuildServicePopupWindow
    {
        readonly IUserInterfaceWindow behind;
        readonly NpcProfile who;
        readonly string house;
        readonly float at;
        string verb;

        public NpcOfficeWindow(IUserInterfaceManager ui, Office o, IUserInterfaceWindow behind, NpcProfile who, string verb, float at)
            : base(ui, o.Npc, o.Group, o.BuildingFaction)
        {
            this.behind = behind;
            this.who = who;
            this.verb = verb;
            this.at = at;
            house = o.House;
            PreviousWindow = behind;
        }

        // Reason: the Join / Talk / Service menu is what the talk replaces; only the game's own pages are shown.
        protected override void Setup()
        {
        }

        public override void Update()
        {
            base.Update();
            if (uiManager.TopWindow != this)
                return;
            if (verb == null)
            {
                // Reason: the game's page above this one has closed; nothing is left to do here.
                CloseWindow();
                return;
            }
            if (Time.realtimeSinceStartup < at)
                return;
            string v = verb;
            verb = null;
            QuestMachine.Instance.LastNPCClicked = serviceNPC;
            if (v == "join")
                JoinButton_OnMouseClick(null, Vector2.zero);
            else
                DoGuildService();
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void OfferQuest()
        {
            base.OfferQuest();
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void ShowFailGetQuestMessage()
        {
            base.ShowFailGetQuestMessage();
            NpcOfficeDoor.Behind(uiManager, this, behind);
            NpcOfficeDoor.Happened(who, "I looked in the house's book for the stranger: there was no task for them today.", "(" + house + " has no task for you today.)");
        }

        protected override void ShowQuestPopupMessage(Quest quest, int id, bool exitOnClose = true)
        {
            base.ShowQuestPopupMessage(quest, id, exitOnClose);
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void OfferQuest_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            Quest q = offeredQuest;
            base.OfferQuest_OnButtonClick(sender, messageBoxButton);
            NpcOfficeDoor.Offer(who, q, messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes);
        }

        protected override void ConfirmJoinGuild_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            base.ConfirmJoinGuild_OnButtonClick(sender, messageBoxButton);
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
                NpcOfficeDoor.Happened(who, "The stranger joined " + house + " through me. They are a member of the house now.", "(You are a member of " + house + " now.)");
            else
                NpcOfficeDoor.Happened(who, "The stranger asked to join " + house + ", qualified, and then decided against it.", "");
        }
    }

    /// <summary>The coven's task or its summoning.</summary>
    public class NpcCovenWindow : DaggerfallWitchesCovenPopupWindow
    {
        readonly IUserInterfaceWindow behind;
        readonly NpcProfile who;
        readonly StaticNPC witch;
        readonly float at;
        string verb;

        public NpcCovenWindow(IUserInterfaceManager ui, StaticNPC npc, IUserInterfaceWindow behind, NpcProfile who, string verb, float at)
            : base(ui, npc)
        {
            this.behind = behind;
            this.who = who;
            this.verb = verb;
            this.at = at;
            witch = npc;
            PreviousWindow = behind;
        }

        protected override void Setup()
        {
        }

        public override void Update()
        {
            base.Update();
            if (uiManager.TopWindow != this)
                return;
            if (verb == null)
            {
                CloseWindow();
                return;
            }
            if (Time.realtimeSinceStartup < at)
                return;
            string v = verb;
            verb = null;
            QuestMachine.Instance.LastNPCClicked = witch;
            if (v == "summon")
                DaedraSummoningService(witch.Data.factionID);
            else
                GetQuest();
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void ShowQuestPopupMessage(Quest quest, int id, bool exitOnClose = true)
        {
            base.ShowQuestPopupMessage(quest, id, exitOnClose);
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void OfferQuest_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            Quest q = offeredQuest;
            base.OfferQuest_OnButtonClick(sender, messageBoxButton);
            NpcOfficeDoor.Offer(who, q, messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes);
        }
    }

    /// <summary>The paid task the game holds for a townsperson with work.</summary>
    public class NpcWorkWindow : DaggerfallQuestOfferWindow
    {
        readonly IUserInterfaceWindow behind;
        readonly NpcProfile who;

        public NpcWorkWindow(IUserInterfaceManager ui, StaticNPC.NPCData npc, FactionFile.SocialGroups group, IUserInterfaceWindow behind, NpcProfile who)
            : base(ui, npc, group, false)
        {
            this.behind = behind;
            this.who = who;
            PreviousWindow = behind;
        }

        protected override void Setup()
        {
            base.Setup();
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void ShowQuestPopupMessage(Quest quest, int id, bool exitOnClose = true)
        {
            base.ShowQuestPopupMessage(quest, id, exitOnClose);
            NpcOfficeDoor.Behind(uiManager, this, behind);
        }

        protected override void OfferQuest_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            Quest q = offeredQuest;
            base.OfferQuest_OnButtonClick(sender, messageBoxButton);
            NpcOfficeDoor.Offer(who, q, messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes);
        }
    }

    /// <summary>A room at the inn: the game asks for the days, names the price and writes the rental.</summary>
    public class NpcInnWindow : DaggerfallTavernWindow
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        // Reason: the room button's handler is the only private step; everything after it is the game's own.
        static readonly MethodInfo RoomMethod = typeof(DaggerfallTavernWindow).GetMethod("RoomButton_OnMouseClick", Hidden);

        readonly NpcProfile who;
        readonly float at;
        bool asked;

        public NpcInnWindow(IUserInterfaceManager ui, StaticNPC npc, IUserInterfaceWindow behind, NpcProfile who, float at)
            : base(ui, npc)
        {
            this.who = who;
            this.at = at;
            PreviousWindow = behind;
        }

        protected override void Setup()
        {
        }

        public override void Update()
        {
            base.Update();
            if (uiManager.TopWindow != this)
                return;
            if (asked || RoomMethod == null)
            {
                CloseWindow();
                return;
            }
            if (Time.realtimeSinceStartup < at)
                return;
            asked = true;
            RoomMethod.Invoke(this, new object[] { null, Vector2.zero });
        }

        protected override void RentRoom()
        {
            base.RentRoom();
            NpcOfficeDoor.Happened(who, "The stranger rented a room in my house.", "(You have a room here now.)");
        }
    }
}
