// Reason: Additionals page of the live sky (VRSky): on/off for play on a monitor, and the distant land on the
// horizon, which the headset shares. Kept apart so the main Additionals file stays a screenful of page plumbing.
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonLiveSkyEnabled;
        Checkbox addonLiveSkyLand;

        void BuildLiveSkyPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonLiveSky", localY);
            localY = AddAddonInfo(panel, GetText("addonLiveSkyBlurb"), localY);

            float prevY = y;
            y = localY;
            addonLiveSkyEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.LiveSky);
            addonLiveSkyEnabled.ToolTipText = GetText("liveSkyEnabledInfo");
            addonLiveSkyLand = AddCheckbox(panel, "liveSkyLand", VRSession.Config.SkyDistantLand);
            y = prevY;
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
