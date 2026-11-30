// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Every 20 seconds of play, one line in Player.log saying what the headset view is made of:
//                  play style, whether trees are fixed, what the sky shows, and a measurement of whether a
//                  nearby sprite turned when the head turned. A report of "everything turns with my head" or
//                  "the sky is wrong" can then be checked against what the game really did.
//

using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRStateLog : MonoBehaviour
    {
        const float interval = 20f;
        const float spriteRange = 25f;
        const float headTurnWorthJudging = 25f;     // Degrees the head must turn before the sprite is judged

        float windowStart = -1f;
        Transform sprite;
        string spriteName;
        float spriteDistance;
        Quaternion spriteStart;
        Vector3 headStart;
        Quaternion headRotationStart;
        float spriteTurned;
        float headTurned;
        float headMoved;

        void Update()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (!XRSettings.enabled || VRUIPanel.IsMenuMode || !rig || !rig.Camera || !GameManager.HasInstance)
            {
                windowStart = -1f;
                return;
            }

            Transform head = rig.Camera.transform;
            if (windowStart < 0f)
            {
                StartWindow(head);
                return;
            }

            headTurned = Mathf.Max(headTurned, Quaternion.Angle(headRotationStart, head.rotation));
            headMoved = Mathf.Max(headMoved, Vector3.Distance(headStart, head.position));
            if (sprite)
                spriteTurned = Mathf.Max(spriteTurned, Quaternion.Angle(spriteStart, sprite.rotation));

            if (Time.unscaledTime - windowStart < interval)
                return;

            Debug.LogFormat("DaggerfallVR: state: {0}; trees and rocks {1}; sprites {2}; {3}; {4}",
                VRClassicMode.Describe(),
                BillboardFacing.StaticScenery ? "fixed in place" : "turn to face where you stand",
                BillboardFacing.FaceCameraPosition ? "face where you stand" : "FACE THE WAY YOU LOOK (they turn with the head)",
                SpriteVerdict(), VRSky.Describe());
            StartWindow(head);
        }

        void StartWindow(Transform head)
        {
            windowStart = Time.unscaledTime;
            headStart = head.position;
            headRotationStart = head.rotation;
            spriteTurned = headTurned = headMoved = 0f;
            PickSprite(head.position);
        }

        /// <summary>Nearest sprite that should only turn when the viewer moves (not a fixed tree or rock).</summary>
        void PickSprite(Vector3 from)
        {
            sprite = null;
            float nearest = spriteRange * spriteRange;
            // Reason: a full search, but once per 20 seconds; the measurement needs a real sprite from the scene
            Billboard[] all = FindObjectsOfType<Billboard>();
            for (int i = 0; i < all.Length; i++)
            {
                Billboard candidate = all[i];
                if (BillboardFacing.StaticScenery && candidate.Summary.FlatType == FlatTypes.Nature)
                    continue;
                float distance = (candidate.transform.position - from).sqrMagnitude;
                if (distance < nearest && distance > 1f)
                {
                    nearest = distance;
                    sprite = candidate.transform;
                    spriteName = string.Format("sprite {0}-{1}", candidate.Summary.Archive, candidate.Summary.Record);
                }
            }
            if (sprite)
            {
                spriteDistance = Mathf.Sqrt(nearest);
                spriteStart = sprite.rotation;
            }
        }

        string SpriteVerdict()
        {
            if (!sprite)
                return "no sprite near enough to measure";

            // A sprite facing where the viewer stands turns by at most the angle the viewer's movement makes at its distance
            float expected = Mathf.Atan2(headMoved, spriteDistance) * Mathf.Rad2Deg;
            string measured = string.Format("{0} at {1:0.0} m turned {2:0.0} degrees while the head turned {3:0} degrees and moved {4:0.00} m",
                spriteName, spriteDistance, spriteTurned, headTurned, headMoved);
            if (headTurned < headTurnWorthJudging)
                return measured + " (head turned too little to judge)";
            return measured + (spriteTurned > expected * 2f + 5f ? ": SPRITE TURNS WITH THE HEAD" : ": steady");
        }
    }
}
