// NPC Minds - AI conversation built into the vanilla talk window: a "SPEAK FREELY..." tab in the
// left column, AI actions in the topic area, typing in the "player says" box, OKAY / Enter to speak
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class TalkChatPanel
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        // Layout in the 320x200 talk image. Reason: the tab takes the top row of the topic frame,
        // so the vanilla topic list starts one row lower.
        static readonly Rect TabRect = new Rect(4, 69, 97, 10);
        // Reason: one more row than the old list, still above the OKAY button (y 186).
        static readonly Rect ListRect = new Rect(6, 81, 94, 102);
        static readonly Rect TypeRect = new Rect(123, 8, 124, 38);
        static readonly Rect OkayRect = new Rect(4, 186, 107, 10);

        static readonly string[] VanillaSwitches = { "buttonTellMeAbout", "buttonWhereIs", "buttonCategoryLocation", "buttonCategoryPerson", "buttonCategoryThings", "buttonCategoryWork" };
        static readonly string[] VanillaTopicParts = { "listboxTopic", "verticalScrollBarTopic", "horizontalSliderTopic", "buttonTopicUp", "buttonTopicDown", "buttonTopicLeft", "buttonTopicRight", "buttonOkay", "textlabelPlayerSays" };

        static readonly Color TabText = DaggerfallUI.DaggerfallDefaultTextColor;
        static readonly Color TabTextActive = new Color(1f, 1f, 0.85f, 1f);

        public static readonly string[] Actions =
        {
            "About yourself", "Any work for me?", "Heard any rumors?", "What do people say?", "What's the news?",
            "Show me your goods", "Share a meal", "Tend my wounds", "Travel with me", "Give or sell an item...", "Bio & memories", "Skills", "AI settings",
            "How to talk (help)", "Their mind", "Where is - Places nearby...",
        };
        public const int PlacesAction = 15;
        public const int ItemsAction = 9;
        public const int SkillsAction = 11;
        public const int MindAction = 14;

        // Reason: the left list doubles as the pack: pick an item, then what to do with it; the line sent names the
        // item exactly, so the game's handover and trade checks find it.
        // Reason: plain ints, not an enum - DFU's in-game mod compiler rejects a nested enum field ("bad underlying type").
        const int ModeActions = 0, ModeItems = 1, ModeChoice = 2;
        static int mode = ModeActions;
        static readonly List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> carried = new List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem>();
        static string chosen;
        static List<string> owed = new List<string>();
        static readonly string[] Choices = { "< Back", "Give it as a gift", "Offer to sell it", "Show it" };

        static readonly List<Button> vanillaSwitches = new List<Button>();
        static DaggerfallTalkWindow injectedInto;
        static Button tab;
        static ListBox actionList;
        static NpcChatBox chatBox;
        static Button okayOverlay;
        static readonly List<BaseScreenComponent> vanillaParts = new List<BaseScreenComponent>();

        public static bool Active { get; private set; }

        /// <summary>True while the player is typing a line, so letter keys are not stolen by other windows.</summary>
        public static bool Typing
        {
            get { return Active && !Locked && chatBox != null && chatBox.HasFocus() && !chatBox.ReadOnly; }
        }

        /// <summary>Set when the NPC ended the talk: typing stops, vanilla topics and GOODBYE still work.</summary>
        public static bool Locked { get; set; }

        /// <summary>Adds the controls once to the (single, reused) talk window. Returns false until it is set up.</summary>
        public static bool EnsureInjected(DaggerfallTalkWindow tw)
        {
            if (injectedInto == tw)
                return true;
            Panel mainPanel = Get<Panel>(tw, "mainPanel");
            ListBox topics = Get<ListBox>(tw, "listboxTopic");
            if (mainPanel == null || topics == null)
                return false;
            injectedInto = tw;
            NpcTalkFacts.Ensure(tw, mainPanel);

            topics.Position = ListRect.position;
            topics.Size = ListRect.size;
            topics.RectRestrictedRenderArea = ListRect;

            vanillaParts.Clear();
            foreach (string name in VanillaTopicParts)
            {
                BaseScreenComponent part = Get<BaseScreenComponent>(tw, name);
                if (part != null)
                    vanillaParts.Add(part);
            }
            vanillaSwitches.Clear();
            foreach (string name in VanillaSwitches)
            {
                Button b = Get<Button>(tw, name);
                if (b != null)
                {
                    vanillaSwitches.Add(b);
                    b.OnMouseClick += (s, p) => SetActive(false);
                }
            }

            tab = DaggerfallUI.AddButton(TabRect, mainPanel);
            tab.BackgroundTexture = StoneTexture(Get<Texture2D>(tw, "textureBackground"));
            if (tab.BackgroundTexture == null)
                tab.BackgroundColor = new Color(0.42f, 0.42f, 0.42f, 1f);
            tab.Label.Text = "SPEAK FREELY...";
            tab.Label.TextColor = TabText;
            tab.Label.ShadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
            tab.Label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            tab.OnMouseClick += (s, p) => SetActive(!Active);

            actionList = new ListBox();
            actionList.Position = ListRect.position;
            actionList.Size = ListRect.size;
            // Reason: ListBox draws only 9 rows by default; size it to the panel so every action is on screen.
            actionList.RowSpacing = 0;
            // ListBox.Font stays null until the first AddItem, which then falls back to the default font.
            int glyph = Mathf.Max(1, DaggerfallUI.DefaultFont.GlyphHeight);
            actionList.RowsDisplayed = Mathf.Max(Actions.Length, (int)(ListRect.height / glyph));
            actionList.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            FillActions();
            // #region agent log
            NpcHandover.Dbg("H6", "action list rows", "{\"rows\":" + actionList.RowsDisplayed + ",\"glyph\":" + glyph + ",\"items\":" + actionList.Count + "}");
            // #endregion
            actionList.OnSelectItem += OnActionPicked;
            mainPanel.Components.Add(actionList);

            chatBox = new NpcChatBox();
            chatBox.Position = TypeRect.position;
            chatBox.Size = TypeRect.size;
            mainPanel.Components.Add(chatBox);

            okayOverlay = DaggerfallUI.AddButton(OkayRect, mainPanel);
            okayOverlay.OnMouseClick += (s, p) => Submit();

            ShowParts(false);
            return true;
        }

        /// <summary>Switches the left topic area and the "player says" box between vanilla and AI chat.</summary>
        public static void SetActive(bool on)
        {
            if (injectedInto == null)
                return;
            if (on && NpcSession.Current == null)
            {
                NpcHud.Say("NPC Minds: this person cannot be spoken to freely.");
                // #region agent log
                NpcHandover.Dbg("H54", "speak refused, no session", "{\"frame\":" + Time.frameCount + "}");
                // #endregion
                on = false;
            }
            Active = on;
            ShowParts(on);
            if (on)
                chatBox.SetFocus();
            else if (chatBox.HasFocus())
                injectedInto.SetFocus(null);
            RefreshHint();
        }

        static void ShowParts(bool ai)
        {
            bool child = ChildNow();
            foreach (BaseScreenComponent part in vanillaParts)
                part.Enabled = !ai && !child;
            foreach (Button b in vanillaSwitches)
                b.Enabled = !child;
            actionList.Enabled = ai && !child;
            chatBox.Enabled = ai;
            okayOverlay.Enabled = ai;
            tab.Label.TextColor = ai ? TabTextActive : TabText;
        }

        static bool escapeHere, wasTop;

        /// <summary>Called every frame while the talk window is open.</summary>
        public static void Tick(DaggerfallTalkWindow tw)
        {
            if (injectedInto != tw)
                return;
            NpcTalkFacts.Refresh();
            // Reason: a child has no adult topic list. Free speech is the whole menu, and it stays open.
            if (ChildNow() && !Active && NpcSession.Current != null)
                SetActive(true);
            if (!Active)
                return;
            OwnName(tw);
            RefreshHint();
            if (DaggerfallUI.UIManager.TopWindow != tw)
            {
                escapeHere = wasTop = false;
                return;
            }
            if (!chatBox.HasFocus())
                chatBox.SetFocus();
            if (Input.GetKeyDown(KeyCode.Escape) && wasTop)
                escapeHere = true;
            wasTop = true;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || chatBox.VirtualReturn)
                Submit();
            // Reason: the focused box blocks the vanilla back button, so Escape still leaves the talk here - but only a press
            // that began here: the Escape that closed the goods list on top must not close the talk as well.
            else if (Input.GetKeyUp(KeyCode.Escape) && escapeHere)
            {
                escapeHere = false;
                // #region agent log
                NpcHandover.Dbg("H54", "escape closes talk", "{\"frame\":" + Time.frameCount + "}");
                // #endregion
                tw.CloseWindow();
            }
        }

        /// <summary>Talk window closed: back to vanilla layout for the next conversation.</summary>
        public static void Reset()
        {
            Locked = false;
            if (chatBox != null)
                chatBox.Text = "";
            if (actionList != null && mode != ModeActions)
                FillActions();
            if (injectedInto != null)
                SetActive(false);
        }

        public static string ToneWord()
        {
            // Reason: one place holds the tone - the talk window under whichever screen is shown.
            string t = NpcTalkClassic.Tone;
            if (t == "Polite") return "politely";
            if (t == "Blunt") return "bluntly";
            return "";
        }

        static void Submit()
        {
            if (!Active || Locked)
                return;
            string line = chatBox.Text.Trim();
            if (line.Length == 0)
                return;
            chatBox.Text = "";
            // Reason: a line typed while they are still thinking waits, the same way a spoken line does.
            if (NpcBrain.Busy)
                NpcListen.HoldForReply(line);
            else
                TalkWindowBridge.Say(line);
        }

        static void OnActionPicked()
        {
            int index = actionList.SelectedIndex;
            actionList.SelectNone();
            if (!Active || index < 0)
                return;
            if (mode != ModeActions)
            {
                PickedInPack(index);
                return;
            }
            if (Locked && index <= ItemsAction)
            {
                NpcHud.Say("The conversation is over.");
                return;
            }
            if (index == ItemsAction)
            {
                FillItems();
                return;
            }
            TalkWindowBridge.RunAction(index);
        }

        static bool ChildNow()
        {
            NpcSession s = NpcSession.Current;
            return s != null && s.Profile != null && NpcLifeStage.IsChild(s.Profile);
        }

        static void FillActions()
        {
            mode = ModeActions;
            actionList.ClearItems();
            foreach (string a in Actions)
                actionList.AddItem(a);
        }

        /// <summary>The player's carried items (not worn, not quest items), one row each.</summary>
        static void FillItems()
        {
            mode = ModeItems;
            carried.Clear();
            actionList.ClearItems();
            actionList.AddItem("< Back");
            // Reason: what the NPC asked for comes first - one pick hands over exactly the requested items.
            NpcSession session = NpcSession.Current;
            owed = session != null ? NpcPlanFetch.CarriedOwed(session.Profile) : new List<string>();
            if (owed.Count > 0)
                actionList.AddItem("> Give what " + session.Profile.Name.Split(' ')[0] + " asked for (" + owed.Count + ")");
            var items = GameManager.Instance.PlayerEntity.Items;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items.GetItem(i);
                if (it == null || it.IsEquipped || it.IsQuestItem)
                    continue;
                carried.Add(it);
                actionList.AddItem((owed.Contains(it.LongName) ? "* " : "") + NpcProfileStore.Clip(it.LongName, 18) + (it.stackCount > 1 ? " x" + it.stackCount : ""));
            }
            if (carried.Count == 0)
                actionList.AddItem("(you carry nothing to give)");
        }

        static void PickedInPack(int index)
        {
            if (index == 0)
            {
                FillActions();
                return;
            }
            if (mode == ModeItems)
            {
                if (owed.Count > 0)
                {
                    if (index == 1)
                    {
                        if (Locked || NpcBrain.Busy)
                            return;
                        FillActions();
                        TalkWindowBridge.Say("Here are the items you asked for: " + string.Join(", ", owed.ToArray()) + ".");
                        return;
                    }
                    index--;
                }
                if (index - 1 >= carried.Count)
                    return;
                chosen = carried[index - 1].LongName;
                mode = ModeChoice;
                actionList.ClearItems();
                foreach (string c in Choices)
                    actionList.AddItem(c);
                actionList.AddItem("(" + NpcProfileStore.Clip(chosen, 18) + ")");
                return;
            }
            if (Locked || NpcBrain.Busy || index >= Choices.Length)
                return;
            string line = index == 1 && owed.Contains(chosen) ? "Here is the " + chosen + " you asked for." :
                          index == 1 ? "Here, take my " + chosen + " as a gift." :
                          index == 2 ? "Will you buy my " + chosen + "? Name your price." :
                          "Look at my " + chosen + ".";
            FillActions();
            TalkWindowBridge.Say(line);
        }

        static void RefreshHint()
        {
            if (chatBox == null)
                return;
            NpcSession s = NpcSession.Current;
            string name = s != null ? s.Profile.Name : "them";
            // Reason: thinking used to lock the line, so speech still worked and typing did not.
            chatBox.ReadOnly = Locked;
            if (Locked)
                chatBox.Hint = "(" + name + " has ended the conversation. Press GOODBYE.)";
            else if (NpcListen.Status != null)
                chatBox.Hint = NpcListen.Status;
            else
                chatBox.Hint = "Type to " + name + ", then press Enter or OKAY, or hold " + NpcListen.HoldName + " and speak.";
        }

        /// <summary>Plain stone strip cut from the window art (bevelled ends of the WORK button, label-free middle).</summary>
        static Texture2D StoneTexture(Texture2D background)
        {
            if (background == null)
                return null;
            try
            {
                float sx = background.width / 320f, sy = background.height / 200f;
                int w = Mathf.RoundToInt(97 * sx), h = Mathf.RoundToInt(10 * sy);
                int srcY = Mathf.RoundToInt((200 - 56 - 10) * sy);
                int edge = Mathf.RoundToInt(8 * sx), plainStart = Mathf.RoundToInt(50 * sx), plainWidth = Mathf.RoundToInt(50 * sx);
                int rightSrc = Mathf.RoundToInt(102 * sx);
                var tex = new Texture2D(w, h, TextureFormat.ARGB32, false);
                for (int x = 0; x < w; x++)
                {
                    int src;
                    if (x < edge) src = Mathf.RoundToInt(4 * sx) + x;
                    else if (x >= w - edge) src = rightSrc + (x - (w - edge));
                    else src = plainStart + (x - edge) % plainWidth;
                    tex.SetPixels(x, 0, 1, h, background.GetPixels(src, srcY, 1, h));
                }
                tex.Apply(false);
                tex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
                return tex;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds tab texture: " + ex.Message);
                return null;
            }
        }

        /// <summary>Reason: to the game a picture body is a stock flat and it heads the talk with a name it rolled;
        /// the person has their own (Request M).</summary>
        static void OwnName(DaggerfallTalkWindow tw)
        {
            TalkManager tm = GameManager.Instance.TalkManager;
            NpcProfile own = tm != null && tm.CurrentNPCType == TalkManager.NPCType.Static ? NpcBody.ProfileOf(tm.StaticNPC) : null;
            TextLabel label = own != null ? Get<TextLabel>(tw, "labelNameNPC") : null;
            if (label != null && label.Text != own.Name)
                label.Text = own.Name;
        }

        static T Get<T>(DaggerfallTalkWindow tw, string field) where T : class
        {
            return GetField(tw, field) as T;
        }

        static object GetField(DaggerfallTalkWindow tw, string field)
        {
            FieldInfo f = typeof(DaggerfallTalkWindow).GetField(field, Hidden);
            return f != null ? f.GetValue(tw) : null;
        }
    }
}
