// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Hand (bare, gloved or gauntleted), either a fist closed around a grip running along +Z through
//                  the origin or a relaxed open hand with the fingers pointing along +Y.
//                  Modelled as a right hand (back of hand on +X, palm toward -X); the left hand is a mirrored copy.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHandMesh
    {
        // Finger z position (index first). Centres sit closer than two radii, so the fingers touch.
        static readonly float[] fingerZ = { 0.024f, 0.008f, -0.008f, -0.024f };
        // Adult finger thickness. Thin separate tubes were what made the hand read as a skeleton.
        // Reason: the old radii were thick tubes, so an open hand read as a cartoon glove
        static readonly float[] fingerRadius = { 0.0094f, 0.0099f, 0.0092f, 0.008f };
        static readonly float[] fingerLength = { 1.05f, 1.12f, 1.0f, 0.82f };
        // Open hand: bone lengths (base to tip) and how far each joint curls toward the palm
        static readonly float[] boneLength = { 0.036f, 0.022f, 0.018f };
        static readonly float[] relaxedCurl = { 6f, 10f, 6f };

        // Fist joint angles around the grip, from the back of the hand (+X) over the top (+Y) to the far side
        const float knuckleAngle = 18f;
        const float middleJointAngle = 102f;
        const float endJointAngle = 172f;
        const float tipAngle = 228f;
        const float gripClearance = 0.0185f;
        const float rivetRadius = 0.0017f;

        static readonly Vector3[] fistThumb =
        {
            new Vector3(0.016f, -0.04f, 0.034f), new Vector3(0.0f, -0.038f, 0.045f),
            new Vector3(-0.021f, -0.022f, 0.043f), new Vector3(-0.029f, -0.002f, 0.037f),
        };
        static readonly Vector3[] openThumb =
        {
            new Vector3(0.018f, -0.038f, 0.03f), new Vector3(0.006f, -0.019f, 0.053f),
            new Vector3(-0.001f, 0.0f, 0.066f), new Vector3(-0.005f, 0.016f, 0.075f),
        };
        static readonly float[] thumbRadius = { 0.0125f, 0.011f, 0.0098f };

        /// <summary>Gauntlet cuff axis (hand end to arm end). The body's forearm enters the cuff here.</summary>
        // Reason: cuff overlaps the forearm so the hand doesn't float off the wrist
        public static readonly Vector3 CuffStart = new Vector3(0.028f, -0.04f, -0.002f);
        public static readonly Vector3 CuffEnd = new Vector3(0.04f, -0.15f, -0.055f);

        /// <summary>Tip of the index finger in hand-model space, for pressing buttons with the finger.</summary>
        public static Vector3 IndexTip(bool open)
        {
            return (open ? OpenFinger(0) : FistFinger(0))[3];
        }

        /// <summary>
        /// Adds the hand. Armoured adds articulated finger plates, a layered back plate and a lamed cuff;
        /// otherwise it is a bare or gloved hand. Open gives a relaxed empty hand instead of a fist.
        /// Claws adds three bone-white talons for werecreature form.
        /// </summary>
        public static void Add(VRMeshBuilder b, bool claws, bool armoured = true, bool open = false)
        {
            Color previousTint = b.Tint;
            int glove = VRWeaponMeshes.GloveSubmesh;
            int metal = VRWeaponMeshes.MetalSubmesh;

            Vector3[][] fingers = new Vector3[fingerZ.Length][];
            for (int i = 0; i < fingerZ.Length; i++)
                fingers[i] = open ? OpenFinger(i) : FistFinger(i);
            Vector3[] thumb = open ? openThumb : fistThumb;

            // Reason: separate capsules for every bone read as a cartoon glove; one smooth skin reads as a human hand
            VRHandSkin.Add(b, fingers, fingerRadius, thumb, thumbRadius, open, glove);
            AddNails(b, open, glove);

            if (armoured)
            {
                float[] taper = { 1f, 0.9f, 0.78f };
                for (int i = 0; i < fingers.Length; i++)
                    for (int j = 0; j < 3; j++)
                        SegmentPlate(b, fingers[i][j], fingers[i][j + 1], fingerRadius[i] * taper[j], FingerBack(fingers[i][j], fingers[i][j + 1]), metal);
                for (int j = 1; j < 3; j++)
                    SegmentPlate(b, thumb[j], thumb[j + 1], thumbRadius[j], ThumbBack(thumb[j], thumb[j + 1], open), metal);
                AddGauntletShell(b, glove, metal);
                AddBrassTrim(b, true);
            }

            if (claws)
            {
                b.Tint = new Color(1.25f, 1.2f, 1.05f);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 root = Around(gripClearance + fingerRadius[i] + 0.006f, knuckleAngle + 20f, fingerZ[i]);
                    b.Cone(root, root + new Vector3(0.01f, 0.02f, 0.13f), 0.0065f, 8, VRWeaponMeshes.AccentSubmesh);
                }
            }

            b.Tint = previousTint;
        }

        /// <summary>Pale nails on the back of each fingertip and the thumb. Same skin submesh, lighter tint.</summary>
        static void AddNails(VRMeshBuilder b, bool open, int glove)
        {
            Color saved = b.Tint;
            b.Tint = new Color(1.18f, 1.08f, 1.0f);
            for (int i = 0; i < fingerZ.Length; i++)
            {
                Vector3[] joints = open ? OpenFinger(i) : FistFinger(i);
                Vector3 back = FingerBack(joints[2], joints[3]);
                Vector3 along = (joints[3] - joints[2]).normalized;
                float r = fingerRadius[i];
                b.Box(joints[3] - along * 0.006f + back * r * 0.7f, new Vector3(r * 1.15f, 0.0022f, 0.011f), glove,
                    Quaternion.LookRotation(along, back));
            }
            Vector3[] thumb = open ? openThumb : fistThumb;
            Vector3 thumbBack = ThumbBack(thumb[2], thumb[3], open);
            Vector3 thumbAlong = (thumb[3] - thumb[2]).normalized;
            b.Box(thumb[3] - thumbAlong * 0.005f + thumbBack * 0.008f, new Vector3(0.009f, 0.002f, 0.01f), glove,
                Quaternion.LookRotation(thumbAlong, thumbBack));
            b.Tint = saved;
        }

        /// <summary>Knuckle, middle joint, end joint and tip of a finger wrapped around the grip.</summary>
        static Vector3[] FistFinger(int i)
        {
            float ring = gripClearance + fingerRadius[i];
            return new[]
            {
                Around(ring + 0.004f, knuckleAngle, fingerZ[i]),
                Around(ring, middleJointAngle, fingerZ[i]),
                Around(ring, endJointAngle, fingerZ[i]),
                Around(ring - 0.002f, tipAngle, fingerZ[i]),
            };
        }

        /// <summary>Knuckle, middle joint, end joint and tip of a relaxed, slightly curled and fanned finger.</summary>
        static Vector3[] OpenFinger(int i)
        {
            Vector3[] joints = new Vector3[4];
            joints[0] = Around(gripClearance + fingerRadius[i] + 0.004f, knuckleAngle, fingerZ[i]);
            // Reason: fingers fan out from the middle finger; index toward +Z, little finger toward -Z
            float spread = (1.2f - i) * 0.09f;
            Vector3 direction = new Vector3(0f, 1f, spread).normalized;
            for (int j = 0; j < 3; j++)
            {
                // Rotating about +Z turns the finger from +Y toward the palm (-X)
                direction = Quaternion.AngleAxis(relaxedCurl[j], Vector3.forward) * direction;
                joints[j + 1] = joints[j] + direction * boneLength[j] * fingerLength[i];
            }
            return joints;
        }

        /// <summary>Back of a finger bone: perpendicular to it on the side away from the palm.</summary>
        static Vector3 FingerBack(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            Vector3 back = new Vector3(d.y, -d.x, 0f);
            return back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.right;
        }

        static Vector3 ThumbBack(Vector3 from, Vector3 to, bool open)
        {
            Vector3 mid = (from + to) * 0.5f;
            // The fist thumb wraps the grip, so its back faces away from the grip axis
            Vector3 hint = open ? new Vector3(0.4f, -0.3f, 1f) : new Vector3(mid.x, mid.y, 0f);
            Vector3 back = Vector3.ProjectOnPlane(hint, to - from);
            return back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.right;
        }

        /// <summary>A riveted plate riding on the back of one finger bone.</summary>
        static void SegmentPlate(VRMeshBuilder b, Vector3 from, Vector3 to, float radius, Vector3 back, int metal)
        {
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < 1e-4f)
                return;
            Vector3 direction = axis / length;
            Vector3 centre = (from + to) * 0.5f + back * (radius + 0.0015f);
            b.Box(centre, new Vector3(radius * 1.9f, 0.0035f, length * 0.86f), metal, Quaternion.LookRotation(direction, back));
            b.Sphere(centre - direction * length * 0.3f + back * 0.002f, rivetRadius, 6, metal);
        }

        /// <summary>Knuckle guard, layered back plate and a cuff of overlapping lames with rolled edges.</summary>
        static void AddGauntletShell(VRMeshBuilder b, int glove, int metal)
        {
            b.Capsule(Around(gripClearance + 0.022f, knuckleAngle, -0.034f), Around(gripClearance + 0.022f, knuckleAngle, 0.036f), 0.0065f, 10, metal);
            b.Box(new Vector3(0.0425f, -0.016f, 0.0f), new Vector3(0.006f, 0.042f, 0.068f), metal);
            b.Box(new Vector3(0.0455f, -0.031f, 0.0f), new Vector3(0.005f, 0.022f, 0.062f), metal);
            for (int i = 0; i < 4; i++)
            {
                float y = i < 2 ? -0.001f : -0.037f;
                float z = (i % 2 == 0 ? 1f : -1f) * 0.028f;
                b.Sphere(new Vector3(i < 2 ? 0.046f : 0.0485f, y, z), rivetRadius, 6, metal);
            }

            Vector3 axis = CuffEnd - CuffStart;
            float[] radii = { 0.027f, 0.031f, 0.036f, 0.042f };
            for (int i = 0; i < 3; i++)
            {
                // Each lame starts a little inside the previous one, so they read as overlapping plates
                Vector3 start = CuffStart + axis * (i / 3f - (i > 0 ? 0.04f : 0f));
                Vector3 end = CuffStart + axis * ((i + 1) / 3f);
                b.Lathe(start, end, new[] { 0f, 1f }, new[] { radii[i], radii[i + 1] }, 16, glove);
                b.Torus(end, axis, radii[i + 1], 0.004f, 18, 6, metal);
                Vector3 outside = Vector3.ProjectOnPlane(Vector3.right, axis).normalized;
                b.Sphere(Vector3.Lerp(start, end, 0.5f) + outside * (radii[i] + radii[i + 1]) * 0.5f, rivetRadius, 6, metal);
            }
        }

        /// <summary>
        /// Brass fittings that give the gauntlet a fantasy RPG look: rolled rims on the cuff and knuckle guard with brass rivets.
        /// </summary>
        static void AddBrassTrim(VRMeshBuilder b, bool armoured)
        {
            int brass = VRWeaponMeshes.AccentSubmesh;
            Vector3 axis = CuffEnd - CuffStart;

            // Flared bell at the end of the cuff with a thick rolled brass lip, the signature of a fantasy gauntlet
            Vector3 bellStart = CuffEnd - axis * 0.05f, bellEnd = CuffEnd + axis * 0.16f;
            b.Lathe(bellStart, bellEnd, new[] { 0f, 0.5f, 1f }, new[] { 0.042f, 0.046f, 0.051f }, 18, VRWeaponMeshes.GloveSubmesh);
            b.Torus(bellEnd, axis, 0.051f, 0.0045f, 20, 6, brass);
            b.Torus(CuffStart + axis * 0.02f, axis, 0.0275f, 0.003f, 16, 5, brass);

            // Brass-capped ridge along the knuckle guard and a raised boss on the back plate
            b.Capsule(Around(gripClearance + 0.0275f, knuckleAngle, -0.03f), Around(gripClearance + 0.0275f, knuckleAngle, 0.032f), 0.0028f, 8, brass);
            b.Sphere(new Vector3(0.049f, -0.022f, 0f), 0.0055f, 10, brass);
        }

        static Vector3 Around(float radius, float degrees, float z)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
        }
    }
}
