// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:
//
// Notes: Custom Class Library (core): optional "Saved Classes..." entry when setting is on.
//

using UnityEngine;
using System.IO;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.CustomClassLibrary;
using DaggerfallWorkshop.Localization;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements the select class window.
    /// </summary>
    public class CreateCharClassSelect : DaggerfallListPickerWindow
    {
        const int startClassDescriptionID = 2100;
        const string SavedClassesLabel = "Saved Classes...";

        List<DFCareer> classList = new List<DFCareer>();
        DFCareer selectedClass;
        int selectedClassIndex = 0;
        SavedClassTemplate selectedSavedTemplate;
        bool choseSavedClassesMenu;
        bool choseCustom;
        readonly bool libraryEnabled;

        public DFCareer SelectedClass
        {
            get { return selectedClass; }
        }

        public int SelectedClassIndex
        {
            get { return selectedClassIndex; }
        }

        public List<DFCareer> ClassList
        {
            get { return classList; }
        }

        public SavedClassTemplate SelectedSavedTemplate
        {
            get { return selectedSavedTemplate; }
        }

        public bool ChoseSavedClassesMenu
        {
            get { return choseSavedClassesMenu; }
        }

        public bool ChoseCustom
        {
            get { return choseCustom; }
        }

        public CreateCharClassSelect(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
            libraryEnabled = DaggerfallUnity.Settings.CustomClassLibrary;
        }

        protected override void Setup()
        {
            string careerName;
            base.Setup();

            string[] files = Directory.GetFiles(DaggerfallUnity.Instance.Arena2Path, "CLASS*.CFG");
            if (files != null && files.Length > 0)
            {
                for (int i = 0; i < files.Length - 1; i++)
                {
                    ClassFile classFile = new ClassFile(files[i]);
                    classList.Add(classFile.Career);
                    careerName = TextManager.Instance.GetLocalizedText(classFile.Career.Name);
                    listBox.AddItem(GrammarManager.grammarProcessor.ProcessGrammar(careerName));
                }
            }

            // Reason: archive entry only when the core Custom Class Library setting is on
            if (libraryEnabled)
                listBox.AddItem(SavedClassesLabel);

            listBox.AddItem(TextManager.Instance.GetLocalizedText("Custom"));

            OnItemPicked += DaggerfallClassSelectWindow_OnItemPicked;
        }

        void DaggerfallClassSelectWindow_OnItemPicked(int index, string className)
        {
            choseSavedClassesMenu = false;
            choseCustom = false;
            selectedSavedTemplate = null;

            int savedClassesIndex = libraryEnabled ? classList.Count : -1;
            int customIndex = libraryEnabled ? classList.Count + 1 : classList.Count;

            if (libraryEnabled && index == savedClassesIndex)
            {
                choseSavedClassesMenu = true;
                selectedClass = null;
                selectedClassIndex = -1;
                CloseWindow();
                return;
            }

            if (index == customIndex)
            {
                choseCustom = true;
                selectedClass = null;
                selectedClassIndex = -1;
                CloseWindow();
                return;
            }

            selectedClass = classList[index];
            selectedClass.Name = className;
            selectedClassIndex = index;

            TextFile.Token[] textTokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(startClassDescriptionID + index);
            DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
            messageBox.SetTextTokens(textTokens);
            messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            Button noButton = messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            noButton.ClickSound = DaggerfallUI.Instance.GetAudioClip(SoundClips.ButtonClick);
            messageBox.OnButtonClick += ConfirmClassPopup_OnButtonClick;
            uiManager.PushWindow(messageBox);

            AudioClip clip = DaggerfallUnity.Instance.SoundReader.GetAudioClip(SoundClips.SelectClassDrums);
            DaggerfallUI.Instance.AudioSource.PlayOneShot(clip, DaggerfallUnity.Settings.SoundVolume);
        }

        void ConfirmClassPopup_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                sender.CloseWindow();
                CloseWindow();
            }
            else if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.No)
            {
                selectedClass = null;
                sender.CancelWindow();
            }
        }
    }
}
