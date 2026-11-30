// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Keeps the player's body out of flat sprites (trees, bushes, rocks, lamps, barrels, standing people).
//                  Daggerfall lets the player walk through them because they have no collider; in VR walking into a
//                  tree you can see in 3D feels wrong. Runs after the game's movement each physics step and moves the
//                  character controller back out sideways, so walls still stop the push like any other move.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    // Reason: after PlayerMotor's FixedUpdate (default order 0), so this step's walking is already applied
    [DefaultExecutionOrder(100)]
    public class VRBodyObstacles : MonoBehaviour
    {
        const float maxObstacleRadius = 0.45f;      // Wide tree sprites: block at the trunk, not the whole crown
        const float minStepHeight = 0.4f;           // Sprites lower than this above the feet are stepped over
        const float maxStep = 0.3f;                 // Per physics step, so being pushed out of a sprite never jumps

        void FixedUpdate()
        {
            if (!VRSession.Config.BodyCollision || !GameManager.HasInstance || GameManager.IsGamePaused)
                return;
            // Reason: during Travel Options' accelerated travel its autopilot walks a straight line and cannot steer
            // round a tree sprite, so blocking at the trunk left the player stuck for the whole trip; the flat game
            // walks through sprites, so travel does here too
            if (VRUIPanel.IsOverlayWindow)
                return;
            PlayerMotor motor = GameManager.Instance.PlayerMotor;
            CharacterController controller = motor ? motor.controller : null;
            if (!controller || !controller.enabled)
                return;

            Vector3 centre = controller.transform.TransformPoint(controller.center);
            float half = controller.height * 0.5f;
            float bottom = centre.y - half;
            VRWorldObstacles.Refresh(centre);
            Vector3 push = VRWorldObstacles.PushOut(centre, bottom, centre.y + half, controller.radius,
                                                    bottom + Mathf.Max(controller.stepOffset, minStepHeight), maxObstacleRadius);
            if (push.sqrMagnitude > 0.000001f)
                controller.Move(Vector3.ClampMagnitude(push, maxStep));
        }
    }
}
