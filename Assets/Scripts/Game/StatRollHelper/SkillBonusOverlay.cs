// Reason: REROLL / MIN ROLL on Add Bonus Points (skills) — uses career skills, no private reflection.
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.StatRollHelper
{
    public class SkillBonusOverlay
    {
        static readonly Rect PlaqueArea = new Rect(246, 119, 66, 29);

        // Reason: match SkillsRollout private consts (DFU 1.1.1)
        const int MinPrimary = 28;
        const int MinMajor = 18;
        const int MinMinor = 13;
        const int PoolPerGroup = 6;

        readonly CreateCharAddBonusSkills window;
        TextLabel rollLabel;
        int shownRoll = int.MinValue;

        public SkillBonusOverlay(CreateCharAddBonusSkills host)
        {
            window = host;
            Decorate();
        }

        void Decorate()
        {
            ToolTip tip = StatRollUi.GetToolTip(window);
            Panel area = DaggerfallUI.AddPanel(PlaqueArea, window.NativePanel);

            rollLabel = StatRollUi.AddCentredLabel(area, 1, "ROLL --");
            StatRollUi.SetTip(rollLabel, tip,
                "Starting skills rolled above the class minimum.\r" +
                "0 = minimum roll: lower starting skills\rmean more levels before skills reach 100.");

            Button reroll = StatRollUi.AddButton(area, new Rect(3, 9, 60, 9), "REROLL", tip,
                "Reroll primary, major and minor skills.\rBonus points to place are reset.");
            reroll.OnMouseClick += Reroll_OnMouseClick;

            Button min = StatRollUi.AddButton(area, new Rect(3, 19, 60, 9), "MIN ROLL", tip,
                "Set every class skill to its lowest possible roll\r(the same result as rolling 0 on each one).");
            min.OnMouseClick += MinRoll_OnMouseClick;
        }

        public void OnClassReady()
        {
            shownRoll = int.MinValue;
        }

        public void Tick()
        {
            if (rollLabel == null || window.SkillsRollout == null || window.DFClass == null)
                return;

            int roll = RolledAboveMinimum();
            if (roll == shownRoll)
                return;
            shownRoll = roll;
            rollLabel.Text = roll == 0 ? "ROLL MIN" : "ROLL +" + roll;
            rollLabel.TextColor = roll == 0 ? StatRollUi.GoodColor : StatRollUi.TextColor;
        }

        int RolledAboveMinimum()
        {
            DaggerfallSkills start = window.SkillsRollout.StartingSkills;
            DFCareer c = window.DFClass;
            return SumAbove(start, Primary(c), MinPrimary)
                 + SumAbove(start, Major(c), MinMajor)
                 + SumAbove(start, Minor(c), MinMinor);
        }

        static int SumAbove(DaggerfallSkills start, DFCareer.Skills[] skills, int min)
        {
            int sum = 0;
            for (int i = 0; i < skills.Length; i++)
                sum += Mathf.Max(0, start.GetPermanentSkillValue(skills[i]) - min);
            return sum;
        }

        static DFCareer.Skills[] Primary(DFCareer c)
        {
            return new[] { c.PrimarySkill1, c.PrimarySkill2, c.PrimarySkill3 };
        }

        static DFCareer.Skills[] Major(DFCareer c)
        {
            return new[] { c.MajorSkill1, c.MajorSkill2, c.MajorSkill3 };
        }

        static DFCareer.Skills[] Minor(DFCareer c)
        {
            return new[] { c.MinorSkill1, c.MinorSkill2, c.MinorSkill3, c.MinorSkill4, c.MinorSkill5, c.MinorSkill6 };
        }

        void Reroll_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            window.SkillsRollout.Reroll();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.DiceRoll);
            shownRoll = int.MinValue;
        }

        void MinRoll_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DFCareer c = window.DFClass;
            if (c == null)
                return;

            var skills = new DaggerfallSkills();
            skills.Copy(window.SkillsRollout.StartingSkills);
            SetAll(skills, Primary(c), MinPrimary);
            SetAll(skills, Major(c), MinMajor);
            SetAll(skills, Minor(c), MinMinor);

            window.SkillsRollout.StartingSkills = skills;
            window.SkillsRollout.WorkingSkills = skills;
            window.SetBonusSkillPoints(PoolPerGroup, PoolPerGroup, PoolPerGroup);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.DiceRoll);
            shownRoll = int.MinValue;
        }

        static void SetAll(DaggerfallSkills skills, DFCareer.Skills[] list, int value)
        {
            for (int i = 0; i < list.Length; i++)
                skills.SetPermanentSkillValue(list[i], (short)value);
        }
    }
}
