// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Which windows the New Classic UI draws itself.

using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// The windows that have a New Classic version. The window factory asks here each time it makes a window.
    /// Reason: asked at the moment a window is made (not registered once), so switching the look on or off in the
    /// settings counts at once and the registered windows of the game and of mods are left as they are.
    /// </summary>
    public static class RetroWindows
    {
        static readonly Dictionary<UIWindowType, Type> windows = new Dictionary<UIWindowType, Type>()
        {
            { UIWindowType.PauseOptions, typeof(RetroPauseWindow) },
            { UIWindowType.CharacterSheet, typeof(RetroCharacterWindow) },
            { UIWindowType.SpellBook, typeof(RetroSpellBookWindow) },
            { UIWindowType.Inventory, typeof(RetroInventoryWindow) },
        };

        /// <summary>The class to make for a kind of window: the New Classic one while that look is on, else the registered one.</summary>
        public static Type Pick(UIWindowType windowType, Type registered)
        {
            Type retro;
            if (RetroUI.Windows && windows.TryGetValue(windowType, out retro))
                return retro;
            return registered;
        }
    }
}
