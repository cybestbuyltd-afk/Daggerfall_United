// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The skills list of the New Classic look: four tabs, a gauge of practice and the rating.

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// "Skills" over the dimmed character sheet: tabs Primary, Major, Minor and Miscellaneous; for each skill its
    /// name, how far practice has come toward the next point (uses counted / uses needed) and its rating.
    /// Reason: the stone sheet showed four separate message boxes; one window with tabs shows the same numbers
    /// plus the practice the game already counts but never showed.
    /// All positions are pixels of the design picture (1672 x 941).
    /// </summary>
    public class RetroSkillsWindow : DaggerfallPopupWindow
    {
        const int maxRows = 8;
        const float left = 382, top = 259, width = 880;
        const float rowPitch = 58, tableTop = 164, headHeight = 59;

        readonly PlayerEntity player = GameManager.Instance.PlayerEntity;
        readonly RetroButton[] tabs = new RetroButton[4];
        RetroPanel window;
        Panel body;
        RetroImage tabMark;
        int tab, first, chosen;
        bool stale;
        List<DFCareer.Skills> skills;

        public RetroSkillsWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, int tab)
            : base(uiManager, previous)
        {
            this.tab = Mathf.Clamp(tab, 0, 3);
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
        }

        protected override void Setup()
        {
            // Reason: the sheet behind stays visible but must not compete; this panel is wider than any screen
            Panel dim = DaggerfallUI.AddPanel(new Rect(-600, -200, 1600, 600), NativePanel);
            dim.BackgroundColor = new Color(0, 0, 0, 0.55f);

            window = new RetroPanel("Window", RetroUI.R(left, top, width, 472));
            NativePanel.Components.Add(window);
            window.Components.Add(new RetroLabel(RetroUI.T("retroSkillsTitle"), RetroUI.R(0, 8, width, 62), 52, TextAnchor.MiddleCenter));
            window.Components.Add(new RetroRule(RetroUI.R(250, 34, 110, 12)));
            window.Components.Add(new RetroRule(RetroUI.R(520, 34, 110, 12)));

            float[] xs = { 39, 247, 435, 610 };
            float[] widths = { 188, 170, 158, 246 };
            string[] words = { "retroPrimary", "retroMajor", "retroMinor", "retroMisc" };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                tabs[i] = new RetroButton("Tab", RetroUI.T(words[i]), RetroUI.R(xs[i], 80, widths[i], 49), 26);
                tabs[i].OnMouseClick += (sender, position) => { DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick); Show(index); };
                window.Components.Add(tabs[i]);
            }
            tabMark = new RetroImage("ArrowDown", RetroUI.R(0, 126, 24, 24));
            window.Components.Add(tabMark);

            body = new Panel();
            window.Components.Add(body);
            window.OnMouseScrollUp += sender => Scroll(-1);
            window.OnMouseScrollDown += sender => Scroll(1);
            Show(tab);
        }

        // Fills the window for one of the four lists; the window grows with the list up to a limit, then scrolls
        void Show(int index)
        {
            tab = index;
            first = 0;
            chosen = 0;
            skills = index == 0 ? player.GetPrimarySkills() : index == 1 ? player.GetMajorSkills() :
                index == 2 ? player.GetMinorSkills() : player.GetMiscSkills();
            for (int i = 0; i < 4; i++)
                tabs[i].Selected = i == index;
            tabMark.Position = new Vector2(tabs[index].Position.x + tabs[index].Size.x * 0.5f - tabMark.Size.x * 0.5f, tabMark.Position.y);
            stale = true;
        }

        public override void Update()
        {
            base.Update();
            // Reason: a click arrives while the rows are being walked; they are rebuilt here, after that walk
            if (stale)
            {
                stale = false;
                Fill();
            }
        }

        void Scroll(int step)
        {
            int last = Mathf.Max(0, skills.Count - maxRows);
            int next = Mathf.Clamp(first + step, 0, last);
            if (next == first)
                return;
            first = next;
            stale = true;
        }

        void Fill()
        {
            int rows = Mathf.Min(maxRows, skills.Count);
            bool more = skills.Count > maxRows;
            bool hands = skills.Contains(DFCareer.Skills.HandToHand);
            // Reason: a list with nothing in it keeps the room of one row for the line that says so
            float tableHeight = headHeight + Mathf.Max(1, rows) * rowPitch - 3;
            float note = hands ? 40 : 0;
            float height = tableTop + tableHeight + note + 78;

            // Reason: a long list makes a taller window; it stays centred where the design has it
            float y = Mathf.Max(20, top + 236 - height * 0.5f);
            window.Position = new Vector2(left * RetroUI.Unit, y * RetroUI.Unit);
            window.Size = new Vector2(width * RetroUI.Unit, height * RetroUI.Unit);

            body.Components.Clear();
            body.Size = window.Size;
            const float tableLeft = 26, tableWidth = 833;
            body.Components.Add(new RetroPanel("Inset", RetroUI.R(tableLeft, tableTop, tableWidth, tableHeight)));
            Add(new RetroLabel(RetroUI.T("retroSkill"), RetroUI.R(96, tableTop, 260, 51), 28));
            Add(new RetroLabel(RetroUI.T("retroProgress"), RetroUI.R(373, tableTop, 286, 51), 28, TextAnchor.MiddleCenter));
            Add(new RetroLabel(RetroUI.T("retroRating"), RetroUI.R(700, tableTop, 150, 51), 28, TextAnchor.MiddleCenter));
            Add(new RetroLine(RetroUI.R(tableLeft + 6, tableTop + 52, tableWidth - 12, 2)));

            if (skills.Count == 0)
            {
                RetroLabel none = new RetroLabel(RetroUI.T("retroNoSkills"), RetroUI.R(tableLeft, tableTop + headHeight, tableWidth, 54), 28, TextAnchor.MiddleCenter);
                none.Color = RetroUI.Dim;
                Add(none);
            }

            for (int i = 0; i < rows; i++)
            {
                int index = first + i;
                DFCareer.Skills skill = skills[index];
                float rowY = tableTop + headHeight + i * rowPitch;
                RetroButton row = new RetroButton("ListRow", "", RetroUI.R(tableLeft + 6, rowY, tableWidth - 12, 54));
                row.Frameless = index != chosen;
                row.Selected = index == chosen;
                row.OnMouseClick += (sender, position) => { chosen = index; stale = true; };
                Add(row);
                if (index == chosen)
                    Add(new RetroImage("ArrowRight", RetroUI.R(44, rowY + 16, 22, 22)));

                // Reason: a skill that rose since the sheet was last closed is lettered in brass, as the stone sheet lit it
                Color color = player.GetSkillRecentlyIncreased(skill) ? RetroUI.Brass : RetroUI.Ivory;
                RetroLabel name = new RetroLabel(DaggerfallUnity.Instance.TextProvider.GetSkillName(skill), RetroUI.R(96, rowY, 270, 54), 30);
                name.Color = color;
                Add(name);

                int uses, needed;
                Practice(skill, out uses, out needed);
                RetroMeter gauge = new RetroMeter("HealthFill", RetroUI.R(373, rowY + 14, 286, 26));
                gauge.Amount = needed > 0 ? (float)uses / needed : 0;
                gauge.Text = string.Format("{0}/{1}", uses, needed);
                gauge.FontSize = 20;
                Add(gauge);

                RetroLabel rating = new RetroLabel(player.Skills.GetLiveSkillValue(skill).ToString(), RetroUI.R(700, rowY, 150, 54), 30, TextAnchor.MiddleCenter);
                rating.Color = color;
                Add(rating);
            }

            if (more)
            {
                RetroButton up = new RetroButton("Slot", "", RetroUI.R(width - 62, tableTop + 60, 34, 34));
                up.Icon = RetroUI.Tex("ArrowUp");
                up.Disabled = first == 0;
                up.OnMouseClick += (sender, position) => Scroll(-1);
                Add(up);
                RetroButton down = new RetroButton("Slot", "", RetroUI.R(width - 62, tableTop + tableHeight - 42, 34, 34));
                down.Icon = RetroUI.Tex("ArrowDown");
                down.Disabled = first >= skills.Count - maxRows;
                down.OnMouseClick += (sender, position) => Scroll(1);
                Add(down);
            }

            if (hands)
            {
                int value = player.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand);
                string text = string.Format(TextManager.Instance.GetLocalizedText("hthDamageFormatString"),
                    DaggerfallUnity.Instance.TextProvider.GetSkillName(DFCareer.Skills.HandToHand),
                    FormulaHelper.CalculateHandToHandMinDamage(value), FormulaHelper.CalculateHandToHandMaxDamage(value));
                RetroLabel line = new RetroLabel(text, RetroUI.R(tableLeft, tableTop + tableHeight + 4, tableWidth, 36), 24, TextAnchor.MiddleCenter);
                line.Heavy = false;
                Add(line);
            }

            RetroButton back = new RetroButton("Button", RetroUI.T("retroBack"), RetroUI.R(329, height - 55, 228, 47), 30);
            back.Selected = true;
            back.OnMouseClick += (sender, position) => { DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick); CloseWindow(); };
            Add(back);
        }

        void Add(BaseScreenComponent component)
        {
            body.Components.Add(component);
        }

        /// <summary>
        /// Practice toward the next point of a skill, counted exactly as the game counts it when it decides to
        /// raise the skill (see PlayerEntity.RaiseSkills).
        /// </summary>
        void Practice(DFCareer.Skills skill, out int uses, out int needed)
        {
            int index = (int)skill;
            needed = FormulaHelper.CalculateSkillUsesForAdvancement(player.Skills.GetPermanentSkillValue(index),
                DaggerfallSkills.GetAdvancementMultiplier(skill), player.Career.AdvancementMultiplier, player.Level);
            int reflexes = 0x10000 - (((int)player.Reflexes - 2) << 13);
            uses = Mathf.Max(0, (player.SkillUses[index] * reflexes) >> 16);
        }
    }
}
