// NPC Minds - the journal's input: the mouse (click, right click = back, the wheel turns the pages of the list or
// of the open entry, whichever it is over), the keyboard (arrows / Tab move, Enter chooses, PgUp / PgDn turn pages,
// Esc goes back) and the VR thumbsticks (up / down turns pages or scrolls, left / right changes chapter).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        Rect listRect;                                    // where the chapter's list is drawn (no size = none)
        float wheelAt = -10f;                             // when the wheel last turned a page

        /// <summary>
        /// VR thumbsticks: up / down scrolls the page under the laser, or turns the pages of the open entry (laser on
        /// the right page) or of the entry list; a flick left / right goes to the previous / next chapter.
        /// </summary>
        void Sticks()
        {
            Vector2 st = NpcJournalVR.Stick();
            Vector2 was = lastStick;
            lastStick = st;
            if (sourceTitle != null && Mathf.Abs(st.y) > 0.3f)
            {
                Scroll("source", -st.y * S(1400) * Time.unscaledDeltaTime);
                return;
            }
            string under = AreaAt(ParentPanel.MousePosition);
            if (Mathf.Abs(st.y) > 0.3f && Mathf.Abs(st.y) >= Mathf.Abs(st.x))
            {
                if (under != null)
                    Scroll(under, -st.y * S(1400) * Time.unscaledDeltaTime);
                else if (cat != JCat.Overview && Mathf.Abs(was.y) <= 0.3f)
                    TurnPage(st.y < 0 ? 1 : -1, ParentPanel.MousePosition);
                else
                    return;
                // #region agent log
                if (Mathf.Abs(was.y) <= 0.3f)
                    NpcHandover.Dbg("J11", "vr stick", "{\"kind\":\"vertical\",\"y\":" + st.y.ToString("0.00") + ",\"area\":" + NpcHandover.Q(under ?? "") + ",\"cat\":" + NpcHandover.Q(cat.ToString()) + ",\"page\":" + ListPage + "}");
                // #endregion
            }
            else if (Mathf.Abs(st.x) > 0.6f && Mathf.Abs(was.x) <= 0.3f && sourceTitle == null && !editing)
            {
                int n = NpcJournalText.CatNames.Length;
                GoTo((JCat)(((int)cat + (st.x > 0 ? 1 : -1) + n) % n));
                // #region agent log
                NpcHandover.Dbg("J11", "vr stick", "{\"kind\":\"chapter\",\"x\":" + st.x.ToString("0.00") + ",\"cat\":" + NpcHandover.Q(cat.ToString()) + "}");
                // #endregion
            }
        }

        /// <summary>
        /// Turns a page of what the pointer is over: the open entry, else the chapter's list. An entry of one page
        /// lets the list turn, and a list of one page lets the entry turn, so the keys always do something useful.
        /// </summary>
        void TurnPage(int dir, Vector2 pointer)
        {
            bool entry = detailRect.width > 0f && (detailRect.Contains(pointer) || FocusOnEntry() || listRect.width <= 0f);
            if (entry && TurnDetailPage(dir))
                return;
            if (listRect.width > 0f && listPages > 1)
                TurnListPage(dir);
            else if (!entry)
                TurnDetailPage(dir);
        }

        /// <summary>True when the keyboard's focus is on a control of the open entry (a link, a part, its page turner).</summary>
        bool FocusOnEntry()
        {
            return keyboardUsed && (focus.StartsWith("lnk:") || focus.StartsWith("jump:") || focus.StartsWith("dp:") || focus.StartsWith("act:"));
        }

        /// <summary>The scroll area under the mouse; a description box wins over the page it sits on.</summary>
        string AreaAt(Vector2 m)
        {
            string best = null;
            foreach (KeyValuePair<string, Rect> a in areas)
                if (a.Value.Contains(m) && contentHeight.ContainsKey(a.Key) && contentHeight[a.Key] > a.Value.height && (best == null || a.Key.StartsWith("desc:")))
                    best = a.Key;
            return best;
        }

        void Mouse()
        {
            Vector2 m = ParentPanel.MousePosition;
            hover = "";
            Hit over = null;
            foreach (Hit h in hits)
                if (h.View.Contains(m) && h.R.Contains(m))
                    over = h;
            if (over != null)
                hover = over.Id;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            string under = AreaAt(m);
            if (wheel != 0f && under != null)
                Scroll(under, -wheel * S(600));
            else if (wheel != 0f && sourceTitle == null && cat != JCat.Overview && (detailRect.Contains(m) || listRect.Contains(m)) &&
                     Time.realtimeSinceStartup - wheelAt > 0.12f)
            {
                // Reason: one notch of the wheel is one page; a spin must not flick through ten of them.
                wheelAt = Time.realtimeSinceStartup;
                if (detailRect.Contains(m))
                    TurnDetailPage(wheel < 0f ? 1 : -1);
                else
                    TurnListPage(wheel < 0f ? 1 : -1);
            }
            InputManager input = InputManager.Instance;
            // Reason: the VR build moves the mouse far off screen while the laser is on its keyboard, but the trigger
            // still clicks - that click must not end the typing it is doing.
            bool onScreen = ParentPanel.Rectangle.Contains(m);
            if (input.GetMouseButtonDown(1) && onScreen && !editing)
                Back(false);
            if (input.GetMouseButtonDown(0) && onScreen)
            {
                dragArea = under != null && m.x >= areas[under].xMax - S(14) ? under : null;
                if (dragArea == null && over != null)
                {
                    keyboardUsed = false;
                    focus = over.Id;
                    if (over.Enabled && over.Do != null)
                        over.Do();
                }
                else if (dragArea == null && editing)
                    editing = false;
            }
            if (dragArea != null && input.GetMouseButton(0) && areas.ContainsKey(dragArea))
            {
                Rect a = areas[dragArea];
                float t = Mathf.Clamp01((m.y - a.y) / a.height);
                scroll[dragArea] = t * (contentHeight[dragArea] - a.height);
            }
            else
                dragArea = null;
        }

        void Keys()
        {
            DaggerfallUI ui = DaggerfallUI.Instance;
            KeyCode key = ui.LastKeyCode;
            char typed = ui.LastCharacterTyped;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (editing)
            {
                if (key == KeyCode.Escape || key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Tab || InputManager.Instance.GetBackButtonUp())
                    editing = false;
                else if (key == KeyCode.Backspace)
                    SetSearch(search.Length > 0 ? search.Substring(0, search.Length - 1) : "");
                else if (typed >= ' ' && typed != (char)127 && search.Length < 60)
                    SetSearch(search + typed);
                return;
            }
            bool back = key == KeyCode.Escape || key == KeyCode.Backspace || InputManager.Instance.GetBackButtonUp() || Input.GetKeyDown(KeyCode.JoystickButton1);
            if (back)
            {
                dbgWhy = "back key=" + key + " backUp=" + InputManager.Instance.GetBackButtonUp();
                Back(key != KeyCode.Backspace);
                return;
            }
            if (Time.realtimeSinceStartup - openedAt > 0.25f && ClosePressed())
            {
                dbgWhy = "close key=" + key;
                CloseWindow();
                return;
            }
            int dir = key == KeyCode.DownArrow || key == KeyCode.RightArrow || (key == KeyCode.Tab && !shift) ? 1
                    : key == KeyCode.UpArrow || key == KeyCode.LeftArrow || (key == KeyCode.Tab && shift) ? -1 : 0;
            if (dir != 0)
                MoveFocus(dir);
            if (key == KeyCode.PageDown || key == KeyCode.PageUp)
            {
                int d = key == KeyCode.PageDown ? 1 : -1;
                string under = AreaAt(ParentPanel.MousePosition) ?? FocusArea();
                // Reason: chapters are paged, not scrolled - PgUp / PgDn turn the pages of the entry or of the list.
                if (sourceTitle != null)
                    Scroll("source", d * S(500));
                else if (cat != JCat.Overview)
                    TurnPage(d, ParentPanel.MousePosition);
                else if (under != null)
                    Scroll(under, d * S(500));
            }
            if (key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Space || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                Hit h = hits.Find(x => x.Id == focus);
                if (h != null && h.Enabled && h.Do != null)
                    h.Do();
            }
        }

        bool ClosePressed()
        {
            InputManager input = InputManager.Instance;
            KeyCode j = NpcMindsConfig.ParseKey(NpcMindsConfig.Settings.JournalKey, KeyCode.J);
            return Input.GetKeyDown(j) || input.GetKeyDown(input.GetBinding(InputManager.Actions.LogBook));
        }

        void MoveFocus(int dir)
        {
            if (hits.Count == 0)
                return;
            int i = hits.FindIndex(x => x.Id == focus);
            i = i < 0 ? (dir > 0 ? 0 : hits.Count - 1) : (i + dir + hits.Count) % hits.Count;
            focus = hits[i].Id;
            keyboardUsed = true;
            Reveal(hits[i]);
        }

        /// <summary>Scrolls the focused control into view.</summary>
        void Reveal(Hit h)
        {
            if (string.IsNullOrEmpty(h.Area) || !areas.ContainsKey(h.Area))
                return;
            Rect a = areas[h.Area];
            if (h.R.y < a.y)
                Scroll(h.Area, h.R.y - a.y - S(8));
            else if (h.R.yMax > a.yMax)
                Scroll(h.Area, h.R.yMax - a.yMax + S(8));
        }

        string FocusArea()
        {
            Hit h = hits.Find(x => x.Id == focus);
            if (h != null && !string.IsNullOrEmpty(h.Area))
                return h.Area;
            return cat == JCat.Overview ? "overview" : null;
        }
    }
}
