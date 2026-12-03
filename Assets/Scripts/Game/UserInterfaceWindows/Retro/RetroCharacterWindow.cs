// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The character sheet in the New Classic look ("Adventurer Dossier").

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Localization;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// The character sheet laid out as in the design picture: who the player is, the four gauges, affiliations,
    /// skills, the eight attributes, the figure in the snowy town and a bar of doors to the other windows.
    /// Every click does what it did on the stone sheet (the handlers are the stone sheet's own).
    /// Reason: a subclass, so the game keeps one character sheet and everything that opens it still works.
    /// All positions are pixels of the design picture (1672 x 941).
    /// </summary>
    public class RetroCharacterWindow : DaggerfallCharacterSheetWindow
    {
        static readonly Color headFill = new Color32(0x4A, 0x16, 0x1E, 255);

        Panel root;
        RetroLabel nameText, raceText, classText, levelText, healthText, fatigueText, weightText, goldText, guildText, bonusText;
        RetroMeter healthBar, fatigueBar, weightBar;
        readonly RetroLabel[] statValues = new RetroLabel[DaggerfallStats.Count];
        readonly RetroButton[] statRows = new RetroButton[DaggerfallStats.Count];
        Panel bonusPanel;

        // The skills written under the four headings
        const int skillRows = 4;
        readonly Panel[] skillLists = new Panel[4];
        readonly int[] skillFirst = new int[4];
        bool skillsStale;

        // Giving out the points of a new level
        DaggerfallStats startStats, workStats;
        int bonus, chosenStat;

        public RetroCharacterWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = Color.black;
            playerEntity = GameManager.Instance.PlayerEntity;

            root = new RetroPanel("Window", RetroUI.R(0, 0, RetroUI.RefWidth, RetroUI.RefHeight));
            NativePanel.Components.Add(root);
            root.Components.Add(new RetroImage("DossierStrip", RetroUI.R(0, 0, 1672, 66)));
            RetroHeading title = new RetroHeading(RetroUI.T("retroDossier"), RetroUI.R(566, 6, 532, 56), 33);
            title.Wings = 0;
            root.Components.Add(title);

            BuildIdentity();
            BuildVitals();
            BuildAffiliations();
            BuildSkills();
            BuildAttributes();
            root.Components.Add(new RetroPortrait(RetroUI.R(1107, 77, 529, 732)));
            BuildFooter();

            UpdatePlayerValues();
            characterPortrait.Refresh();
            toggleClosedBinding = InputManager.Instance.GetBinding(InputManager.Actions.CharacterSheet);
        }

        #region Layout

        void BuildIdentity()
        {
            root.Components.Add(new RetroPanel("Inset", RetroUI.R(24, 74, 686, 194)));
            root.Components.Add(new RetroImage("Crest", RetroUI.R(44, 10, 112, 172)));
            nameText = Label("", 179, 82, 510, 56, 52);
            Line(168, 141, 524, 2);
            Line(168, 180, 524, 2);
            Line(168, 219, 524, 2);
            Line(286, 146, 2, 108);
            Label(RetroUI.T("retroRace"), 182, 146, 100, 34, 28);
            Label(RetroUI.T("retroClass"), 182, 184, 100, 34, 28);
            Label(RetroUI.T("retroLevel"), 182, 222, 100, 34, 28);
            raceText = Label("", 312, 146, 384, 34, 28);
            classText = Label("", 312, 184, 384, 34, 28);
            levelText = Label("", 312, 222, 384, 34, 28);

            Cell(168, 82, 524, 56, DaggerfallShortcut.Buttons.CharacterSheetName).OnMouseClick += NameButton_OnMouseClick;
            Cell(168, 221, 524, 36, DaggerfallShortcut.Buttons.CharacterSheetLevel).OnMouseClick += LevelButton_OnMouseClick;
        }

        void BuildVitals()
        {
            root.Components.Add(new RetroPanel("Inset", RetroUI.R(24, 276, 686, 218)));
            string[] icons = { "VitalHealth", "VitalFatigue", "VitalEncumbrance", "VitalGold" };
            string[] words = { "retroHealth", "retroFatigue", "retroEncumbrance", "retroGold" };
            string[] fills = { "HealthFill", "FatigueFill", "MagickaFill", null };
            RetroLabel[] values = new RetroLabel[4];
            RetroMeter[] bars = new RetroMeter[4];
            // Reason: one row is icon, name, bar, numbers - each in its own column of one width, all centred on
            // the same line, so the bars start and end together and only their fill differs
            const float rowTop = 284, rowPitch = 50, rowHeight = 44;
            const float labelLeft = 128, labelWidth = 236, barLeft = 370, barWidth = 178, barHeight = 18, valueLeft = 554, valueWidth = 136;
            for (int i = 0; i < 4; i++)
            {
                float y = rowTop + i * rowPitch;
                root.Components.Add(new RetroImage(icons[i], RetroUI.R(49, y, 56, rowHeight), true));
                Label(RetroUI.T(words[i]), labelLeft, y, labelWidth, rowHeight, 27);
                values[i] = Label("", valueLeft, y, valueWidth, rowHeight, 24, TextAnchor.MiddleRight);
                if (fills[i] != null)
                {
                    bars[i] = new RetroMeter(fills[i], RetroUI.R(barLeft, y + (rowHeight - barHeight) * 0.5f, barWidth, barHeight));
                    root.Components.Add(bars[i]);
                }
            }
            healthText = values[0]; fatigueText = values[1]; weightText = values[2]; goldText = values[3];
            healthBar = bars[0]; fatigueBar = bars[1]; weightBar = bars[2];

            Cell(40, 282, 656, 48, DaggerfallShortcut.Buttons.CharacterSheetHealth).OnMouseClick += HealthButton_OnMouseClick;
            Cell(40, 432, 656, 48, DaggerfallShortcut.Buttons.CharacterSheetGold).OnMouseClick += GoldButton_OnMouseClick;
        }

        void BuildAffiliations()
        {
            root.Components.Add(new RetroPanel("Inset", RetroUI.R(24, 520, 686, 78)));
            root.Components.Add(new RetroHeading(RetroUI.T("retroAffiliations"), RetroUI.R(253, 501, 306, 40)));
            guildText = Label("", 44, 544, 646, 46, 24, TextAnchor.MiddleCenter);
            guildText.Heavy = false;
            Cell(32, 528, 670, 62, DaggerfallShortcut.Buttons.CharacterSheetAffiliations).OnMouseClick += AffiliationsButton_OnMouseClick;
        }

        void BuildSkills()
        {
            root.Components.Add(new RetroPanel("Inset", RetroUI.R(24, 625, 1066, 182)));
            root.Components.Add(new RetroHeading(RetroUI.T("retroSkills"), RetroUI.R(442, 605, 260, 40)));
            float[] edges = { 43, 305, 551, 799, 1073 };
            string[] words = { "retroPrimary", "retroMajor", "retroMinor", "retroMisc" };
            DaggerfallShortcut.Buttons[] keys =
            {
                DaggerfallShortcut.Buttons.CharacterSheetPrimarySkills, DaggerfallShortcut.Buttons.CharacterSheetMajorSkills,
                DaggerfallShortcut.Buttons.CharacterSheetMinorSkills, DaggerfallShortcut.Buttons.CharacterSheetMiscSkills,
            };
            for (int i = 0; i < 4; i++)
            {
                RetroButton head = new RetroButton("Button", RetroUI.T(words[i]), RetroUI.R(edges[i], 657, edges[i + 1] - edges[i], 38), 26);
                head.Frameless = true;
                head.Fill = headFill;
                head.Hotkey = DaggerfallShortcut.GetBinding(keys[i]);
                root.Components.Add(head);
                // Reason: the whole column under a heading opens that list, so the empty part is not a dead area
                RetroButton column = Cell(edges[i], 695, edges[i + 1] - edges[i], 99, DaggerfallShortcut.Buttons.None);
                if (i == 0) { head.OnMouseClick += PrimarySkillsButton_OnMouseClick; column.OnMouseClick += PrimarySkillsButton_OnMouseClick; }
                else if (i == 1) { head.OnMouseClick += MajorSkillsButton_OnMouseClick; column.OnMouseClick += MajorSkillsButton_OnMouseClick; }
                else if (i == 2) { head.OnMouseClick += MinorSkillsButton_OnMouseClick; column.OnMouseClick += MinorSkillsButton_OnMouseClick; }
                else { head.OnMouseClick += MiscSkillsButton_OnMouseClick; column.OnMouseClick += MiscSkillsButton_OnMouseClick; }

                // The skills of this heading are written over the column; the wheel moves a list longer than the column
                int index = i;
                column.OnMouseScrollUp += sender => ScrollSkills(index, -1);
                column.OnMouseScrollDown += sender => ScrollSkills(index, 1);
                skillLists[i] = new Panel();
                skillLists[i].Position = RetroUI.R(edges[i], 695, 0, 0).position;
                skillLists[i].Size = RetroUI.R(0, 0, edges[i + 1] - edges[i], 99).size;
                root.Components.Add(skillLists[i]);
            }
            Line(43, 657, 1030, 2);
            Line(43, 694, 1030, 2);
            Line(43, 793, 1030, 2);
            for (int i = 0; i < 5; i++)
                Line(edges[i] - (i == 4 ? 2 : 0), 657, 2, 138);
        }

        void BuildAttributes()
        {
            root.Components.Add(new RetroPanel("Inset", RetroUI.R(724, 105, 366, 434)));
            root.Components.Add(new RetroHeading(RetroUI.T("retroAttributes"), RetroUI.R(748, 85, 320, 40)));
            const float top = 133, pitch = 49.75f;
            for (int i = 0; i < DaggerfallStats.Count; i++)
            {
                float y = top + i * pitch;
                RetroButton row = new RetroButton("Button", "", RetroUI.R(746, y + 1, 327, pitch - 2));
                row.Frameless = true;
                row.Tag = DaggerfallUnity.TextProvider.GetStatDescriptionTextID((DFCareer.Stats)i);
                int index = i;
                row.OnMouseClick += (sender, position) => StatRow_OnMouseClick(sender, position, index);
                root.Components.Add(row);
                statRows[i] = row;
                Label(DaggerfallUnity.Instance.TextProvider.GetAbbreviatedStatName((DFCareer.Stats)i).ToUpper(), 746, y, 170, pitch, 38, TextAnchor.MiddleCenter);
                statValues[i] = Label("", 918, y, 155, pitch, 40, TextAnchor.MiddleCenter);
            }
            for (int i = 0; i <= DaggerfallStats.Count; i++)
                Line(746, top + i * pitch - 1, 327, 2);
            Line(746, top, 2, pitch * 8);
            Line(1071, top, 2, pitch * 8);
            Line(916, top + 6, 2, pitch * 8 - 12);

            // Shown only while the points of a new level are being given out
            bonusPanel = new RetroPanel("ButtonNormal", RetroUI.R(724, 546, 366, 56));
            root.Components.Add(bonusPanel);
            bonusText = new RetroLabel("", RetroUI.R(16, 0, 220, 56), 26);
            bonusPanel.Components.Add(bonusText);
            RetroButton less = new RetroButton("Slot", "", RetroUI.R(250, 6, 48, 44));
            less.Icon = RetroUI.Tex("ArrowDown");
            less.OnMouseClick += (sender, position) => GivePoint(-1);
            bonusPanel.Components.Add(less);
            RetroButton more = new RetroButton("Slot", "", RetroUI.R(306, 6, 48, 44));
            more.Icon = RetroUI.Tex("ArrowUp");
            more.OnMouseClick += (sender, position) => GivePoint(1);
            bonusPanel.Components.Add(more);
            bonusPanel.Enabled = false;
        }

        void BuildFooter()
        {
            root.Components.Add(new RetroPanel("ButtonNormal", RetroUI.R(49, 837, 1574, 69)));
            float[] edges = { 57, 390, 737, 981, 1296 };
            string[] words = { "retroInventory", "retroSpellbook", "retroLog", "retroHistory" };
            string[] icons = { "DoorInventory", "DoorSpellbook", "DoorLog", "DoorHistory" };
            RetroButton[] doors = new RetroButton[4];
            for (int i = 0; i < 4; i++)
            {
                RetroButton door = new RetroButton("Button", RetroUI.T(words[i]), RetroUI.R(edges[i], 843, edges[i + 1] - edges[i], 57), 31);
                door.Frameless = true;
                door.Icon = RetroUI.Tex(icons[i]);
                door.IconSize = 50;
                root.Components.Add(door);
                doors[i] = door;
                if (i > 0)
                    root.Components.Add(new RetroRule(RetroUI.R(edges[i] - 20, 843, 40, 57)));
                Line(edges[i + 1] - 1, 849, 2, 45);
            }
            doors[0].OnMouseClick += InventoryButton_OnMouseClick;
            doors[0].Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.CharacterSheetInventory);
            doors[0].OnKeyboardEvent += InventoryButton_OnKeyboardEvent;
            doors[1].OnMouseClick += SpellBookButton_OnMouseClick;
            doors[1].Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.CharacterSheetSpellbook);
            doors[1].OnKeyboardEvent += SpellBookButton_OnKeyboardEvent;
            doors[2].OnMouseClick += LogBookButton_OnMouseClick;
            doors[2].Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.CharacterSheetLogbook);
            doors[2].OnKeyboardEvent += LogBookButton_OnKeyboardEvent;
            doors[3].OnMouseClick += HistoryButton_OnMouseClick;
            doors[3].Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.CharacterSheetHistory);
            doors[3].OnKeyboardEvent += HistoryButton_OnKeyboardEvent;

            RetroButton exit = new RetroButton("Button", RetroUI.T("retroExit"), RetroUI.R(1323, 843, 267, 57), 33);
            exit.Selected = true;
            exit.Icon = RetroUI.Tex("DoorExit");
            exit.IconSize = 46;
            exit.OnMouseClick += ExitButton_OnMouseClick;
            exit.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.CharacterSheetExit);
            exit.OnKeyboardEvent += ExitButton_OnKeyboardEvent;
            root.Components.Add(exit);
        }

        RetroLabel Label(string text, float x, float y, float width, float height, float size, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            RetroLabel label = new RetroLabel(text, RetroUI.R(x, y, width, height), size, anchor);
            root.Components.Add(label);
            return label;
        }

        void Line(float x, float y, float width, float height)
        {
            root.Components.Add(new RetroLine(RetroUI.R(x, y, width, height)));
        }

        // An unseen area that lights up under the pointer and can be clicked
        RetroButton Cell(float x, float y, float width, float height, DaggerfallShortcut.Buttons key)
        {
            RetroButton cell = new RetroButton("Button", "", RetroUI.R(x, y, width, height));
            cell.Frameless = true;
            if (key != DaggerfallShortcut.Buttons.None)
                cell.Hotkey = DaggerfallShortcut.GetBinding(key);
            root.Components.Add(cell);
            return cell;
        }

        #endregion

        #region Values

        protected override void UpdatePlayerValues()
        {
            playerEntity = GameManager.Instance.PlayerEntity;
            if (playerEntity.ReadyToLevelUp)
                BeginLevel();

            nameLabel.Text = playerEntity.Name;
            nameText.Text = playerEntity.Name;
            raceText.Text = GrammarManager.grammarProcessor.ProcessGrammar(playerEntity.RaceTemplate.Name);
            classText.Text = playerEntity.Career.Name;
            levelText.Text = playerEntity.Level.ToString();
            goldText.Text = playerEntity.GetGoldAmount().ToString();

            // Reason: while points are given out, the gauges show what the new strength and endurance would carry
            DaggerfallStats stats = leveling ? workStats : playerEntity.Stats;
            int fatigue = playerEntity.CurrentFatigue / DaggerfallEntity.FatigueMultiplier;
            int maxFatigue = leveling ? stats.LiveStrength + stats.LiveEndurance : playerEntity.MaxFatigue / DaggerfallEntity.FatigueMultiplier;
            int weight = (int)playerEntity.CarriedWeight;
            int maxWeight = leveling ? FormulaHelper.MaxEncumbrance(stats.LiveStrength) : playerEntity.MaxEncumbrance;
            Gauge(healthText, healthBar, playerEntity.CurrentHealth, playerEntity.MaxHealth);
            Gauge(fatigueText, fatigueBar, fatigue, maxFatigue);
            Gauge(weightText, weightBar, weight, maxWeight);

            for (int i = 0; i < DaggerfallStats.Count; i++)
            {
                int live = playerEntity.Stats.GetLiveStatValue(i), lasting = playerEntity.Stats.GetPermanentStatValue(i);
                if (leveling)
                {
                    statValues[i].Text = workStats.GetPermanentStatValue(i).ToString();
                    statValues[i].Color = workStats.GetPermanentStatValue(i) > startStats.GetPermanentStatValue(i) ? RetroUI.Brass : RetroUI.Ivory;
                }
                else
                {
                    statValues[i].Text = live.ToString();
                    statValues[i].Color = live < lasting ? DaggerfallUI.DaggerfallUnityStatDrainedTextColor :
                        live > lasting ? DaggerfallUI.DaggerfallUnityStatIncreasedTextColor : RetroUI.Ivory;
                }
                statRows[i].Selected = leveling && i == chosenStat;
            }

            bonusPanel.Enabled = leveling;
            bonusText.Text = string.Format(RetroUI.T("retroBonus"), bonus);

            List<IGuild> guilds = GameManager.Instance.GuildManager.GetMemberships();
            List<string> names = new List<string>();
            foreach (IGuild guild in guilds)
                names.Add(guild.GetAffiliation());
            // Reason: an empty box reads as a fault; the game's own sentence says there are none
            guildText.Text = names.Count == 0 ? RetroUI.T("retroNoAffiliations") : string.Join("   \u2022   ", names.ToArray());
            guildText.Color = names.Count == 0 ? RetroUI.Dim : RetroUI.Ivory;
            skillsStale = true;
        }

        List<DFCareer.Skills> SkillsOf(int column)
        {
            return column == 0 ? playerEntity.GetPrimarySkills() : column == 1 ? playerEntity.GetMajorSkills() :
                column == 2 ? playerEntity.GetMinorSkills() : playerEntity.GetMiscSkills();
        }

        void ScrollSkills(int column, int step)
        {
            int last = Mathf.Max(0, SkillsOf(column).Count - skillRows);
            int next = Mathf.Clamp(skillFirst[column] + step, 0, last);
            if (next == skillFirst[column])
                return;
            skillFirst[column] = next;
            skillsStale = true;
        }

        public override void Update()
        {
            base.Update();
            // Reason: the wheel arrives while the parts are being walked; the rows are rebuilt here, after that walk
            if (skillsStale)
            {
                skillsStale = false;
                FillSkills();
            }
        }

        // Writes the player's own skills under the four headings: name and rating, taken from the character
        // being played (a custom class has the skills its maker gave it).
        void FillSkills()
        {
            for (int c = 0; c < 4; c++)
            {
                Panel list = skillLists[c];
                if (list == null)
                    return;
                list.Components.Clear();
                List<DFCareer.Skills> skills = SkillsOf(c);
                float width = list.Size.x / RetroUI.Unit;
                if (skills.Count == 0)
                {
                    RetroLabel none = new RetroLabel(RetroUI.T("retroNoSkills"), RetroUI.R(8, 0, width - 16, 99), 20, TextAnchor.MiddleCenter);
                    none.Color = RetroUI.Dim;
                    none.Heavy = false;
                    none.Wrap = true;
                    list.Components.Add(none);
                    continue;
                }
                skillFirst[c] = Mathf.Clamp(skillFirst[c], 0, Mathf.Max(0, skills.Count - skillRows));
                for (int i = 0; i < skillRows && skillFirst[c] + i < skills.Count; i++)
                {
                    DFCareer.Skills skill = skills[skillFirst[c] + i];
                    Color color = playerEntity.GetSkillRecentlyIncreased(skill) ? RetroUI.Brass : RetroUI.Ivory;
                    RetroLabel name = new RetroLabel(DaggerfallUnity.Instance.TextProvider.GetSkillName(skill), RetroUI.R(14, 2 + i * 24, width - 80, 24), 21);
                    name.Color = color;
                    list.Components.Add(name);
                    RetroLabel rating = new RetroLabel(playerEntity.Skills.GetLiveSkillValue(skill).ToString(), RetroUI.R(width - 84, 2 + i * 24, 52, 24), 21, TextAnchor.MiddleRight);
                    rating.Color = color;
                    list.Components.Add(rating);
                }
                // Small arrows at the edge say there is more above or below
                if (skillFirst[c] > 0)
                    list.Components.Add(new RetroImage("ArrowUp", RetroUI.R(width - 24, 5, 16, 16)));
                if (skillFirst[c] + skillRows < skills.Count)
                    list.Components.Add(new RetroImage("ArrowDown", RetroUI.R(width - 24, 78, 16, 16)));
            }
        }

        static void Gauge(RetroLabel text, RetroMeter bar, int now, int most)
        {
            text.Text = string.Format("{0} / {1}", now, most);
            bar.Amount = most > 0 ? (float)now / most : 0;
        }

        #endregion

        #region A new level

        // Same sums as the stone sheet: one more level, more health, and a pool of points to give to attributes
        void BeginLevel()
        {
            leveling = true;
            DaggerfallUI.Instance.PlayOneShot(levelUpSound);
            if (!playerEntity.OghmaLevelUp)
            {
                bonus = FormulaHelper.BonusPool();
                playerEntity.Level++;
                playerEntity.MaxHealth = playerEntity.RawMaxHealth + FormulaHelper.CalculateHitPointsPerLevelUp(playerEntity);
            }
            else
                bonus = oghmaBonusPool;
            startStats = playerEntity.Stats.Clone();
            workStats = playerEntity.Stats.Clone();
            chosenStat = 0;
            playerEntity.ReadyToLevelUp = false;
            playerEntity.OghmaLevelUp = false;
        }

        void StatRow_OnMouseClick(BaseScreenComponent sender, Vector2 position, int index)
        {
            if (!leveling)
            {
                StatButton_OnMouseClick(sender, position);
                return;
            }
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            chosenStat = index;
            UpdatePlayerValues();
        }

        // Moves one point between the pool and the chosen attribute; never below what the player had
        void GivePoint(int step)
        {
            if (!leveling)
                return;
            int value = workStats.GetPermanentStatValue(chosenStat);
            if (step > 0 && (bonus <= 0 || value >= FormulaHelper.MaxStatValue()))
                return;
            if (step < 0 && value <= startStats.GetPermanentStatValue(chosenStat))
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            workStats.SetPermanentStatValue(chosenStat, value + step);
            bonus -= step;
            UpdatePlayerValues();
        }

        protected override bool CheckIfDoneLeveling()
        {
            if (!leveling)
            {
                if (playerEntity != null)
                    playerEntity.ResetSkillsRecentlyRaised();
                return true;
            }
            if (bonus > 0 && !workStats.IsAllMax())
            {
                DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
                messageBox.SetText(TextManager.Instance.GetLocalizedText("mustDistributeBonusPoints"));
                messageBox.ClickAnywhereToClose = true;
                messageBox.Show();
                return false;
            }
            leveling = false;
            playerEntity.Stats = workStats;
            UpdatePlayerValues();
            return true;
        }

        #endregion

        protected override void ShowSkillsDialog(List<DFCareer.Skills> skills, bool twoColumn = false)
        {
            // Reason: the stone sheet hands over a list; the new window has all four lists on tabs, so find which one this is
            int tab = 3;
            if (!twoColumn && skills.Count > 0)
            {
                if (playerEntity.GetPrimarySkills().Contains(skills[0])) tab = 0;
                else if (playerEntity.GetMajorSkills().Contains(skills[0])) tab = 1;
                else if (playerEntity.GetMinorSkills().Contains(skills[0])) tab = 2;
            }
            uiManager.PushWindow(new RetroSkillsWindow(uiManager, this, tab));
        }
    }
}
