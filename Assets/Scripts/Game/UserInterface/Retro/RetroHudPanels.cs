// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The parts of the New Classic HUD the pointer can use: task list and game messages.

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// The pointer on the screen while playing. F12 frees it (the game's own "cursor active" state, so the view
    /// stands still); the HUD parts say where they are, and a click there is theirs and not the world's.
    /// </summary>
    public static class RetroHudInput
    {
        class Area { public Rect Rect; public int Frame; }
        static readonly Dictionary<string, Area> areas = new Dictionary<string, Area>();

        /// <summary>The pointer is free to click the HUD.</summary>
        public static bool CursorFree
        {
            get { return RetroUI.Hud && GameManager.HasInstance && GameManager.Instance.PlayerMouseLook != null && GameManager.Instance.PlayerMouseLook.cursorActive; }
        }

        /// <summary>The pointer in screen pixels counted from the top left, as the HUD is drawn.</summary>
        public static Vector2 Mouse { get { return new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y); } }

        /// <summary>A HUD part says where it is drawn this frame.</summary>
        public static void Claim(string part, Rect rect)
        {
            Area area;
            if (!areas.TryGetValue(part, out area))
                areas[part] = area = new Area();
            area.Rect = rect;
            area.Frame = Time.frameCount;
        }

        /// <summary>
        /// The free pointer is over a HUD part that is on screen.
        /// Reason: the world asks this before it lets a click attack or open something.
        /// </summary>
        public static bool PointerOnHud
        {
            get
            {
                if (!CursorFree)
                    return false;
                Vector2 mouse = Mouse;
                foreach (Area area in areas.Values)
                    if (Time.frameCount - area.Frame <= 2 && area.Rect.Contains(mouse))
                        return true;
                return false;
            }
        }

        /// <summary>The free pointer was pressed inside this rectangle in this frame.</summary>
        public static bool Clicked(Rect rect)
        {
            return CursorFree && Input.GetMouseButtonDown(0) && rect.Contains(Mouse);
        }

        /// <summary>Steps the wheel made over this rectangle in this frame (up is negative), 0 when none.</summary>
        public static int Wheel(Rect rect)
        {
            if (!CursorFree || !rect.Contains(Mouse))
                return 0;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            return wheel > 0 ? -1 : wheel < 0 ? 1 : 0;
        }

        /// <summary>
        /// F12 on the playing screen frees the pointer or takes it back. Called by the HUD, so it only works
        /// while the HUD is the screen in front (menus and talk keep the pointer as they always had it).
        /// </summary>
        public static void Tick()
        {
            if (!RetroUI.Hud || !RetroHud.InPlay || GameManager.IsGamePaused || !Input.GetKeyDown(KeyCode.F12))
                return;
            // Reason: F12 held with Ctrl, Shift or Alt belongs to the test chords of NPC Minds
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftShift) ||
                Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                return;
            PlayerMouseLook look = GameManager.Instance.PlayerMouseLook;
            look.cursorActive = !look.cursorActive;
        }

        // A small square button of the set with a sign or an arrow on it
        public static void Square(Rect rect, string picture, string sign, bool faint)
        {
            float pixel = RetroHud.Pixel;
            bool over = CursorFree && rect.Contains(Mouse);
            RetroUI.Draw9(rect, RetroUI.Tex(over ? "SlotHover" : "SlotNormal"), pixel);
            Color tint = faint ? new Color(1, 1, 1, 0.35f) : Color.white;
            if (picture != null && RetroUI.Tex(picture) != null)
            {
                float side = Mathf.Round(rect.height * 0.55f);
                DaggerfallUI.DrawTexture(new Rect(Mathf.Round(rect.center.x - side * 0.5f), Mathf.Round(rect.center.y - side * 0.5f), side, side),
                    RetroUI.Tex(picture), ScaleMode.StretchToFill, true, tint);
            }
            else if (sign != null)
                RetroUI.Text(rect, sign, rect.height * 0.8f, RetroUI.Brass, TextAnchor.MiddleCenter, true, false);
        }
    }

    /// <summary>
    /// The task list on the HUD (top left): what the plans of the NPC Minds mod ask of the player right now.
    /// A header with the number of tasks and a button that folds the list away; each task its own entry with
    /// a thin line between; a list longer than the panel is moved with the arrows or the wheel (pointer freed by F12).
    /// </summary>
    public class RetroQuestTracker : BaseScreenComponent
    {
        const float left = 16f, top = 20f, width = 470f, pad = 14f, headHeight = 40f, maxBody = 300f, arrow = 26f, step = 60f;
        static readonly Color divider = new Color32(0x8A, 0x6A, 0x34, 255);

        /// <summary>The list is folded to its header (kept while the game runs).</summary>
        public static bool Collapsed;

        /// <summary>Picture tests only: a list shown in place of the real one, and a move of the list to make.</summary>
        public static List<string[]> TestTasks;
        public static float TestScroll;

        float scroll, overflow;
        Rect panel, foldButton, upButton, downButton;
        bool canScroll;

        public RetroQuestTracker()
        {
            // Reason: the mod draws these lines itself as plain text unless a screen says it does
            global::NpcMinds.NpcPlanTrack.HudDraws = () => RetroUI.Hud;
        }

        public override void Update()
        {
            base.Update();
            if (TestScroll != 0)
            {
                scroll = Mathf.Clamp(scroll + TestScroll * RetroHud.U, 0, Mathf.Max(0, overflow));
                TestScroll = 0;
            }
            if (!RetroHudInput.CursorFree || panel.width <= 0)
                return;
            if (RetroHudInput.Clicked(foldButton))
            {
                Collapsed = !Collapsed;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (canScroll && RetroHudInput.Clicked(upButton))
                scroll -= step * RetroHud.U;
            else if (canScroll && RetroHudInput.Clicked(downButton))
                scroll += step * RetroHud.U;
            else if (canScroll)
                scroll += RetroHudInput.Wheel(panel) * step * 0.5f * RetroHud.U;
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, overflow));
        }

        public override void Draw()
        {
            panel.width = 0;
            if (!Enabled || !RetroUI.Hud || !RetroHud.InPlay || !DaggerfallUnity.Settings.NpcMindsEnabled)
                return;
            List<string[]> tasks;
            try
            {
                tasks = TestTasks != null ? new List<string[]>(TestTasks) : global::NpcMinds.NpcPlanTrack.Tasks();
            }
            catch (System.Exception)
            {
                // Reason: before a save is loaded the mod has no town and no plans to read
                return;
            }
            if (tasks == null || tasks.Count == 0)
                return;

            float u = RetroHud.U, pixel = RetroHud.Pixel;
            float size = 19 * u, textWidth = (width - pad * 2 - arrow - 6) * u, gap = 7 * u;

            // How tall each entry is, so the panel is as tall as the list needs up to its limit
            float[] goalHeight = new float[tasks.Count], objectiveHeight = new float[tasks.Count];
            float content = 0;
            for (int i = 0; i < tasks.Count; i++)
            {
                tasks[i][0] = Capital(tasks[i][0]);
                tasks[i][1] = Capital(tasks[i][1]);
                goalHeight[i] = RetroUI.BlockHeight(tasks[i][0], size, textWidth, true);
                objectiveHeight[i] = RetroUI.BlockHeight(tasks[i][1], size, textWidth, false);
                content += goalHeight[i] + objectiveHeight[i] + (i > 0 ? gap * 2 + pixel : 0);
            }
            float body = Collapsed ? 0 : Mathf.Min(content, maxBody * u);
            overflow = Collapsed ? 0 : content - body;
            canScroll = overflow > 1f;
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, overflow));

            panel = new Rect(Mathf.Round(left * u), Mathf.Round(top * u), Mathf.Round(width * u),
                Mathf.Round(headHeight * u + (Collapsed ? 0 : body + pad * u)));
            RetroHudInput.Claim("tracker", panel);
            RetroUI.Draw9(panel, RetroUI.Tex("ButtonNormal"), pixel);

            // Header: the name, how many tasks, and the button that folds or unfolds the list
            Rect head = new Rect(panel.x + pad * u, panel.y, panel.width - pad * 2 * u, headHeight * u);
            RetroUI.Text(head, string.Format(RetroUI.T("retroTasks"), tasks.Count), 22 * u, RetroUI.Brass, TextAnchor.MiddleLeft);
            float side = Mathf.Round(arrow * u);
            foldButton = new Rect(panel.xMax - pad * u - side, Mathf.Round(panel.y + (headHeight * u - side) * 0.5f), side, side);
            // Reason: a plus and a minus, so the button that folds is not taken for the arrows that move the list
            RetroHudInput.Square(foldButton, null, Collapsed ? "+" : "\u2013", false);
            if (Collapsed)
                return;
            RetroUI.Fill(new Rect(panel.x + pad * u, panel.y + headHeight * u - pixel, panel.width - pad * 2 * u, pixel), divider);

            // The entries, cut to the body of the panel
            Rect view = new Rect(panel.x + pad * u, panel.y + headHeight * u + pad * 0.4f * u, panel.width - pad * 2 * u, body);
            GUI.BeginClip(view);
            float y = -scroll;
            for (int i = 0; i < tasks.Count; i++)
            {
                if (i > 0)
                {
                    RetroUI.Fill(new Rect(0, Mathf.Round(y + gap), textWidth, pixel), divider);
                    y += gap * 2 + pixel;
                }
                if (y + goalHeight[i] + objectiveHeight[i] > 0 && y < body)
                {
                    RetroUI.Text(new Rect(0, y, textWidth, goalHeight[i]), tasks[i][0], size, RetroUI.Brass, TextAnchor.UpperLeft, true, true, true);
                    RetroUI.Text(new Rect(0, y + goalHeight[i], textWidth, objectiveHeight[i]), tasks[i][1], size, RetroUI.Ivory, TextAnchor.UpperLeft, false, true, true);
                }
                y += goalHeight[i] + objectiveHeight[i];
            }
            GUI.EndClip();

            // Arrows only while there is more than fits: up when moved down, down while more waits below
            upButton = new Rect(foldButton.x, view.y, side, side);
            downButton = new Rect(foldButton.x, view.yMax - side, side, side);
            if (canScroll)
            {
                if (scroll > 0.5f)
                    RetroHudInput.Square(upButton, "ArrowUp", null, false);
                if (scroll < overflow - 0.5f)
                    RetroHudInput.Square(downButton, "ArrowDown", null, false);
            }
        }

        // Reason: a line of the list is a sentence, so it begins with a capital
        static string Capital(string text)
        {
            return string.IsNullOrEmpty(text) ? "" : char.ToUpper(text[0]) + text.Substring(1);
        }
    }

    /// <summary>
    /// The game's messages on the HUD: a panel in the look of the quick-slot bar, right above it. Messages
    /// stand in the order they came with the newest at the bottom; long ones wrap; the panel goes away a while
    /// after the last message and comes back with the next, or when the pointer is freed (F12) to read back.
    /// Reason: the game's own floating lines are in the old lettering; here every message is shown once, here only.
    /// </summary>
    public class RetroMessageLog : BaseScreenComponent
    {
        const int kept = 80;
        const float width = 830f, bottom = 108f, pad = 12f, fontSize = 24f, shownFor = 9f, maxLines = 4.2f, maxLinesFree = 9.2f, arrow = 26f;
        static readonly List<string> messages = new List<string>();
        static float lastTime = -100f;
        static int back;            // how many of the newest messages are scrolled out of view below

        Rect panel, upButton, downButton;
        bool olderAbove;

        static RetroMessageLog()
        {
            // Reason: the messages of one game must not be read back in another
            Serialization.SaveLoadManager.OnStartLoad += saveData => Clear();
            Utility.StartGameBehaviour.OnNewGame += Clear;
        }

        /// <summary>A message arrives. True when this panel shows it (the old floating line is then left out).</summary>
        public static bool Add(string text)
        {
            if (!RetroUI.Hud || string.IsNullOrEmpty(text))
                return false;
            messages.Add(text);
            if (messages.Count > kept)
                messages.RemoveAt(0);
            lastTime = Time.realtimeSinceStartup;
            back = 0;
            return true;
        }

        public static void Clear()
        {
            messages.Clear();
            back = 0;
            lastTime = -100f;
        }

        /// <summary>Number of messages held (test hook).</summary>
        public static int Count { get { return messages.Count; } }

        public override void Update()
        {
            base.Update();
            if (!RetroHudInput.CursorFree || panel.width <= 0)
                return;
            int move = RetroHudInput.Clicked(upButton) ? -1 : RetroHudInput.Clicked(downButton) ? 1 : RetroHudInput.Wheel(panel);
            if (move < 0 && olderAbove)
                back++;
            else if (move > 0 && back > 0)
                back--;
        }

        public override void Draw()
        {
            panel.width = 0;
            if (!Enabled || !RetroUI.Hud)
                return;
            if (!RetroHud.InPlay)
            {
                // Reason: back at the title nothing of the last game stays on screen or in the list
                if (messages.Count > 0 && GameManager.HasInstance && !GameManager.Instance.StateManager.GameInProgress)
                    Clear();
                return;
            }
            bool free = RetroHudInput.CursorFree;
            if (messages.Count == 0 || (!free && Time.realtimeSinceStartup - lastTime > shownFor))
            {
                back = 0;
                return;
            }

            float u = RetroHud.U, pixel = RetroHud.Pixel;
            float size = fontSize * u, textWidth = (width - pad * 2 - arrow - 8) * u;
            float line = RetroUI.BlockHeight("X", size, textWidth, true);
            float room = line * (free ? maxLinesFree : maxLines);

            // Walk back from the newest shown message until the panel is full
            back = Mathf.Clamp(back, 0, messages.Count - 1);
            int last = messages.Count - 1 - back, first = last;
            float used = 0;
            List<float> heights = new List<float>();
            for (int i = last; i >= 0; i--)
            {
                float height = RetroUI.BlockHeight(messages[i], size, textWidth, true);
                if (used + height > room && i != last)
                    break;
                used += height;
                heights.Add(height);
                first = i;
            }
            olderAbove = first > 0;
            used = Mathf.Min(used, room);

            panel = new Rect(Mathf.Round((Screen.width - width * u) * 0.5f), Mathf.Round(Screen.height - bottom * u - used - pad * 2 * u),
                Mathf.Round(width * u), Mathf.Round(used + pad * 2 * u));
            RetroHudInput.Claim("messages", panel);
            RetroUI.Draw9(panel, RetroUI.Tex("ButtonNormal"), pixel);

            Rect view = new Rect(panel.x + pad * u, panel.y + pad * u, textWidth, used);
            GUI.BeginClip(view);
            float y = used;
            for (int i = last; i >= first; i--)
            {
                float height = heights[last - i];
                y -= height;
                // Reason: the newest line is the one being told now; what came before it is a shade quieter
                RetroUI.Text(new Rect(0, y, textWidth, height), messages[i], size, i == messages.Count - 1 ? RetroUI.Ivory : new Color(0.83f, 0.79f, 0.70f),
                    TextAnchor.UpperLeft, true, true, true);
            }
            GUI.EndClip();

            float side = Mathf.Round(arrow * u);
            upButton = new Rect(panel.xMax - pad * u - side, panel.y + pad * 0.6f * u, side, side);
            downButton = new Rect(upButton.x, panel.yMax - pad * 0.6f * u - side, side, side);
            if (free && panel.height >= side * 2 + pad * u)
            {
                if (olderAbove)
                    RetroHudInput.Square(upButton, "ArrowUp", null, false);
                if (back > 0)
                    RetroHudInput.Square(downButton, "ArrowDown", null, false);
            }
            else if (olderAbove && free)
                RetroHudInput.Square(upButton, "ArrowUp", null, false);
        }
    }
}
