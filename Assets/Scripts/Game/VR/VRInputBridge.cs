// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Translates motion controller input into Daggerfall's InputManager actions,
//                  and drives UI mouse buttons while a menu is open.
//
// Fixed controls (right-handed; mirrored when LeftHanded):
//   Left stick       move (snaps to straight lines near each axis)
//   Right stick      turn
//   Both sticks held   switch classic / immersive mode (1.5 s, during play only)
//   Hold A + B (1 s)   pause menu, whatever the bindings
//   In menus: trigger = click, grip = right click, B or Menu = back
//   In the talk window: hold the other hand's trigger to speak to the NPC (NPC Minds voice input)
//
// Every button is rebindable (see VRBindings for defaults, or the pause menu's "VR Controls" window).
// Default layout:
//   Right trigger    use: draw+release bow, classic attack, else activate / talk / cast readied spell
//   Right grip       tap: activate, hold: draw or sheathe weapon
//   A                jump
//   B                tap: inventory, hold: pause menu (save / load / exit)
//   Right stick click  tap: crouch, hold: transport / horse
//   Left trigger     cast spell (spellbook); with a spell readied, releases it from the left hand
//   Left grip        recast last spell (readies it in the left hand)
//   X                tap: automap, hold: travel map
//   Y                tap: character sheet, hold: quest log
//   Left stick click tap: run until stopping, hold: recenter view
//   Menu             tap: pause menu, hold: VR controls
//
// In immersive mode a grip squeeze is first offered to physical actions (VRGripActions): touching a door or
// chest, holding a wall to climb, drawing from the hip, drawing a spell sign, or both grips to arm-swing walk.
// Those consume the press; touch, throw and grab interactions add their Daggerfall action via QueueAction.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-200)]
    public class VRInputBridge : MonoBehaviour
    {
        const float moveActionThreshold = 0.1f;
        const float pauseChordTime = 1f;
        const float modeChordTime = 1.5f;
        const string CastSpellAction = "CastSpell";

        static VRInputBridge instance;
        static readonly System.Collections.Generic.List<InputManager.Actions> queued = new System.Collections.Generic.List<InputManager.Actions>();
        static int queuedFrame = -1;

        readonly VRBindingInput bindings = new VRBindingInput();
        bool castPressHeld;
        InputManager subscribedInput;
        bool wasMoving;
        bool modeChordFired;
        float modeChordStart = -1f;
        float pauseChordStart = -1f;
        bool pauseChordFired;
        bool pushToTalkHeld;

        // UI buttons only act if pressed while the menu is open, so a gameplay press doesn't click the new menu
        readonly bool[] uiArmed = new bool[4];

        void Awake()
        {
            instance = this;
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        /// <summary>Stops the current press of a button from firing its tap or hold binding (it was used physically).</summary>
        public static void Consume(bool mainHand, VRButton button)
        {
            if (instance)
                instance.bindings.Consume(mainHand, button);
        }

        /// <summary>Adds a Daggerfall action for one frame, from a physical interaction (touch, throw, grab).</summary>
        public static void QueueAction(InputManager.Actions action)
        {
            // Reason: an action queued while paused would otherwise fire much later, when play resumes
            if (queuedFrame < Time.frameCount - 1)
                queued.Clear();
            queuedFrame = Time.frameCount;
            if (!queued.Contains(action))
                queued.Add(action);
        }

        void Update()
        {
            if (!InputManager.HasInstance || VRDevices.Instance == null)
                return;

            InputManager input = InputManager.Instance;
            if (input != subscribedInput)
            {
                Unsubscribe();
                input.OnCollectExternalInput += CollectGameplayInput;
                subscribedInput = input;
            }

            VRDevices devices = VRDevices.Instance;
            UpdateModeChord(devices);
            UpdatePauseChord(devices);
            UpdateUIButtons(input, devices);
            UpdatePushToTalk(devices);
            // Reason: runs before InputManager.Update (execution order), which then calls CollectGameplayInput
            bindings.Update(devices, VRUIPanel.IsMenuMode);
        }

        /// <summary>Holding both thumbsticks down for a moment, during play, switches classic and immersive style.</summary>
        // Reason: the switch used to happen the instant both sticks were down, also inside menus, where sticks get
        // clicked to move the menu or while trying buttons to leave a window. Classic style fixes the whole game
        // screen to the head and is remembered for later sessions, so a stray press changes how everything
        // behaves until it is noticed. It now needs a deliberate hold and never happens in a menu.
        void UpdateModeChord(VRDevices devices)
        {
            bool main = devices.MainHand.Held(VRButton.StickClick), off = devices.OffHand.Held(VRButton.StickClick);
            if (!main || !off || VRUIPanel.IsMenuMode || GameManager.IsGamePaused)
            {
                modeChordStart = -1f;
                if (!main && !off)
                    modeChordFired = false;
                return;
            }

            // Reason: consuming both clicks stops the chord also firing their own bindings on release or hold
            bindings.Consume(true, VRButton.StickClick);
            bindings.Consume(false, VRButton.StickClick);
            if (modeChordFired)
                return;
            if (modeChordStart < 0f)
                modeChordStart = Time.unscaledTime;
            if (Time.unscaledTime - modeChordStart < modeChordTime)
                return;

            modeChordFired = true;
            VRClassicMode.Toggle("both thumbsticks held down");
            VRBindingInput.Haptic(devices.MainHand, 0.7f, 0.2f);
            VRBindingInput.Haptic(devices.OffHand, 0.7f, 0.2f);
        }

        /// <summary>
        /// Holding both face buttons of the weapon hand opens the pause menu, whatever the bindings or
        /// controller layout, so save / load / exit and VR Settings can always be reached.
        /// </summary>
        void UpdatePauseChord(VRDevices devices)
        {
            VRHand main = devices.MainHand;
            bool both = main.Held(VRButton.Primary) && main.Held(VRButton.Secondary);
            if (!both)
            {
                pauseChordStart = -1f;
                pauseChordFired = false;
                return;
            }

            bindings.Consume(true, VRButton.Primary);
            bindings.Consume(true, VRButton.Secondary);
            if (pauseChordStart < 0f)
                pauseChordStart = Time.unscaledTime;
            if (pauseChordFired || Time.unscaledTime - pauseChordStart < pauseChordTime || VRUIPanel.IsMenuMode)
                return;

            pauseChordFired = true;
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenPauseOptionsDialog);
            VRBindingInput.Haptic(main, 0.6f, 0.15f);
        }

        void Unsubscribe()
        {
            if (subscribedInput)
                subscribedInput.OnCollectExternalInput -= CollectGameplayInput;
            subscribedInput = null;
        }

        void UpdateUIButtons(InputManager input, VRDevices devices)
        {
            bool menu = VRUIPanel.IsMenuMode;
            VRHand main = devices.MainHand;
            VRHand off = devices.OffHand;

            SetUIButton(input, 0, menu, main.Held(VRButton.Trigger), main.Down(VRButton.Trigger));
            SetUIButton(input, 1, menu, main.Held(VRButton.Grip), main.Down(VRButton.Grip));
            SetUIButton(input, 2, menu, false, false);
            bool backHeld = main.Held(VRButton.Secondary) || off.Held(VRButton.Menu);
            bool backDown = main.Down(VRButton.Secondary) || off.Down(VRButton.Menu);
            SetUIButton(input, 3, menu, backHeld, backDown);
        }

        /// <summary>
        /// While the talk window is on top, the off-hand trigger (unused in menus) is push-to-talk for NPC Minds.
        /// Reason: the mod is loaded at runtime, so it is told by mod message; without the mod nothing receives it.
        /// </summary>
        void UpdatePushToTalk(VRDevices devices)
        {
            bool held = VRUIPanel.IsMenuMode && DaggerfallUI.UIManager != null &&
                        DaggerfallUI.UIManager.TopWindow is UserInterface.DaggerfallTalkWindow &&
                        devices.OffHand.Held(VRButton.Trigger);
            if (held == pushToTalkHeld)
                return;
            pushToTalkHeld = held;
            if (Utility.ModSupport.ModManager.Instance != null)
                Utility.ModSupport.ModManager.Instance.SendModMessage("NPC Minds", "PushToTalk", held);
            VRBindingInput.Haptic(devices.OffHand, held ? 0.5f : 0.25f, 0.08f);
        }

        void SetUIButton(InputManager input, int button, bool menu, bool held, bool down)
        {
            if (!menu || !held)
                uiArmed[button] = false;
            else if (down)
                uiArmed[button] = true;

            input.SetExternalButton(button, uiArmed[button]);
        }

        /// <summary>
        /// Runs inside InputManager.Update, after native input is collected, only while the game is unpaused.
        /// </summary>
        void CollectGameplayInput()
        {
            VRDevices devices = VRDevices.Instance;
            InputManager input = InputManager.Instance;
            if (devices == null || VRUIPanel.IsMenuMode)
            {
                castPressHeld = false;
                return;
            }

            if (!VRTeleport.UsesStick)
                ApplyMovement(input, devices.OffHand);
            ApplyBodyMovement(input, devices);
            bool castPending = false;
            foreach (VRBindingInput.PendingAction pending in bindings.Pending)
            {
                InputManager.Actions action;
                if (pending.Action == CastSpellAction && ApplyCastFromHand(input, pending))
                    castPending = true;
                else if (pending.Action == VRBindings.Use)
                    ApplyUse(input, pending);
                else if (bindings.TryGetGameAction(pending.Action, out action))
                    input.AddAction(action);
            }
            if (!castPending)
                castPressHeld = false;

            if (queuedFrame >= Time.frameCount - 1)
            {
                foreach (InputManager.Actions action in queued)
                    input.AddAction(action);
            }
            queued.Clear();
        }

        /// <summary>Walking from swinging the arms and climbing from holding a wall (both added to any stick movement).</summary>
        static void ApplyBodyMovement(InputManager input, VRDevices devices)
        {
            float forward;
            bool run;
            if (VRArmSwing.TryGetMove(devices, out forward, out run))
            {
                input.AddAction(InputManager.Actions.MoveForwards);
                input.ApplyVerticalForce(forward);
                if (run)
                    input.AddAction(InputManager.Actions.Run);
            }

            InputManager.Actions climb;
            if (VRHandClimb.TryGetClimbAction(devices, out climb))
            {
                input.AddAction(climb);
                input.ApplyVerticalForce(climb == InputManager.Actions.MoveForwards ? 1f : -1f);
            }
        }

        /// <summary>
        /// With a spell readied in the hand, the cast button releases it instead of reopening the spellbook.
        /// Returns true when the press was used here; the rest of that press is swallowed so holding the
        /// button after the spell flies doesn't open the spellbook.
        /// </summary>
        bool ApplyCastFromHand(InputManager input, VRBindingInput.PendingAction pending)
        {
            if (castPressHeld)
                return true;
            if (!VRSpellHand.ReleasesFromHand || !pending.Edge)
                return false;

            castPressHeld = true;
            // Reason: the off hand may hold a spell waiting beside the weapon hand's; it swaps into the game's slot first
            VRHandSpells.PrepareRelease(false);
            input.AddAction(InputManager.Actions.ActivateCenterObject);
            return true;
        }

        void ApplyMovement(InputManager input, VRHand off)
        {
            if (!off.Valid)
                return;

            VRConfig config = VRSession.Config;
            Vector2 stick = off.Stick;
            float magnitude = stick.magnitude;
            if (magnitude <= config.StickDeadzone)
            {
                // Run lasts until the player stops moving, like sprint in most VR games
                if (wasMoving)
                    bindings.RunToggled = false;
                wasMoving = false;
                return;
            }
            wasMoving = true;

            // Rescale so movement starts at zero just outside the deadzone
            stick = stick / magnitude * Mathf.Clamp01((magnitude - config.StickDeadzone) / (1f - config.StickDeadzone));
            stick = SnapToAxis(stick, config.MoveAxisSnapAngle);

            if (config.ControllerRelativeMovement && VRCameraRig.Instance && VRDevices.Instance.HeadValid)
            {
                float handYaw = VRCameraRig.HeadingOf(off.Rotation);
                float headYaw = VRCameraRig.HeadingOf(VRDevices.Instance.HeadRotation);
                float offset = Mathf.DeltaAngle(headYaw, handYaw) * Mathf.Deg2Rad;
                float sin = Mathf.Sin(offset);
                float cos = Mathf.Cos(offset);
                stick = new Vector2(stick.x * cos + stick.y * sin, -stick.x * sin + stick.y * cos);
            }

            if (stick.x > moveActionThreshold)
                input.AddAction(InputManager.Actions.MoveRight);
            else if (stick.x < -moveActionThreshold)
                input.AddAction(InputManager.Actions.MoveLeft);
            if (stick.y > moveActionThreshold)
                input.AddAction(InputManager.Actions.MoveForwards);
            else if (stick.y < -moveActionThreshold)
                input.AddAction(InputManager.Actions.MoveBackwards);

            input.ApplyHorizontalForce(stick.x);
            input.ApplyVerticalForce(stick.y);

            if (bindings.RunToggled)
                input.AddAction(InputManager.Actions.Run);
        }

        /// <summary>
        /// Thumbs rarely push perfectly straight; within maxAngle of forward, back or sideways the
        /// stick moves exactly along that axis so walking forward doesn't drift into a strafe.
        /// </summary>
        static Vector2 SnapToAxis(Vector2 stick, float maxAngle)
        {
            if (maxAngle <= 0f)
                return stick;
            float angle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
            float nearest = Mathf.Round(angle / 90f) * 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(angle, nearest)) > maxAngle)
                return stick;
            float radians = nearest * Mathf.Deg2Rad;
            return new Vector2(Mathf.Round(Mathf.Sin(radians)), Mathf.Round(Mathf.Cos(radians))) * stick.magnitude;
        }

        /// <summary>
        /// Context action: draws the bow, attacks in classic mode, otherwise activates or casts the readied spell.
        /// Immersive melee attacks come from swinging the controller (VRMeleeSwing).
        /// </summary>
        static void ApplyUse(InputManager input, VRBindingInput.PendingAction pending)
        {
            if (IsBowReady())
            {
                // The physical bow only draws when the trigger was squeezed with the hand on the string;
                // anywhere else the trigger uses things, like an empty hand
                if (!VRBowPull.Active || VRBowPull.UseHeld(pending.Edge))
                    input.AddAction(InputManager.Actions.SwingWeapon);
                else
                    input.AddAction(InputManager.Actions.ActivateCenterObject);
            }
            else if (VRClassicMode.Active && IsMeleeReady())
            {
                RequestClassicAttack(pending.Hand);
            }
            else
            {
                // A spell held in the weapon hand is released from there; one in the other hand stays put
                if (VRHandSpells.Enabled && VRHandSpells.HasSpell(true))
                {
                    if (pending.Edge)
                        VRHandSpells.PrepareRelease(true);
                }
                else
                {
                    VRHandSpells.SuspendReadySpell();
                }
                input.AddAction(InputManager.Actions.ActivateCenterObject);
            }
        }

        static void RequestClassicAttack(VRHand hand)
        {
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            if (weapons.IsAttacking)
                return;

            // Reason: the stick's vertical axis is free while turning, so it picks thrust or chop like a mouse gesture;
            // otherwise a random swing matches Daggerfall's own "click to attack" mode
            WeaponManager.MouseDirections direction;
            if (hand.Stick.y > 0.6f)
                direction = WeaponManager.MouseDirections.Up;
            else if (hand.Stick.y < -0.6f)
                direction = WeaponManager.MouseDirections.Down;
            else
                direction = (WeaponManager.MouseDirections)Random.Range((int)WeaponManager.MouseDirections.UpRight, (int)WeaponManager.MouseDirections.DownRight + 1);
            weapons.RequestExternalAttack(direction);
        }

        static bool IsBowReady()
        {
            GameManager gm = GameManager.Instance;
            WeaponManager weapons = gm.WeaponManager;
            if (!weapons || weapons.Sheathed || !weapons.ScreenWeapon || weapons.ScreenWeapon.WeaponType != WeaponTypes.Bow)
                return false;
            return !(gm.PlayerEffectManager && gm.PlayerEffectManager.HasReadySpell);
        }

        static bool IsMeleeReady()
        {
            GameManager gm = GameManager.Instance;
            WeaponManager weapons = gm.WeaponManager;
            if (!weapons || weapons.Sheathed || !weapons.ScreenWeapon || weapons.ScreenWeapon.WeaponType == WeaponTypes.Bow)
                return false;
            if (gm.PlayerEffectManager && (gm.PlayerEffectManager.HasReadySpell || gm.PlayerSpellCasting.IsPlayingAnim))
                return false;
            return true;
        }
    }
}
