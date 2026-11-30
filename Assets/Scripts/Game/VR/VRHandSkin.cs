// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The skin of the VR hand as smooth continuous surfaces with adult proportions: one broad, flat
//                  palm running into the wrist and forearm, tapered fingers with knuckle and joint bulges and
//                  rounded tips, and a thumb rising out of a muscled base. Same hand space as VRHandMesh
//                  (right hand, back of the hand +X, grip along +Z, wrist toward -Y).
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHandSkin
    {
        const int fingerSides = 12;
        const int palmSides = 20;

        // Knuckle line, palm, heel of the hand, wrist and the forearm where the body's arm takes over
        static readonly Vector3[] palmCentres =
        {
            new Vector3(0.0315f, 0.017f, 0.001f), new Vector3(0.0315f, 0.009f, 0.001f), new Vector3(0.032f, -0.018f, 0f),
            new Vector3(0.033f, -0.048f, -0.004f), new Vector3(0.035f, -0.076f, -0.014f), new Vector3(0.037f, -0.105f, -0.03f),
            new Vector3(0.04f, -0.15f, -0.055f),
        };
        static readonly float[] palmWidths = { 0.054f, 0.07f, 0.074f, 0.07f, 0.054f, 0.052f, 0.058f };
        static readonly float[] palmThicknesses = { 0.014f, 0.025f, 0.029f, 0.031f, 0.034f, 0.036f, 0.042f };
        // Reason: the palm's flat sides read as a hand; a round tube reads as a paw
        static readonly float[] palmRoundness = { 3.2f };

        // Fingertip rounding: distance past the tip (in radii) and how wide the section still is
        static readonly float[] tipSteps = { 0.45f, 0.8f, 0.97f };
        static readonly float[] tipScales = { 0.88f, 0.55f, 0.12f };

        /// <summary>Adds the skin. fingers: knuckle, middle joint, end joint and tip of each finger; radii per finger.</summary>
        public static void Add(VRMeshBuilder b, Vector3[][] fingers, float[] radii, Vector3[] thumb, float[] thumbRadii, bool open, int submesh)
        {
            AddPalm(b, submesh);
            for (int i = 0; i < fingers.Length; i++)
                AddFinger(b, fingers[i], radii[i], submesh);
            AddThumb(b, thumb, thumbRadii, open, submesh);
        }

        static void AddPalm(VRMeshBuilder b, int submesh)
        {
            Vector3[] ups = new Vector3[palmCentres.Length];
            for (int i = 0; i < ups.Length; i++)
                ups[i] = Vector3.right;
            b.Loft(palmCentres, ups, palmWidths, palmThicknesses, palmRoundness[0], palmSides, submesh);

            // Heel of the hand under the little finger, a soft pad on the palm side
            Matrix4x4 saved = b.Transform;
            b.Transform = saved * Matrix4x4.TRS(new Vector3(0.024f, -0.055f, -0.02f), Quaternion.identity, new Vector3(0.75f, 1.6f, 0.9f));
            b.Sphere(Vector3.zero, 0.0125f, 12, submesh);
            b.Transform = saved;
        }

        static void AddFinger(VRMeshBuilder b, Vector3[] joints, float r, int submesh)
        {
            // Knuckle start sits inside the palm, then joints bulge slightly and the bones between are slimmer
            Vector3 into = (joints[0] - joints[1]).normalized;
            int count = 1 + 7 + tipSteps.Length;
            Vector3[] centres = new Vector3[count];
            Vector3[] ups = new Vector3[count];
            float[] widths = new float[count];
            float[] thick = new float[count];
            float[] jointScale = { 1.08f, 1.0f, 0.92f, 0.8f };
            float[] boneScale = { 0.97f, 0.88f, 0.8f };

            int k = 0;
            Set(centres, ups, widths, thick, k++, joints[0] + into * r * 1.4f, Back(joints[0], joints[1]), r * 1.1f);
            for (int j = 0; j < 4; j++)
            {
                Vector3 up = j < 3 ? Back(joints[j], joints[j + 1]) : Back(joints[2], joints[3]);
                Set(centres, ups, widths, thick, k++, joints[j], up, r * jointScale[j]);
                if (j < 3)
                    Set(centres, ups, widths, thick, k++, Vector3.Lerp(joints[j], joints[j + 1], 0.5f), up, r * boneScale[j]);
            }
            Vector3 along = (joints[3] - joints[2]).normalized;
            Vector3 tipUp = Back(joints[2], joints[3]);
            for (int t = 0; t < tipSteps.Length; t++)
                Set(centres, ups, widths, thick, k++, joints[3] + along * r * 0.8f * tipSteps[t], tipUp, r * 0.8f * tipScales[t]);
            b.Loft(centres, ups, widths, thick, 2.3f, fingerSides, submesh);
        }

        static void AddThumb(VRMeshBuilder b, Vector3[] thumb, float[] radii, bool open, int submesh)
        {
            // Thumb bone starts deep in the palm near the wrist, so the thumb grows out of the hand
            Vector3 root = new Vector3(0.03f, -0.066f, 0.008f);
            int count = 2 + 6 + tipSteps.Length;
            Vector3[] centres = new Vector3[count];
            Vector3[] ups = new Vector3[count];
            float[] widths = new float[count];
            float[] thick = new float[count];
            int k = 0;
            Vector3 hint = open ? new Vector3(0.4f, -0.3f, 1f) : Vector3.right;
            Set(centres, ups, widths, thick, k++, root, hint, 0.016f);
            Set(centres, ups, widths, thick, k++, Vector3.Lerp(root, thumb[0], 0.5f), hint, 0.0155f);
            for (int j = 0; j < 3; j++)
            {
                Vector3 up = ThumbUp(thumb[j], thumb[j + 1], open);
                Set(centres, ups, widths, thick, k++, thumb[j], up, radii[j] * 1.05f);
                Set(centres, ups, widths, thick, k++, Vector3.Lerp(thumb[j], thumb[j + 1], 0.5f), up, radii[j] * 0.95f);
            }
            Vector3 along = (thumb[3] - thumb[2]).normalized;
            Vector3 tipUp = ThumbUp(thumb[2], thumb[3], open);
            float tipR = radii[2] * 0.9f;
            for (int t = 0; t < tipSteps.Length; t++)
                Set(centres, ups, widths, thick, k++, thumb[3] + along * tipR * tipSteps[t], tipUp, tipR * tipScales[t]);
            b.Loft(centres, ups, widths, thick, 2.2f, fingerSides, submesh);

            // Ball of the thumb: the big muscle on the palm side that makes the hand look strong
            Matrix4x4 saved = b.Transform;
            Vector3 ball = Vector3.Lerp(root, thumb[0], 0.45f) + new Vector3(-0.006f, 0.004f, -0.004f);
            b.Transform = saved * Matrix4x4.TRS(ball, Quaternion.LookRotation(thumb[0] - root, Vector3.right), new Vector3(1.05f, 0.85f, 1.7f));
            b.Sphere(Vector3.zero, 0.0125f, 12, submesh);
            b.Transform = saved;
        }

        static void Set(Vector3[] centres, Vector3[] ups, float[] widths, float[] thick, int i, Vector3 centre, Vector3 up, float r)
        {
            centres[i] = centre;
            ups[i] = up;
            // Fingers are a little wider than they are deep
            widths[i] = r * 2.16f;
            thick[i] = r * 1.78f;
        }

        /// <summary>Back of a finger bone: perpendicular to it on the side away from the palm.</summary>
        static Vector3 Back(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            Vector3 back = new Vector3(d.y, -d.x, 0f);
            return back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.right;
        }

        static Vector3 ThumbUp(Vector3 from, Vector3 to, bool open)
        {
            Vector3 mid = (from + to) * 0.5f;
            Vector3 hint = open ? new Vector3(0.4f, -0.3f, 1f) : new Vector3(mid.x, mid.y, 0f);
            Vector3 back = Vector3.ProjectOnPlane(hint, to - from);
            return back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.right;
        }
    }
}
