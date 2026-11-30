// Reason: TOTAL/BEST/AUTO controls on Add Bonus Points (attributes) — core port, no reflection.
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.StatRollHelper
{
    public class StatBonusOverlay
    {
        const string ScreenImage = "CHAR02I0.IMG";
        static readonly Rect StonePatch = new Rect(250, 121, 55, 18);
        static readonly Rect InfoArea = new Rect(246, 119, 66, 22);
        static readonly Rect ControlPlaque = new Rect(174, 10, 67, 52);

        const int GreatFrom = 70;
        const int TerribleUpTo = 30;
        const float AutoBudgetSeconds = 0.010f;

        static bool newGameHooked;

        readonly CreateCharAddBonusStats window;
        readonly FastStatRoller roller = new FastStatRoller();

        DFCareer career;
        int baseSum;
        TextLabel totalLabel;
        TextLabel bestLabel;
        TextLabel targetLabel;
        TextLabel oddsLabel;
        Panel targetBox;
        Button autoButton;
        bool autoRolling;
        int shownTotal = -1;
        int shownBest = -1;
        int shownTarget = -1;

        int MaxSum { get { return baseSum + StatRollMath.MaxExtra; } }

        int TargetSum
        {
            get
            {
                int below = Mathf.Clamp(StatRollStore.Settings.TargetBelowMax, 0, StatRollMath.MaxExtra - StatRollMath.MinPool);
                return MaxSum - below;
            }
        }

        public StatBonusOverlay(CreateCharAddBonusStats host)
        {
            window = host;
            if (!newGameHooked)
            {
                StatRollStore.HookNewGameClear();
                newGameHooked = true;
            }

            StatRollStore.ClearBest();
            Decorate();
            if (window.DFClass != null)
                SetCareer(window.DFClass);
        }

        void Decorate()
        {
            ToolTip tip = StatRollUi.GetToolTip(window);
            Panel native = window.NativePanel;

            Panel info = DaggerfallUI.AddPanel(InfoArea, native);
            totalLabel = StatRollUi.AddCentredLabel(info, 2, "TOTAL --");
            bestLabel = StatRollUi.AddCentredLabel(info, 12, "BEST --");
            StatRollUi.SetTip(info, tip,
                "TOTAL = rolled attributes + points still to place.\r" +
                "Green = great roll, red = terrible roll.\r" +
                "BEST = best roll for this character (Load Roll restores it).");

            Texture2D stone = StatRollUi.CutStone(ScreenImage, StonePatch);
            Panel plaque = StatRollUi.AddPlaque(native, ControlPlaque, stone, StonePatch.size);

            StatRollUi.AddCentredLabel(plaque, 3, "TARGET");

            Button minus = StatRollUi.AddButton(plaque, new Rect(3, 11, 11, 9), "-", tip, "Lower target (Shift = 10)");
            minus.OnMouseClick += (sender, pos) => ChangeTarget(-1);

            targetBox = DaggerfallUI.AddPanel(new Rect(15, 11, 37, 9), plaque);
            targetLabel = StatRollUi.AddCentredLabel(targetBox, 1, "--");
            targetBox.OnMouseScrollUp += sender => ChangeTarget(1);
            targetBox.OnMouseScrollDown += sender => ChangeTarget(-1);

            Button plus = StatRollUi.AddButton(plaque, new Rect(53, 11, 11, 9), "+", tip, "Raise target (Shift = 10)");
            plus.OnMouseClick += (sender, pos) => ChangeTarget(1);

            oddsLabel = StatRollUi.AddCentredLabel(plaque, 22, "--");

            autoButton = StatRollUi.AddButton(plaque, new Rect(3, 31, 61, 9), "AUTO OFF", tip,
                "Rerolls until TOTAL reaches TARGET.\rEach new best is shown and saved along the way.");
            autoButton.OnMouseClick += AutoButton_OnMouseClick;

            Button max = StatRollUi.AddButton(plaque, new Rect(3, 41, 29, 9), "MAX", tip,
                "Target the perfect roll:\r+10 on every attribute and 14 points to place.");
            max.OnMouseClick += (sender, pos) => SetTargetBelowMax(0);

            Button clear = StatRollUi.AddButton(plaque, new Rect(34, 41, 30, 9), "CLEAR", tip,
                "Forget the best roll for this character.");
            clear.OnMouseClick += (sender, pos) => StatRollStore.ClearBest();

            UpdateAutoButton();
        }

        public void Tick()
        {
            if (window.DFClass == null)
                return;
            if (window.DFClass != career)
                SetCareer(window.DFClass);

            if (autoRolling)
                AutoStep();
            Refresh();
        }

        void SetCareer(DFCareer newCareer)
        {
            if (career != null)
                StatRollStore.ClearBest();
            StopAuto();
            career = newCareer;
            baseSum = StatRollMath.ClassBaseSum(career);
            shownTotal = shownBest = shownTarget = -1;
        }

        void Refresh()
        {
            var rollout = window.StatsRollout;
            if (rollout == null)
                return;

            int pool = rollout.BonusPool;
            int total = StatRollMath.SumPermanent(window.WorkingStats) + pool;

            if (total > 0 && StatRollStore.TrySetBest(total))
                window.SaveCurrentRoll();

            if (total != shownTotal)
            {
                shownTotal = total;
                totalLabel.Text = "TOTAL " + total;
                totalLabel.TextColor = BandColor(total);
            }

            int best = StatRollStore.BestSum;
            if (best != shownBest)
            {
                shownBest = best;
                bestLabel.Text = best > 0 ? "BEST " + best : "BEST --";
                bestLabel.TextColor = best > 0 ? BandColor(best) : StatRollUi.TextColor;
            }

            int target = TargetSum;
            if (target != shownTarget)
            {
                shownTarget = target;
                targetLabel.Text = target.ToString();
                targetLabel.TextColor = target == MaxSum ? StatRollUi.GoodColor : StatRollUi.TextColor;
                double chance = StatRollMath.ChanceAtLeast(target - baseSum);
                oddsLabel.Text = StatRollMath.FormatOdds(chance).ToUpperInvariant();
                StatRollUi.SetTip(targetBox, StatRollUi.GetToolTip(window),
                    "Auto-roll target (max " + MaxSum + " for this class).\r" +
                    "Chance per roll: " + StatRollMath.FormatOdds(chance) + ".\rMouse wheel changes it.");
                StatRollUi.SetTip(oddsLabel, StatRollUi.GetToolTip(window), "Chance that one reroll reaches TARGET.");
            }
        }

        Color BandColor(int total)
        {
            int extra = total - baseSum;
            if (extra >= GreatFrom)
                return StatRollUi.GoodColor;
            if (extra <= TerribleUpTo)
                return StatRollUi.BadColor;
            return StatRollUi.TextColor;
        }

        void AutoStep()
        {
            int target = TargetSum;
            int needSum = Mathf.Min(StatRollStore.BestSum + 1, target);
            if (roller.RollUntil(needSum - baseSum, AutoBudgetSeconds))
            {
                ApplyRoll();
                if (baseSum + roller.Extra >= target)
                {
                    StopAuto();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.DiceRoll);
                    return;
                }
            }
            UpdateAutoButton();
        }

        void ApplyRoll()
        {
            var rollout = window.StatsRollout;
            if (rollout == null || window.DFClass == null)
                return;
            DaggerfallStats rolled = CharacterDocument.GetClassBaseStats(window.DFClass);
            for (int i = 0; i < DaggerfallStats.Count; i++)
                rolled.SetPermanentStatValue(i, rolled.GetPermanentStatValue(i) + roller.Bonus[i]);
            rollout.SetStats(rolled, rolled, roller.Pool);
            window.RefreshSecondaryStatLabels();
        }

        void ChangeTarget(int step)
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                step *= 10;
            SetTargetBelowMax(StatRollStore.Settings.TargetBelowMax - step);
        }

        void SetTargetBelowMax(int below)
        {
            StatRollStore.Settings.TargetBelowMax = Mathf.Clamp(below, 0, StatRollMath.MaxExtra - StatRollMath.MinPool);
            StatRollStore.SaveSettings();
            shownTarget = -1;
        }

        void AutoButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (autoRolling)
            {
                StopAuto();
                return;
            }
            if (window.StatsRollout == null)
                return;
            autoRolling = true;
            roller.Attempts = 0;
            UpdateAutoButton();
        }

        void StopAuto()
        {
            if (!autoRolling)
                return;
            autoRolling = false;
            UpdateAutoButton();
        }

        void UpdateAutoButton()
        {
            if (autoButton == null)
                return;
            autoButton.Label.Text = autoRolling ? "STOP " + StatRollMath.FormatCount(roller.Attempts) : "AUTO OFF";
            autoButton.Label.TextColor = autoRolling ? StatRollUi.GoodColor : StatRollUi.TextColor;
        }
    }
}
