// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Procedural meshes for the player's VR body.
//                  Limbs run along +Z from the parent joint (z = 0) to the child joint (z = length),
//                  with +Y toward the bend side (front of the knee, outside of the elbow).
//                  Torso runs along +Z from the hip line (z = 0) to the base of the neck, +Y is the chest.
//                  Submesh 0 is the region colour (cuirass, sleeves, greaves, boots); see VRBody for the rest.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRBodyMeshes
    {
        // Proportions in metres for a 1.83 m adult whose eyes are at Daggerfall's 1.71 m standing eye height
        public const float TorsoLength = 0.55f;
        public const float ShoulderHalfWidth = 0.185f;
        public const float ShoulderHeight = 0.5f;          // Up the torso from the hip line
        public const float HipHalfWidth = 0.095f;
        public const float UpperArmLength = 0.29f;
        public const float ForearmLength = 0.26f;
        public const float ThighLength = 0.46f;
        public const float ShinLength = 0.44f;
        public const float AnkleHeight = 0.075f;

        const int regionSubmesh = 0;
        const int secondSubmesh = 1;     // Leather straps; boots on the shin
        const int brassSubmesh = 2;
        const int fourthSubmesh = 3;     // Clothes under the cuirass, skin elsewhere
        const int sides = 18;

        public enum Part
        {
            Torso,          // Shirt, tunic or bare chest
            Cuirass,        // Plate breastplate with faulds over a cloth skirt
            UpperArm,
            Forearm,
            Thigh,
            Shin,           // With boot shaft
            ShinBare,       // Shoes, sandals or bare feet
            Foot,
            Pauldron,       // Built for the right shoulder: +X outward, +Y up, +Z forward
            Robe,           // Long skirt hanging from the hips, in torso space
            ThighArmour,    // Greaves: cuisse over the thigh with a knee cop
            ShinArmour,     // Greaves: plate over the shin
        }

        /// <param name="mirror">Flip X, e.g. the left pauldron from the right one.</param>
        public static Mesh Build(Part part, bool mirror = false)
        {
            VRMeshBuilder b = new VRMeshBuilder();
            switch (part)
            {
                case Part.Torso: BuildTorso(b); break;
                case Part.Cuirass: BuildCuirass(b); break;
                case Part.UpperArm: BuildUpperArm(b); break;
                case Part.Forearm: BuildForearm(b); break;
                case Part.Thigh: BuildThigh(b); break;
                case Part.Shin: BuildShin(b, true); break;
                case Part.ShinBare: BuildShin(b, false); break;
                case Part.Foot: BuildFoot(b); break;
                case Part.Pauldron: BuildPauldron(b); break;
                case Part.Robe: BuildRobe(b); break;
                case Part.ThighArmour: BuildThighArmour(b); break;
                case Part.ShinArmour: BuildShinArmour(b); break;
            }
            return b.ToMesh("Body " + part, mirror);
        }

        /// <summary>Unscaled length a limb mesh spans, used to stretch it between its joints.</summary>
        public static float LengthOf(Part part)
        {
            switch (part)
            {
                case Part.UpperArm: return UpperArmLength;
                case Part.Forearm: return ForearmLength;
                case Part.Thigh: return ThighLength;
                case Part.Shin: return ShinLength;
                default: return 1f;
            }
        }

        static void BuildTorso(VRMeshBuilder b)
        {
            // Reason: a lathe is round, so squash it front-to-back into a chest-shaped oval
            b.Transform = Matrix4x4.Scale(new Vector3(1f, 0.62f, 1f));
            b.Lathe(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 0.565f),
                new[] { 0f, 0.09f, 0.21f, 0.39f, 0.57f, 0.75f, 0.87f, 0.95f, 1f },
                new[] { 0.1f, 0.155f, 0.165f, 0.15f, 0.155f, 0.18f, 0.175f, 0.13f, 0.065f },
                sides + 4, regionSubmesh);

            // Belt with a buckle, and a collar trim
            b.Torus(new Vector3(0, 0, 0.11f), Vector3.forward, 0.162f, 0.014f, 28, 6, secondSubmesh);
            b.Box(new Vector3(0, 0.172f, 0.11f), new Vector3(0.05f, 0.014f, 0.04f), brassSubmesh);
            b.Torus(new Vector3(0, 0, 0.548f), Vector3.forward, 0.095f, 0.012f, 20, 6, secondSubmesh);
            b.Transform = Matrix4x4.identity;

            // Neck above the collar, same colour as the shirt, so looking down shows a person
            b.Lathe(new Vector3(0, 0, 0.55f), new Vector3(0, 0, 0.68f),
                new[] { 0f, 0.45f, 1f }, new[] { 0.055f, 0.048f, 0.052f }, sides, regionSubmesh);
        }

        static void BuildCuirass(VRMeshBuilder b)
        {
            // Cloth skirt (the clothes worn underneath) showing below the faulds
            b.Transform = Matrix4x4.Scale(new Vector3(1f, 0.72f, 1f));
            b.Lathe(new Vector3(0, 0, 0.06f), new Vector3(0, 0, -0.2f),
                new[] { 0f, 0.5f, 1f }, new[] { 0.15f, 0.17f, 0.19f }, sides + 4, fourthSubmesh);
            b.Lathe(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 0.06f), new[] { 0f, 1f }, new[] { 0.1f, 0.15f }, sides + 4, fourthSubmesh);
            b.Transform = Matrix4x4.identity;

            // Breastplate: rounded chest narrowing to the waist, with a raised centre ridge
            b.Transform = Matrix4x4.Scale(new Vector3(1f, 0.66f, 1f));
            b.Lathe(new Vector3(0, 0, 0.1f), new Vector3(0, 0, 0.565f),
                new[] { 0f, 0.15f, 0.35f, 0.6f, 0.8f, 0.92f, 1f },
                new[] { 0.158f, 0.16f, 0.174f, 0.192f, 0.196f, 0.17f, 0.11f },
                sides + 6, regionSubmesh);
            b.Box(new Vector3(0, 0.196f, 0.38f), new Vector3(0.01f, 0.012f, 0.32f), regionSubmesh);

            // Overlapping fauld lames at the waist, each edged in brass
            for (int i = 0; i < 3; i++)
            {
                float top = 0.12f - i * 0.055f;
                float radius = 0.163f + i * 0.008f;
                b.Lathe(new Vector3(0, 0, top), new Vector3(0, 0, top - 0.06f), new[] { 0f, 1f }, new[] { radius, radius + 0.012f }, sides + 6, regionSubmesh);
                b.Torus(new Vector3(0, 0, top - 0.06f), Vector3.forward, radius + 0.012f, 0.005f, 28, 5, brassSubmesh);
            }

            // Gorget collar and belt
            b.Lathe(new Vector3(0, 0, 0.53f), new Vector3(0, 0, 0.6f), new[] { 0f, 1f }, new[] { 0.118f, 0.1f }, sides + 4, regionSubmesh);
            b.Torus(new Vector3(0, 0, 0.53f), Vector3.forward, 0.12f, 0.007f, 24, 6, brassSubmesh);
            b.Torus(new Vector3(0, 0, 0.13f), Vector3.forward, 0.165f, 0.013f, 28, 6, secondSubmesh);
            b.Box(new Vector3(0, 0.168f, 0.13f), new Vector3(0.05f, 0.014f, 0.04f), brassSubmesh);
            b.Transform = Matrix4x4.identity;

            // Skin of the neck above the gorget (under-layer colour, which is bare skin when no shirt shows)
            b.Lathe(new Vector3(0, 0, 0.58f), new Vector3(0, 0, 0.7f),
                new[] { 0f, 0.5f, 1f }, new[] { 0.05f, 0.046f, 0.05f }, sides, fourthSubmesh);
        }

        static void BuildPauldron(VRMeshBuilder b)
        {
            // Domed cop over the shoulder joint, then two lames stepping down the upper arm
            Vector3 top = new Vector3(0f, 0.08f, 0f);
            Vector3 rim = new Vector3(0.05f, -0.045f, 0f);
            b.Lathe(top, rim, new[] { 0f, 0.15f, 0.45f, 0.8f, 1f }, new[] { 0.01f, 0.05f, 0.077f, 0.087f, 0.09f }, sides + 2, regionSubmesh);
            Vector3 axis = (rim - top).normalized;
            b.Torus(rim, axis, 0.09f, 0.006f, 22, 6, brassSubmesh);

            Vector3 lameStart = rim + axis * 0.004f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 lameEnd = lameStart + axis * 0.035f;
                float radius = 0.092f - i * 0.004f;
                b.Lathe(lameStart, lameEnd, new[] { 0f, 1f }, new[] { radius, radius + 0.004f }, sides + 2, regionSubmesh);
                b.Torus(lameEnd, axis, radius + 0.004f, 0.004f, 22, 5, brassSubmesh);
                lameStart = lameEnd + axis * 0.004f;
            }
            // Leather strap holding it to the arm
            b.Torus(lameStart + axis * 0.03f, axis, 0.05f, 0.007f, 18, 5, secondSubmesh);
        }

        static void BuildRobe(VRMeshBuilder b)
        {
            // Hangs from just above the hips to the ankles, flaring so the legs can stride inside
            b.Transform = Matrix4x4.Scale(new Vector3(1f, 0.82f, 1f));
            b.Lathe(new Vector3(0, 0, 0.1f), new Vector3(0, 0, -0.86f),
                new[] { 0f, 0.15f, 0.45f, 0.85f, 1f }, new[] { 0.168f, 0.19f, 0.24f, 0.29f, 0.305f }, sides + 6, regionSubmesh);
            b.Torus(new Vector3(0, 0, -0.86f), Vector3.forward, 0.305f, 0.008f, 36, 6, secondSubmesh);
            b.Transform = Matrix4x4.identity;
        }

        /// <summary>
        /// Double-sided cloak draped over the shoulders and down the back to the knees, in torso space
        /// (+X player's left, +Y chest, +Z up the spine). Single submesh.
        /// </summary>
        public static Mesh BuildCloak()
        {
            const int columns = 16;
            const int rows = 10;
            const float halfSpan = 115f * Mathf.Deg2Rad;     // Wraps around the back and over the shoulders
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                float z = Mathf.Lerp(0.56f, -0.58f, t);
                float radius = Mathf.Lerp(0.16f, 0.3f, Mathf.Pow(t, 0.7f));
                for (int c = 0; c <= columns; c++)
                {
                    float angle = Mathf.Lerp(-halfSpan, halfSpan, c / (float)columns);
                    // Gentle folds that deepen toward the hem
                    float fold = 1f + Mathf.Sin(angle * 7f) * 0.05f * t;
                    vertices.Add(new Vector3(Mathf.Sin(angle) * radius * fold, -Mathf.Cos(angle) * radius * 0.78f * fold, z));
                }
            }

            int stride = columns + 1;
            int[] outer = new int[rows * columns * 6];
            int k = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = r * stride + c;
                    outer[k++] = a; outer[k++] = a + 1; outer[k++] = a + stride;
                    outer[k++] = a + 1; outer[k++] = a + stride + 1; outer[k++] = a + stride;
                }
            }

            // Reason: the inside needs its own vertices with flipped normals to be lit correctly from the front
            int count = vertices.Count;
            vertices.AddRange(vertices.ToArray());
            triangles.AddRange(outer);
            for (int i = 0; i < outer.Length; i += 3)
            {
                triangles.Add(outer[i] + count);
                triangles.Add(outer[i + 2] + count);
                triangles.Add(outer[i + 1] + count);
            }

            Mesh mesh = new Mesh { name = "Body Cloak" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            Color[] colors = new Color[vertices.Count];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color.white;
            mesh.colors = colors;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BuildUpperArm(VRMeshBuilder b)
        {
            b.Lathe(new Vector3(0, 0, -0.03f), new Vector3(0, 0, UpperArmLength),
                new[] { 0f, 0.15f, 0.5f, 0.85f, 1f }, new[] { 0.052f, 0.06f, 0.054f, 0.048f, 0.045f }, sides, regionSubmesh);
            b.Sphere(new Vector3(0, 0, UpperArmLength), 0.046f, sides, regionSubmesh);
        }

        static void BuildForearm(VRMeshBuilder b)
        {
            float l = ForearmLength;
            b.Lathe(Vector3.zero, new Vector3(0, 0, l + 0.01f),
                new[] { 0f, 0.3f, 0.75f, 1f }, new[] { 0.046f, 0.048f, 0.04f, 0.036f }, sides, regionSubmesh);
            // Leather bracer with a brass band, ending inside the gauntlet cuff
            b.Lathe(new Vector3(0, 0, l * 0.42f), new Vector3(0, 0, l * 0.97f),
                new[] { 0f, 0.5f, 1f }, new[] { 0.045f, 0.043f, 0.037f }, sides, secondSubmesh);
            b.Torus(new Vector3(0, 0, l * 0.44f), Vector3.forward, 0.045f, 0.005f, 18, 6, brassSubmesh);
            b.Torus(new Vector3(0, 0, l * 0.95f), Vector3.forward, 0.0375f, 0.004f, 18, 5, brassSubmesh);
            // A ring of brass studs round the middle of the bracer
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                float r = 0.0445f;
                b.Sphere(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, l * 0.6f), 0.0035f, 6, brassSubmesh);
            }
        }

        static void BuildThigh(VRMeshBuilder b)
        {
            b.Lathe(new Vector3(0, 0, -0.05f), new Vector3(0, 0, ThighLength + 0.01f),
                new[] { 0f, 0.15f, 0.5f, 0.85f, 1f }, new[] { 0.062f, 0.074f, 0.064f, 0.05f, 0.042f }, sides, regionSubmesh);
            // Knee cap on the bend side. A full sphere read as a ball joint.
            b.Sphere(new Vector3(0, 0.016f, ThighLength), 0.036f, sides, regionSubmesh);
        }

        static void BuildShin(VRMeshBuilder b, bool bootShaft)
        {
            float l = ShinLength;
            b.Lathe(Vector3.zero, new Vector3(0, 0, l),
                new[] { 0f, 0.25f, 0.6f, 1f }, new[] { 0.05f, 0.055f, 0.045f, 0.038f }, sides, regionSubmesh);
            if (!bootShaft)
                return;
            // Boot shaft up to mid-calf with a folded cuff
            b.Lathe(new Vector3(0, 0, l * 0.45f), new Vector3(0, 0, l + 0.01f),
                new[] { 0f, 0.4f, 1f }, new[] { 0.056f, 0.051f, 0.045f }, sides, secondSubmesh);
            b.Torus(new Vector3(0, 0, l * 0.46f), Vector3.forward, 0.057f, 0.01f, 18, 6, secondSubmesh);
        }

        static void BuildThighArmour(VRMeshBuilder b)
        {
            // Limb space: +Z from the hip down to the knee, +Y toward the front of the knee.
            // A shell wider than the bare thigh so armour reads clearly against trousers, with brass-edged lames
            b.Lathe(new Vector3(0, 0, -0.05f), new Vector3(0, 0, ThighLength + 0.01f),
                new[] { 0f, 0.15f, 0.5f, 0.85f, 1f }, new[] { 0.08f, 0.096f, 0.084f, 0.068f, 0.058f }, sides, regionSubmesh);
            b.Torus(new Vector3(0, 0, 0.03f), Vector3.forward, 0.094f, 0.006f, 20, 5, brassSubmesh);
            b.Torus(new Vector3(0, 0, ThighLength * 0.55f), Vector3.forward, 0.084f, 0.005f, 20, 5, brassSubmesh);
            // Domed knee cop with a brass rim
            Vector3 knee = new Vector3(0, 0.03f, ThighLength);
            b.Sphere(knee, 0.058f, sides, regionSubmesh);
            b.Torus(knee + new Vector3(0, 0.022f, 0), Vector3.up, 0.052f, 0.005f, 20, 5, brassSubmesh);
        }

        static void BuildShinArmour(VRMeshBuilder b)
        {
            // Limb space: +Z from the knee down to the ankle, +Y toward the front of the shin
            float l = ShinLength;
            b.Lathe(Vector3.zero, new Vector3(0, 0, l),
                new[] { 0f, 0.25f, 0.6f, 1f }, new[] { 0.062f, 0.068f, 0.056f, 0.047f }, sides, regionSubmesh);
            // Raised ridge down the front of the greave, and brass bands below the knee and above the ankle
            b.Box(new Vector3(0, 0.064f, l * 0.5f), new Vector3(0.012f, 0.012f, l * 0.7f), regionSubmesh);
            b.Torus(new Vector3(0, 0, 0.04f), Vector3.forward, 0.064f, 0.006f, 18, 5, brassSubmesh);
            b.Torus(new Vector3(0, 0, l * 0.92f), Vector3.forward, 0.05f, 0.006f, 18, 5, brassSubmesh);
        }

        static void BuildFoot(VRMeshBuilder b)
        {
            // Origin at the ankle, +Z toward the toes, +Y up
            b.Sphere(Vector3.zero, 0.046f, sides, regionSubmesh);
            b.Transform = Matrix4x4.Scale(new Vector3(1f, 0.72f, 1f));
            b.Capsule(new Vector3(0, -0.05f, -0.025f), new Vector3(0, -0.06f, 0.13f), 0.045f, sides, regionSubmesh);
            b.Transform = Matrix4x4.identity;
            b.Box(new Vector3(0, -0.07f, 0.045f), new Vector3(0.088f, 0.016f, 0.25f), secondSubmesh);
        }
    }
}
