// Reason: add-on page of the live sky (VRSky): on/off for play on a monitor, and the distant land on the
// horizon, which the headset shares. Kept apart so the main Additionals file stays a screenful of page plumbing.
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonLiveSkyEnabled;
        Checkbox addonLiveSkyLand;

        void BuildLiveSkyPage()
        {
            addonLiveSkyEnabled = BeginAddonPage("addonLiveSky", "key", DaggerfallUnity.Settings.LiveSky);
            addonLiveSkyLand = AddCheckbox("liveSkyLand", VRSession.Config.SkyDistantLand);
            AddNote(GetText("addonLiveSkyBlurb") + " " + GetText("liveSkyEnabledInfo"));
        }

        /// <summary>
        /// Takes the page's boxes into the settings. The distant land lives in the VR settings file (the headset
        /// uses it too), which the caller saves right after.
        /// </summary>
        void SaveLiveSkySettings()
        {
            if (addonLiveSkyEnabled == null)
                return;
            DaggerfallUnity.Settings.LiveSky = addonLiveSkyEnabled.IsChecked;
            VRSession.Config.SkyDistantLand = addonLiveSkyLand.IsChecked;
        }
    }
}
