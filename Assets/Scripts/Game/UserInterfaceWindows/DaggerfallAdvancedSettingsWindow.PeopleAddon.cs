// Reason: add-on page of the repainted townspeople (PeopleSprites): the player chooses between the new people
// and the old ones, and whether walking people get a rounded body (ReliefSprite). Kept apart so the main
// Additionals file stays a screenful of page plumbing.
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonPeopleEnabled;
        Checkbox addonPeopleRounded;

        void BuildPeoplePage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonPeopleEnabled = BeginAddonPage("addonPeople", "door", settings.NewTownspeople);
            addonPeopleRounded = AddCheckbox("peopleRounded", settings.RoundedPeople);
            // Reason: counted once; the line is drawn every frame and must not read the disk each time
            int count = PeopleSprites.Count;
            string state = count > 0 ? string.Format(GetText("packsFound"), count) : GetText("packsMissing");
            AddInfo(GetText("peopleFiles"), GetInfo("addonPeople"), () => state);
            AddNote(GetText("addonPeopleBlurb"));
        }

        void SavePeopleSettings()
        {
            if (addonPeopleEnabled == null)
                return;
            DaggerfallUnity.Settings.NewTownspeople = addonPeopleEnabled.IsChecked;
            DaggerfallUnity.Settings.RoundedPeople = addonPeopleRounded.IsChecked;
        }
    }
}
