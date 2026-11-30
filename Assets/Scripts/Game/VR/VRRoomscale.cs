// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Roomscale: walking around the real room moves the character, so the body stays under the head
//                  instead of the head drifting away from it. The body is moved through the game's character
//                  controller, so walls still stop it; the head can then lean on only as far as the lean limit.
//
//                  Head-in-wall fade: pushing the head into a wall (or leaning through one) darkens the view,
//                  so geometry can't be peeked through. It clears as soon as the head is back out.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-260)]
    public class VRRoomscale : MonoBehaviour
    {
        const float minStep = 0.02f;                // Head walks this far before the body follows (stops jitter)
        const float headRadius = 0.12f;
        const float fadeDistance = 0.12f;
        const float fadeSpeed = 5f;

        readonly Collider[] overlaps = new Collider[8];
        int worldMask;
        Transform fade;
        Material fadeMaterial;
        float fadeAlpha;

        void Awake()
        {
            worldMask = ~(1 << LayerMask.NameToLayer("Player"));
            fadeMaterial = VRMaterials.CreateOverlay(new Color(0, 0, 0, 0), null, -3);
            fade = VRMaterials.CreateQuad("VR Head In Wall", transform, fadeMaterial).transform;
            fade.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (VRSession.Config.Roomscale && CanFollow())
                FollowHead(rig);
            UpdateFade(rig);
        }

        static bool CanFollow()
        {
            if (!VRGripActions.InGameplay() || !VRCameraRig.Instance)
                return false;
            GameManager gm = GameManager.Instance;
            PlayerMotor motor = gm.PlayerMotor;
            CharacterController controller = gm.PlayerController;
            if (!motor || !controller || !controller.enabled)
                return false;
            // Reason: on horseback or on a wall the body is held by the game, and dead bodies don't walk
            return !motor.IsRiding && !motor.IsClimbing && !gm.PlayerDeath.DeathInProgress;
        }

        static void FollowHead(VRCameraRig rig)
        {
            Vector3 walk;
            if (!rig.TryGetHeadWalk(out walk) || walk.magnitude < minStep)
                return;

            CharacterController controller = GameManager.Instance.PlayerController;
            Vector3 before = controller.transform.position;
            controller.Move(walk);
            Vector3 moved = controller.transform.position - before;
            moved.y = 0f;
            rig.BodyFollowedHead(moved);
        }

        void UpdateFade(VRCameraRig rig)
        {
            float target = 0f;
            if (VRSession.Config.HeadInWallFade && rig && rig.Camera && VRGripActions.InGameplay())
                target = HeadInWall(rig.Camera.transform.position) ? 1f : 0f;

            fadeAlpha = Mathf.MoveTowards(fadeAlpha, target, fadeSpeed * Time.unscaledDeltaTime);
            bool show = fadeAlpha > 0.01f;
            if (fade.gameObject.activeSelf != show)
                fade.gameObject.SetActive(show);
            if (!show)
                return;

            Transform head = rig.Camera.transform;
            fade.SetPositionAndRotation(head.position + head.forward * fadeDistance, head.rotation);
            fade.localScale = Vector3.one * 2f;
            fadeMaterial.color = new Color(0, 0, 0, fadeAlpha * 0.95f);
        }

        bool HeadInWall(Vector3 head)
        {
            int count = Physics.OverlapSphereNonAlloc(head, headRadius, overlaps, worldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Creatures and people aren't walls; walking into them shouldn't black out the view
                if (!overlaps[i].GetComponentInParent<DaggerfallEntityBehaviour>() &&
                    !overlaps[i].GetComponentInParent<MobilePersonNPC>())
                    return true;
            }
            return false;
        }
    }
}
