// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           User-assignable controller button bindings: data, defaults and display names.
//

using System;
using System.Collections.Generic;
using System.Text;

namespace DaggerfallWorkshop.Game.VR
{
    /// <summary>
    /// One controller button. Tap fires on a short press; Hold fires once after a long press.
    /// With an empty Hold, Tap fires continuously for as long as the button is held.
    /// </summary>
    [Serializable]
    public class VRBinding
    {
        public string Button;   // "Main.Trigger", "Off.Secondary", ... (Main = weapon hand)
        public string Tap = "";
        public string Hold = "";

        public VRBinding() { }

        public VRBinding(bool mainHand, VRButton button, string tap, string hold = "")
        {
            Button = VRBindings.Key(mainHand, button);
            Tap = tap;
            Hold = hold;
        }
    }

    public static class VRBindings
    {
        // VR-only actions, alongside every InputManager.Actions name
        public const string None = "";
        public const string Use = "Use";                         // Bow draw, classic attack, else activate
        public const string ToggleRun = "ToggleRun";             // Run until the stick is released
        public const string Recenter = "Recenter";
        public const string ToggleClassicMode = "ToggleClassicMode";
        public const string VRControls = "VRControls";           // Opens the binding editor
        public const string VRSettings = "VRSettings";           // Opens the VR settings menu
        public const string ReadyOffHand = "ReadyOffHand";       // Puts away / draws the off-hand shield or weapon

        public static readonly VRButton[] Buttons =
        {
            VRButton.Trigger, VRButton.Grip, VRButton.Primary, VRButton.Secondary, VRButton.StickClick, VRButton.Menu,
        };

        /// <summary>Actions offered by the in-game editor, in display order.</summary>
        public static readonly string[] PickableActions =
        {
            None, Use, "Escape", "ActivateCenterObject", "ReadyWeapon", ReadyOffHand, "SwingWeapon", "SwitchHand",
            "Jump", "Crouch", "Sneak", "Run", ToggleRun, "AutoRun", "Transport", "Rest",
            "CastSpell", "RecastSpell", "AbortSpell", "UseMagicItem",
            "Inventory", "CharacterSheet", "Status", "LogBook", "NoteBook", "AutoMap", "TravelMap",
            "StealMode", "GrabMode", "InfoMode", "TalkMode", "FloatUp", "FloatDown",
            "QuickSave", "QuickLoad", Recenter, ToggleClassicMode, VRSettings, VRControls,
        };

        public static string Key(bool mainHand, VRButton button)
        {
            return (mainHand ? "Main." : "Off.") + button;
        }

        public static bool TryParseKey(string key, out bool mainHand, out VRButton button)
        {
            mainHand = false;
            button = VRButton.Trigger;
            if (string.IsNullOrEmpty(key))
                return false;
            int dot = key.IndexOf('.');
            if (dot <= 0)
                return false;
            mainHand = key.Substring(0, dot) == "Main";
            try
            {
                button = (VRButton)Enum.Parse(typeof(VRButton), key.Substring(dot + 1));
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public static List<VRBinding> Defaults()
        {
            return new List<VRBinding>
            {
                new VRBinding(true, VRButton.Trigger, Use),
                new VRBinding(true, VRButton.Grip, "ActivateCenterObject", "ReadyWeapon"),
                new VRBinding(true, VRButton.Primary, "Jump"),
                new VRBinding(true, VRButton.Secondary, "Inventory", "Escape"),
                new VRBinding(true, VRButton.StickClick, "Crouch", "Transport"),
                new VRBinding(true, VRButton.Menu, "Escape", VRSettings),
                new VRBinding(false, VRButton.Trigger, "CastSpell"),
                new VRBinding(false, VRButton.Grip, "RecastSpell", ReadyOffHand),
                new VRBinding(false, VRButton.Primary, "AutoMap", "TravelMap"),
                new VRBinding(false, VRButton.Secondary, "CharacterSheet", "LogBook"),
                new VRBinding(false, VRButton.StickClick, ToggleRun, Recenter),
                new VRBinding(false, VRButton.Menu, "Escape", VRSettings),
            };
        }

        /// <summary>Adds any button missing from the user's file (new install or older version).</summary>
        public static void EnsureComplete(VRConfig config)
        {
            if (config.Bindings == null)
                config.Bindings = new List<VRBinding>();
            config.Bindings.RemoveAll(b => b == null);
            foreach (VRBinding binding in config.Bindings)
            {
                binding.Tap = binding.Tap ?? None;
                binding.Hold = binding.Hold ?? None;
            }
            foreach (VRBinding fallback in Defaults())
            {
                if (Find(config, fallback.Button) == null)
                    config.Bindings.Add(fallback);
            }
        }

        public static void ResetToDefaults(VRConfig config)
        {
            config.Bindings = Defaults();
        }

        public static VRBinding Find(VRConfig config, string key)
        {
            foreach (VRBinding binding in config.Bindings)
            {
                if (binding.Button == key)
                    return binding;
            }
            return null;
        }

        /// <summary>Physical name such as "Right Trigger" or "Left X", following the handedness setting.</summary>
        public static string ButtonName(bool mainHand, VRButton button)
        {
            bool right = mainHand != VRSession.Config.LeftHanded;
            string side = right ? "Right" : "Left";
            switch (button)
            {
                case VRButton.Primary: return side + (right ? " A" : " X");
                case VRButton.Secondary: return side + (right ? " B" : " Y");
                case VRButton.StickClick: return side + " Stick Click";
                default: return side + " " + button;
            }
        }

        public static string ActionName(string action)
        {
            switch (action ?? None)
            {
                case None: return "-";
                case Use: return "Use / Attack";
                case "Escape": return "Pause Menu";
                case "ActivateCenterObject": return "Activate";
                case VRControls: return "VR Controls";
                case VRSettings: return "VR Settings";
                case ReadyOffHand: return "Ready Off Hand";
                case ToggleClassicMode: return "Classic Mode";
                default: return SplitWords(action);
            }
        }

        static string SplitWords(string name)
        {
            StringBuilder sb = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
                    sb.Append(' ');
                sb.Append(name[i]);
            }
            return sb.ToString();
        }
    }
}
