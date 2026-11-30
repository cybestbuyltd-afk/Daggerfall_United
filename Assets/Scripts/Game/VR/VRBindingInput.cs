// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Runs the user's button bindings: tap / long-press detection per button, VR-only
//                  actions immediately, and Daggerfall actions queued for InputManager's collection step.
//

using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRBindingInput
    {
        public const float LongPressTime = 0.6f;

        class ButtonState
        {
            public bool Armed;      // Press began during gameplay, so it may act
            public bool Consumed;   // Hold already fired, or a chord used the press
        }

        public struct PendingAction
        {
            public string Action;
            public VRHand Hand;
            public bool Edge;       // First frame of the press (tap-only bindings repeat every frame while held)
        }

        readonly Dictionary<string, ButtonState> states = new Dictionary<string, ButtonState>();
        readonly Dictionary<string, InputManager.Actions> parsedActions = new Dictionary<string, InputManager.Actions>();
        readonly List<PendingAction> pending = new List<PendingAction>();

        /// <summary>Daggerfall actions (and Use) produced this frame, applied while InputManager collects input.</summary>
        public List<PendingAction> Pending { get { return pending; } }

        /// <summary>Set by a ToggleRun binding; the bridge clears it when the player stops moving.</summary>
        public bool RunToggled { get; set; }

        /// <summary>Stops a press from firing its tap or hold action (used by the classic-mode chord).</summary>
        public void Consume(bool mainHand, VRButton button)
        {
            GetState(VRBindings.Key(mainHand, button)).Consumed = true;
        }

        public void Update(VRDevices devices, bool menuMode)
        {
            pending.Clear();
            foreach (VRBinding binding in VRSession.Config.Bindings)
            {
                bool mainHand;
                VRButton button;
                if (!VRBindings.TryParseKey(binding.Button, out mainHand, out button))
                    continue;

                VRHand hand = mainHand ? devices.MainHand : devices.OffHand;
                ButtonState state = GetState(binding.Button);
                if (!hand.Valid)
                {
                    state.Armed = false;
                    continue;
                }

                if (hand.Down(button))
                    state.Armed = !menuMode;
                // Reason: a menu opened mid-press (e.g. by this very hold) must not see the release as a tap
                if (menuMode)
                    state.Armed = false;

                bool hasHold = !string.IsNullOrEmpty(binding.Hold);
                if (hand.Held(button))
                {
                    if (!state.Armed || state.Consumed)
                        continue;
                    if (!hasHold)
                    {
                        Fire(binding.Tap, hand, hand.Down(button));
                    }
                    else if (hand.HeldTime(button) > LongPressTime)
                    {
                        Fire(binding.Hold, hand, true);
                        state.Consumed = true;
                    }
                }
                else
                {
                    if (hand.Up(button) && hasHold && state.Armed && !state.Consumed)
                        Fire(binding.Tap, hand, true);
                    state.Armed = false;
                    state.Consumed = false;
                }
            }
        }

        /// <summary>
        /// VR actions run once per press (edge); Daggerfall actions are queued every frame they are active.
        /// </summary>
        void Fire(string action, VRHand hand, bool edge)
        {
            switch (action)
            {
                case VRBindings.None:
                case null:
                    return;
                case VRBindings.ToggleRun:
                    if (edge)
                        RunToggled = !RunToggled;
                    return;
                case VRBindings.Recenter:
                    if (edge && VRCameraRig.Instance)
                    {
                        VRCameraRig.Instance.Recenter();
                        Haptic(hand, 0.5f, 0.15f);
                    }
                    return;
                case VRBindings.ToggleClassicMode:
                    if (edge)
                        VRClassicMode.Toggle("button bound to ToggleClassicMode");
                    return;
                case VRBindings.VRControls:
                    if (edge)
                        VRControlsWindow.Open();
                    return;
                case VRBindings.VRSettings:
                    if (edge)
                        VRSettingsWindow.Open();
                    return;
                case VRBindings.ReadyOffHand:
                    if (edge)
                        VRWeaponModels.ToggleOffHand(hand);
                    return;
                default:
                    pending.Add(new PendingAction { Action = action, Hand = hand, Edge = edge });
                    return;
            }
        }

        /// <summary>Converts a binding's action name to InputManager.Actions (cached; false if unknown).</summary>
        public bool TryGetGameAction(string action, out InputManager.Actions result)
        {
            if (parsedActions.TryGetValue(action, out result))
                return result != InputManager.Actions.Unknown;
            try
            {
                result = (InputManager.Actions)Enum.Parse(typeof(InputManager.Actions), action);
            }
            catch (ArgumentException)
            {
                Debug.LogWarningFormat("DaggerfallVR: unknown binding action '{0}'", action);
                result = InputManager.Actions.Unknown;
            }
            parsedActions[action] = result;
            return result != InputManager.Actions.Unknown;
        }

        ButtonState GetState(string key)
        {
            ButtonState state;
            if (!states.TryGetValue(key, out state))
            {
                state = new ButtonState();
                states[key] = state;
            }
            return state;
        }

        public static void Haptic(VRHand hand, float amplitude, float seconds)
        {
            if (VRSession.Config.Haptics)
                hand.Haptic(amplitude, seconds);
        }
    }
}
