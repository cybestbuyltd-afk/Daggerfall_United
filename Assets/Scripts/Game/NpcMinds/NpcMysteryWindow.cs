// NPC Minds - the case file (J > Mystery): what happened, the clues found so far, and the suspects to accuse.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public class NpcMysteryWindow : DaggerfallListPickerWindow
    {
        readonly Mystery m;
        readonly List<string> accuse = new List<string>();   // key per row, null = not a suspect row

        public NpcMysteryWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, Mystery mystery) : base(uiManager, previous)
        {
            m = mystery;
        }

        protected override void Setup()
        {
            base.Setup();
            Row("-- " + NpcMystery.Title(m) + " (" + m.Town + ") --", null);
            Row("Clues found: " + m.Found.Count + (m.Found.Count == 0 ? " - ask the townsfolk what they saw" : ""), null);
            foreach (string f in m.Found)
                Row("  " + f, null);
            Row("-- Accuse (pick one) --", null);
            foreach (string key in m.Suspects)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p != null)
                    Row(p.Name + " - " + (p.Gender == "Male" ? "man" : "woman") + ", " + p.Race + ", " + p.Occupation, key);
            }
            OnItemPicked += (index, item) =>
            {
                if (index < 0 || index >= accuse.Count)
                    return;
                if (accuse[index] == null)
                {
                    if (index >= 2 && index < 2 + m.Found.Count)
                        Show(m.Found[index - 2]);
                    return;
                }
                Confirm(accuse[index]);
            };
        }

        void Row(string text, string key)
        {
            listBox.AddItem(NpcTownJournal.Short(text));
            accuse.Add(key);
        }

        void Show(string text)
        {
            var box = new DaggerfallMessageBox(uiManager, this, true);
            box.SetText(QuestForge.Wrap(text, 48).ToArray());
            box.ClickAnywhereToClose = true;
            box.Show();
        }

        void Confirm(string key)
        {
            NpcProfile p = NpcProfileStore.FindByKey(key);
            if (p == null)
                return;
            string text = "Accuse " + p.Name + " before the watch?\n\nIf you are wrong, an innocent goes to jail - and the town will not forget it.";
            var box = NpcPlanChoice.YesNo(text, this);
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                    return;
                NpcMystery.Accuse(key);
                CloseWindow();
            };
            box.Show();
        }
    }
}
