// Reason: Custom Class Library hooks kept in a partial so the main wizard stays under 500 lines.
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.CustomClassLibrary;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class StartNewGameWizard
    {
        void SetSavedClassPickerWindow()
        {
            if (savedClassPickerWindow != null)
                savedClassPickerWindow.OnClose -= SavedClassPickerWindow_OnClose;

            savedClassPickerWindow = new SavedClassPickerWindow(uiManager, createCharRaceSelectWindow);
            savedClassPickerWindow.OnClose += SavedClassPickerWindow_OnClose;
            wizardStage = WizardStages.SavedClassPicker;
            uiManager.PushWindow(savedClassPickerWindow);
        }

        void SavedClassPickerWindow_OnClose()
        {
            if (savedClassPickerWindow != null && savedClassPickerWindow.Confirmed && savedClassPickerWindow.PickedTemplate != null)
            {
                ApplySavedTemplate(savedClassPickerWindow.PickedTemplate);
                SetChooseBioWindow();
            }
            else
            {
                SetClassSelectWindow();
            }
        }

        void ApplySavedTemplate(SavedClassTemplate template)
        {
            characterDocument.isCustom = true;
            characterDocument.career = template.Career;
            characterDocument.career.Name = string.IsNullOrEmpty(template.DisplayName) ? template.Career.Name : template.DisplayName;
            characterDocument.classIndex = BiogFile.GetClassAffinityIndex(characterDocument.career, createCharClassSelectWindow.ClassList);
            characterDocument.reputationMerchants = template.ReputationMerchants;
            characterDocument.reputationCommoners = template.ReputationCommoners;
            characterDocument.reputationScholars = template.ReputationScholars;
            characterDocument.reputationNobility = template.ReputationNobility;
            characterDocument.reputationUnderworld = template.ReputationUnderworld;
        }

        void CreateCharCustomClassWindow_OnClose()
        {
            if (!createCharCustomClassWindow.Cancelled)
            {
                characterDocument.career = createCharCustomClassWindow.CreatedClass;
                characterDocument.career.Name = createCharCustomClassWindow.ClassName;
                characterDocument.classIndex = BiogFile.GetClassAffinityIndex(characterDocument.career, createCharClassSelectWindow.ClassList);

                characterDocument.reputationMerchants = createCharCustomClassWindow.MerchantsRep;
                characterDocument.reputationCommoners = createCharCustomClassWindow.PeasantsRep;
                characterDocument.reputationScholars = createCharCustomClassWindow.ScholarsRep;
                characterDocument.reputationNobility = createCharCustomClassWindow.NobilityRep;
                characterDocument.reputationUnderworld = createCharCustomClassWindow.UnderworldRep;

                characterDocument.career.Strength = createCharCustomClassWindow.Stats.WorkingStats.LiveStrength;
                characterDocument.career.Intelligence = createCharCustomClassWindow.Stats.WorkingStats.LiveIntelligence;
                characterDocument.career.Willpower = createCharCustomClassWindow.Stats.WorkingStats.LiveWillpower;
                characterDocument.career.Agility = createCharCustomClassWindow.Stats.WorkingStats.LiveAgility;
                characterDocument.career.Endurance = createCharCustomClassWindow.Stats.WorkingStats.LiveEndurance;
                characterDocument.career.Personality = createCharCustomClassWindow.Stats.WorkingStats.LivePersonality;
                characterDocument.career.Speed = createCharCustomClassWindow.Stats.WorkingStats.LiveSpeed;
                characterDocument.career.Luck = createCharCustomClassWindow.Stats.WorkingStats.LiveLuck;

                if (DaggerfallUnity.Settings.CustomClassLibrary)
                    PromptSaveCustomClass();
                else
                    SetChooseBioWindow();
            }
            else
            {
                SetClassSelectWindow();
            }
        }

        void PromptSaveCustomClass()
        {
            DaggerfallMessageBox savePrompt = new DaggerfallMessageBox(uiManager, this);
            savePrompt.SetText("Save custom class '" + characterDocument.career.Name + "'\nfor reuse in future new games?");
            savePrompt.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            Button noButton = savePrompt.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            noButton.ClickSound = DaggerfallUI.Instance.GetAudioClip(SoundClips.ButtonClick);
            savePrompt.OnButtonClick += SaveCustomClassPrompt_OnButtonClick;
            savePrompt.Show();
        }

        void SaveCustomClassPrompt_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons button)
        {
            if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                SavedClassTemplate template = SavedClassTemplate.FromCareer(
                    characterDocument.career,
                    characterDocument.reputationMerchants,
                    characterDocument.reputationCommoners,
                    characterDocument.reputationScholars,
                    characterDocument.reputationNobility,
                    characterDocument.reputationUnderworld);

                if (SavedClassStore.Save(template))
                    DaggerfallUI.AddHUDText("Saved class '" + template.DisplayName + "'");
            }

            sender.CloseWindow();
            SetChooseBioWindow();
        }
    }
}
