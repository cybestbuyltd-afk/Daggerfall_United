// Reason: core port — list picker for previously saved custom classes.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.CustomClassLibrary
{
    public class SavedClassPickerWindow : DaggerfallListPickerWindow
    {
        readonly List<SavedClassTemplate> templates = new List<SavedClassTemplate>();
        SavedClassTemplate pickedTemplate;
        bool confirmed;

        public SavedClassTemplate PickedTemplate { get { return pickedTemplate; } }
        public bool Confirmed { get { return confirmed; } }

        public SavedClassPickerWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous = null)
            : base(uiManager, previous)
        {
        }

        protected override void Setup()
        {
            base.Setup();

            templates.Clear();
            templates.AddRange(SavedClassStore.LoadAll());

            if (templates.Count == 0)
                listBox.AddItem("(no saved classes)");
            else
            {
                foreach (SavedClassTemplate template in templates)
                    listBox.AddItem(template.DisplayName);
            }

            OnItemPicked += OnSavedClassPicked;
        }

        void OnSavedClassPicked(int index, string itemName)
        {
            if (templates.Count == 0)
            {
                DaggerfallMessageBox emptyBox = new DaggerfallMessageBox(uiManager, this);
                emptyBox.SetText("No saved custom classes yet.\nCreate a Custom class and choose Yes when asked to save it.");
                emptyBox.ClickAnywhereToClose = true;
                emptyBox.Show();
                return;
            }

            if (index < 0 || index >= templates.Count)
                return;

            pickedTemplate = templates[index];

            DaggerfallMessageBox confirm = new DaggerfallMessageBox(uiManager, this);
            confirm.SetText("Use saved class '" + pickedTemplate.DisplayName + "'?");
            confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            Button no = confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            no.ClickSound = DaggerfallUI.Instance.GetAudioClip(SoundClips.ButtonClick);
            confirm.OnButtonClick += Confirm_OnButtonClick;
            uiManager.PushWindow(confirm);
        }

        void Confirm_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons button)
        {
            if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                confirmed = true;
                sender.CloseWindow();
                CloseWindow();
            }
            else
            {
                pickedTemplate = null;
                confirmed = false;
                sender.CancelWindow();
            }
        }
    }
}
