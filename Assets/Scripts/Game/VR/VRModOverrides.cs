// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Limits that mods (such as Performance Tuning) can set for this session without changing the
//                  player's saved VR settings. Mods set these by reflection, so the same mod also loads in the
//                  flat game, where this class doesn't exist. Zero means no override.
//

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRModOverrides
    {
        /// <summary>Highest render resolution (eye texture scale); lower VR settings still win.</summary>
        public static float MaxRenderScale;

        /// <summary>Lowest dynamic resolution, used instead of the VR setting.</summary>
        public static float MinDynamicResolution;

        /// <summary>Share of wilderness trees and plants kept (0 to 1), applied to terrain tiles built from now on.</summary>
        public static float NatureAmount;
    }
}
