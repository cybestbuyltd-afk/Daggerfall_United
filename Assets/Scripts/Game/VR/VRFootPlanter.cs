// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Human stepping for the VR body's feet. A foot stays planted where it landed while the body moves
//                  over it; when the body has moved on far enough it lifts, swings ahead in an arc and lands where
//                  the body will be, left and right in turn. Standing still and turning on the spot also re-plants
//                  the feet with small steps. In the air the feet hang under the hips, tucked up a little.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRFootPlanter
    {
        const float settleDistance = 0.09f;     // Metres a standing foot may drift from under its hip before it steps
        const float maxStepHeight = 0.09f;      // Metres a running step lifts the foot at its highest
        const float snapDistance = 1.5f;        // Further than this (teleport, fall), feet jump straight under the hips
        const float airTuck = 0.08f;

        readonly Vector3[] planted = new Vector3[2];
        readonly Vector3[] swingFrom = new Vector3[2];
        readonly float[] progress = { -1f, -1f };  // Step progress 0..1, below 0 while planted
        readonly Vector3[] current = new Vector3[2];
        readonly float[] lift = new float[2];
        bool initialized;
        int lastStepped = 1;

        /// <summary>Ankle point of a foot on the ground plane (before lift).</summary>
        public Vector3 Foot(int side) { return current[side]; }

        /// <summary>How high the foot is lifted off the ground right now.</summary>
        public float Lift(int side) { return lift[side]; }

        public void Reset() { initialized = false; }

        /// <summary>
        /// Moves the feet for one frame. underHips are the points on the ground below each hip, velocity the
        /// player's ground velocity.
        /// </summary>
        public void Update(Vector3[] underHips, Vector3 velocity, bool grounded, float scale, float dt)
        {
            if (!initialized)
            {
                for (int i = 0; i < 2; i++)
                {
                    planted[i] = current[i] = underHips[i];
                    progress[i] = -1f;
                }
                initialized = true;
            }

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            // Reason: people take shorter, quicker steps when they run; about 0.5 s per step walking, 0.3 s running
            float stepTime = Mathf.Lerp(0.5f, 0.3f, Mathf.Clamp01(speed / 5f));
            // Reason: land the foot ahead of the hip by half the distance the body covers in a step, so the
            // hip passes over it in the middle of the stance like in a real stride
            Vector3 lead = velocity * stepTime * 0.6f;
            lead.y = 0f;

            for (int i = 0; i < 2; i++)
            {
                Vector3 target = underHips[i] + lead;
                if (!grounded || Flat(planted[i] - underHips[i]).magnitude > snapDistance * scale)
                {
                    // Off the ground or moved too far at once: hang under the hips
                    planted[i] = current[i] = underHips[i];
                    progress[i] = -1f;
                    lift[i] = grounded ? 0f : airTuck * scale;
                    continue;
                }

                if (progress[i] >= 0f)
                {
                    progress[i] = Mathf.Min(1f, progress[i] + dt / stepTime);
                    float p = progress[i];
                    float eased = p * p * (3f - 2f * p);
                    current[i] = Vector3.Lerp(swingFrom[i], target, eased);
                    current[i].y = underHips[i].y;
                    lift[i] = Mathf.Sin(p * Mathf.PI) * Mathf.Lerp(0.035f, maxStepHeight, Mathf.Clamp01(speed / 4f)) * scale;
                    if (p >= 1f)
                    {
                        planted[i] = current[i];
                        progress[i] = -1f;
                        lift[i] = 0f;
                    }
                }
                else
                {
                    // Reason: a planted foot keeps its spot on the ground; only the ground height follows the body
                    planted[i].y = underHips[i].y;
                    current[i] = planted[i];
                    lift[i] = 0f;
                }
            }

            TryStartStep(underHips, lead, speed, scale);
        }

        void TryStartStep(Vector3[] underHips, Vector3 lead, float speed, float scale)
        {
            // Step the foot that is furthest behind, never both at once, alternating while walking
            float threshold = (speed > 0.2f ? Mathf.Lerp(0.12f, 0.32f, Mathf.Clamp01(speed / 5f)) : settleDistance) * scale;
            int best = -1;
            float bestError = threshold;
            for (int i = 0; i < 2; i++)
            {
                // Reason: a run overlaps the end of one step with the start of the next
                if (progress[i] >= 0f && progress[i] < 0.8f)
                    return;
                if (progress[i] >= 0f)
                    continue;
                float error = Flat(underHips[i] + lead - planted[i]).magnitude;
                // Reason: while walking prefer the other foot from the last step, so the gait alternates
                if (speed > 0.2f && i == lastStepped)
                    error *= 0.7f;
                if (error > bestError)
                {
                    bestError = error;
                    best = i;
                }
            }
            if (best < 0)
                return;
            swingFrom[best] = planted[best];
            progress[best] = 0f;
            lastStepped = best;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
