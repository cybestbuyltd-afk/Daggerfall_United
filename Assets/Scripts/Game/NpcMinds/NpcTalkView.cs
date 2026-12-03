// NPC Minds - where the player looks during a talk on the new talk screen. Looking straight ahead puts the
// person's head in the middle of the screen and their body behind the dialogue box. So the view is turned onto
// them and tipped down a little: head and shoulders stand in the free upper half, above the name plate.
// The view the player had is put back when the talk screen closes. Not done in the headset (the head is the view).
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTalkView
    {
        // How far above the middle of the screen the top of the head sits (1 = the top edge).
        const float HeadAt = 0.62f;

        static bool held;
        static float yaw0, pitch0;

        /// <summary>Called every frame by the talk screen.</summary>
        public static void Hold(NpcSession session)
        {
            if (UnityEngine.XR.XRSettings.enabled || session == null || session.Target == null || !GameManager.HasInstance)
                return;
            Component who = session.Target.Mobile != null ? (Component)session.Target.Mobile : session.Target.Static;
            Camera cam = GameManager.Instance.MainCamera;
            PlayerMouseLook look = GameManager.Instance.PlayerMouseLook;
            Renderer body = who != null ? who.GetComponentInChildren<Renderer>() : null;
            if (body == null || cam == null || look == null)
                return;

            Vector3 eye = cam.transform.position;
            Vector3 head = new Vector3(body.bounds.center.x, body.bounds.max.y, body.bounds.center.z);
            Vector3 flat = new Vector3(head.x - eye.x, 0f, head.z - eye.z);
            float distance = flat.magnitude;
            if (distance < 0.3f)
                return;
            // The view is aimed below the head by the angle that puts the head HeadAt of the way up the screen.
            float drop = Mathf.Atan(HeadAt * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float toHead = Mathf.Atan2(head.y - eye.y, distance);
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp((drop - toHead) * Mathf.Rad2Deg, -10f, 40f);   // down is positive

            if (!held)
            {
                held = true;
                yaw0 = look.Yaw;
                pitch0 = look.Pitch;
            }
            look.SetFacing(yaw, pitch);
            // Reason: the game is paused during a talk, so the look is also put on the camera directly.
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>The talk screen closed: the player looks where they looked before.</summary>
        public static void Release()
        {
            if (!held)
                return;
            held = false;
            if (GameManager.HasInstance && GameManager.Instance.PlayerMouseLook != null)
                GameManager.Instance.PlayerMouseLook.SetFacing(yaw0, pitch0);
        }
    }
}
