// NPC Minds - the journal window (J, and the game's own journal key): an open magic book. It opens on the Contents
// spread; a chapter shows its entries on the left page and the chosen entry on the right; ribbon bookmarks switch
// chapters and every page change turns a page (skippable, off with reduced motion). It replaces the game's quest journal (and mods that replace it), so it must be
// a DaggerfallQuestJournalWindow; everything is drawn by hand in screen pixels so text stays large and wraps.
// Input is in NpcJournalInput, the spreads in NpcJournalPages / Chapter / Detail, an entry's pages in NpcJournalBlocks.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public partial class NpcJournalWindow : DaggerfallQuestJournalWindow
    {
        class Hit
        {
            public Rect R;                                // where it is drawn (may be scrolled out of view)
            public Rect View;                             // the visible area it lives in
            public string Id, Area, Why;
            public bool Enabled;
            public Action Do;
        }

        // Reason: kept across openings so the journal comes back where the player left it.
        static JCat cat = JCat.Overview;
        static readonly int[] filters = new int[NpcJournalText.CatNames.Length];
        static string search = "";
        static readonly Dictionary<JCat, string> picked = new Dictionary<JCat, string>();
        static readonly Dictionary<string, float> scroll = new Dictionary<string, float>();
        static bool detailPage;                           // narrow screens: the details fill the page
        DaggerfallWorkshop.Game.UserInterface.TextBox typingBox;   // shows the VR keyboard while searching
        Vector2 lastStick;
        float flipAt = -10f;                              // when the current page turn began
        bool flipForward = true;

        List<Hit> hits = new List<Hit>(), drawing = new List<Hit>();
        readonly Dictionary<string, Rect> areas = new Dictionary<string, Rect>();
        readonly Dictionary<string, float> contentHeight = new Dictionary<string, float>();
        string focus = "", hover = "";
        bool editing, keyboardUsed, wantNotebook;
        float openedAt;
        string sourceTitle, sourceText;                   // the "View source" sheet, null when closed
        string dragArea;
        static bool drawErrorLogged;

        public NpcJournalWindow(IUserInterfaceManager uiManager) : base(uiManager) { }

        public NpcJournalWindow(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous) : base(uiManager) { }

        public static void Open()
        {
            DaggerfallUI.UIManager.PushWindow(new NpcJournalWindow(DaggerfallUI.UIManager));
        }

        /// <summary>
        /// Makes this the game's quest journal. Reason: the last registration wins, so it runs after every mod has
        /// started (a quest-log mod registered at start would otherwise keep the journal key).
        /// </summary>
        public static void Register()
        {
            UIWindowFactory.RegisterCustomUIWindow(UIWindowType.QuestJournal, typeof(NpcJournalWindow));
            // #region agent log
            NpcHandover.Dbg("J1", "journal registered", "{\"state\":" + NpcHandover.Q(GameManager.Instance.StateManager.CurrentState.ToString()) + "}");
            // #endregion
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0f, 0f, 0f, 0.55f);
            typingBox = NpcJournalVR.TypingBox(ParentPanel);
        }

        public override void OnPush()
        {
            // Reason: the base OnPush only reads the quest log and plays the journal sound - safe without its controls.
            base.OnPush();
            wantNotebook = DisplayMode == JournalDisplay.Notebook;
            openedAt = Time.realtimeSinceStartup;
            editing = false;
            sourceTitle = null;
            // Reason: the book always opens on its Contents; each chapter keeps its chosen entry and list page.
            cat = JCat.Overview;
            detailPage = false;
            trail.Clear();
            testWindow = this;
            NpcJournalData.Refresh();
            if (!string.IsNullOrEmpty(Picked) && NpcJournalData.Find(Picked) == null)
                picked.Remove(cat);
            // #region agent log
            var counts = new System.Text.StringBuilder();
            for (int i = 1; i < NpcJournalText.CatNames.Length; i++)
                counts.Append(i > 1 ? "," : "").Append(NpcHandover.Q(((JCat)i).ToString())).Append(':').Append(NpcJournalData.Count((JCat)i));
            NpcHandover.Dbg("J2", "journal opened", "{\"type\":" + NpcHandover.Q(GetType().Name) + ",\"mode\":" + NpcHandover.Q(DisplayMode.ToString()) +
                ",\"all\":" + NpcJournalData.All.Count + ",\"attention\":" + NpcJournalData.Attention().Count + ",\"screen\":" + NpcHandover.Q(ParentPanel.Rectangle.ToString()) +
                ",\"counts\":{" + counts + "}}");
            NpcHandover.Dbg("J10", "journal vr", "{\"vr\":" + (NpcJournalVR.Present ? "true" : "false") + ",\"typingBox\":" + (typingBox != null ? "true" : "false") + "}");
            string pst = Environment.StackTrace;
            NpcHandover.Dbg("J6", "journal pushed by", "{\"stack\":" + NpcHandover.Q(pst.Length > 1500 ? pst.Substring(0, 1500) : pst) + "}");
            // #endregion
        }

        public override void OnPop()
        {
            // Reason: the base OnPop clears a quest label this window never builds.
            // #region agent log
            string st = Environment.StackTrace;
            NpcHandover.Dbg("J4", "journal popped", "{\"updates\":" + dbgUpdates + ",\"draws\":" + dbgDraws + ",\"repaints\":" + dbgRepaints + ",\"hits\":" + hits.Count + ",\"why\":" + NpcHandover.Q(dbgWhy) + ",\"stack\":" + NpcHandover.Q(st.Length > 1500 ? st.Substring(0, 1500) : st) + "}");
            // #endregion
        }

        // #region agent log
        int dbgUpdates, dbgDraws, dbgRepaints;
        string dbgWhy = "", dbgLastState = "";
        // #endregion

        string Picked
        {
            get { string id; return picked.TryGetValue(cat, out id) ? id : ""; }
        }

        public override void Update()
        {
            // #region agent log
            dbgUpdates++;
            // #endregion
            if (!IsSetup)
            {
                Setup();
                IsSetup = true;
                return;
            }
            if (typingBox != null && typingBox.Enabled != editing)
            {
                typingBox.Enabled = editing;
                // #region agent log
                NpcHandover.Dbg("J12", "vr typing box", "{\"editing\":" + (editing ? "true" : "false") + ",\"vr\":" + (NpcJournalVR.Present ? "true" : "false") + "}");
                // #endregion
            }
            ParentPanel.Update();
            if (wantNotebook)
            {
                // Reason: the notebook key opens this window too; notes are kept and edited by the game's own notebook page.
                wantNotebook = false;
                dbgWhy = "notebook";
                CloseWindow();
                var notes = new DaggerfallQuestJournalWindow(uiManager);
                notes.DisplayMode = JournalDisplay.Notebook;
                uiManager.PushWindow(notes);
                return;
            }
            if (FlipT < 1f && Input.anyKeyDown)
                flipAt = -10f;
            Sticks();
            Mouse();
            Keys();
        }

        /// <summary>One step back: the source sheet, the entry a link was followed from, the single-page entry, the
        /// Contents, then closing.</summary>
        void Back(bool mayClose)
        {
            if (sourceTitle != null) sourceTitle = null;
            else if (BackAlongTrail()) { }
            else if (single && detailPage) { detailPage = false; StartFlip(false); }
            else if (cat != JCat.Overview) GoTo(JCat.Overview);
            else if (mayClose) CloseWindow();
        }

        bool Animate { get { return NpcMindsConfig.Settings.JournalAnimations; } }

        float FlipT { get { return flipAt < 0f ? 1f : (Time.realtimeSinceStartup - flipAt) / 0.38f; } }

        /// <summary>Turns a page: a short animation (unless reduced motion is chosen) and a quiet paper sound.</summary>
        void StartFlip(bool forward)
        {
            flipForward = forward;
            flipAt = Animate ? Time.realtimeSinceStartup : -10f;
            try
            {
                AudioClip clip = DaggerfallUnity.Instance.SoundReader.GetAudioClip(SoundClips.PageTurn);
                AudioSource src = DaggerfallUI.Instance.GetComponent<AudioSource>();
                if (clip != null && src != null)
                    src.PlayOneShot(clip, DaggerfallUnity.Settings.SoundVolume * 0.45f);
                // #region agent log
                NpcHandover.Dbg("J9", "page turn", "{\"forward\":" + (forward ? "true" : "false") + ",\"animate\":" + (Animate ? "true" : "false") + ",\"clip\":" + (clip != null ? "true" : "false") + ",\"src\":" + (src != null ? "true" : "false") + ",\"cat\":" + NpcHandover.Q(cat.ToString()) + "}");
                // #endregion
            }
            catch (Exception) { }
        }

        void Scroll(string area, float by)
        {
            float now;
            scroll.TryGetValue(area, out now);
            float max = 0f;
            Rect a;
            if (areas.TryGetValue(area, out a) && contentHeight.ContainsKey(area))
                max = Mathf.Max(0f, contentHeight[area] - a.height);
            scroll[area] = Mathf.Clamp(now + by, 0f, max);
        }

        float ScrollOf(string area)
        {
            float v;
            return scroll.TryGetValue(area, out v) ? v : 0f;
        }

        void SetSearch(string s)
        {
            search = s;
            listPage.Clear();
            scroll["overview"] = 0f;
        }

        /// <summary>Opens a chapter (or the Contents) by turning to it.</summary>
        void GoTo(JCat c)
        {
            if (c == cat && !(single && detailPage))
                return;
            bool forward = (int)c > (int)cat;
            trail.Clear();
            dayFilter = -1;
            cat = c;
            detailPage = false;
            sourceTitle = null;
            editing = false;
            StartFlip(forward);
        }

        /// <summary>Shows an entry picked from a list, on its first page. fromContents = picked on the Contents spread,
        /// so its chapter opens on the list page that holds it.</summary>
        void Pick(JEntry e, bool fromContents)
        {
            trail.Clear();
            // Reason: choosing another row of the same list is not a page turn - only the right page changes.
            Show(e, fromContents, e.Cat != cat || single);
        }

        /// <summary>Shows an entry on the right page, from its first page. reveal = turn the list to the page that holds it.</summary>
        void Show(JEntry e, bool reveal, bool turn)
        {
            cat = e.Cat;
            picked[cat] = e.Id;
            entryPage.Remove(e.Id);
            detailPage = true;
            sourceTitle = null;
            editing = false;
            if (reveal)
                revealPick = true;
            if (turn)
                StartFlip(true);
        }

        float S(float v) { return NpcJournalStyle.S(v); }

        /// <summary>Registers a clickable / focusable control drawn this frame.</summary>
        void Add(string id, Rect r, Rect view, string area, Action act, bool enabled = true, string why = "")
        {
            drawing.Add(new Hit { Id = id, R = r, View = view, Area = area, Do = act, Enabled = enabled, Why = why });
        }

        bool IsHot(string id) { return hover == id; }
        bool IsFocus(string id) { return keyboardUsed && focus == id; }

        public override void Draw()
        {
            base.Draw();
            // #region agent log
            dbgDraws++;
            if (dbgDraws == 1)
                NpcHandover.Dbg("J5", "journal first draw", "{\"setup\":" + (IsSetup ? "true" : "false") + ",\"event\":" + NpcHandover.Q(Event.current == null ? "null" : Event.current.type.ToString()) + ",\"rect\":" + NpcHandover.Q(ParentPanel.Rectangle.ToString()) + "}");
            // #endregion
            if (!IsSetup || Event.current.type != EventType.Repaint)
                return;
            drawing = new List<Hit>();
            // #region agent log
            dbgRepaints++;
            // #endregion
            try { DrawBook(); }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds journal draw: " + ex);
                // #region agent log
                if (!drawErrorLogged)
                {
                    drawErrorLogged = true;
                    NpcHandover.Dbg("J3", "journal draw error", "{\"error\":" + NpcHandover.Q(ex.ToString()) + "}");
                }
                // #endregion
            }
            hits = drawing;
            // #region agent log
            string dbgState = cat + "|" + single + "|" + detailPage + "|" + listPages + "|" + ListPage + "|" + Picked;
            if (dbgState != dbgLastState)
            {
                dbgLastState = dbgState;
                NpcHandover.Dbg("J8", "book spread", "{\"state\":" + NpcHandover.Q(dbgState) + ",\"book\":" + NpcHandover.Q(bookRect.ToString()) + ",\"hits\":" + hits.Count + ",\"areas\":" + NpcHandover.Q(string.Join(",", new List<string>(areas.Keys).ToArray())) + "}");
            }
            // #endregion
            Hit f = keyboardUsed ? hits.Find(x => x.Id == focus) : null;
            if (f != null)
                NpcJournalStyle.Outline(Rect.MinMaxRect(Mathf.Max(f.R.x, f.View.x) - S(3), Mathf.Max(f.R.y, f.View.y) - S(3),
                    Mathf.Min(f.R.xMax, f.View.xMax) + S(3), Mathf.Min(f.R.yMax, f.View.yMax) + S(3)), NpcJournalStyle.Focus, Mathf.Max(2f, S(3)));
        }
    }
}
