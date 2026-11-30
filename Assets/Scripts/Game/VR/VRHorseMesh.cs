// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Procedural model of the parts of a horse a rider sees: shoulders, neck, head, ears, mane,
//                  saddle front and bridle. Origin is the front of the saddle, +Z forward, +Y up, in metres.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHorseMesh
    {
        public const int CoatSubmesh = 0;
        public const int HairSubmesh = 1;
        public const int LeatherSubmesh = 2;
        public const int MetalSubmesh = 3;

        /// <summary>Where the reins attach to the bit, each side of the mouth.</summary>
        public static readonly Vector3 BitLeft = new Vector3(-0.075f, 0.42f, 1.16f);
        public static readonly Vector3 BitRight = new Vector3(0.075f, 0.42f, 1.16f);

        public static Mesh Build()
        {
            VRMeshBuilder b = new VRMeshBuilder();

            // Body under the saddle and the shoulders in front of it
            b.Transform = Matrix4x4.Scale(new Vector3(0.82f, 1f, 1f));
            b.Capsule(new Vector3(0, -0.32f, -0.55f), new Vector3(0, -0.28f, 0.42f), 0.34f, 16, CoatSubmesh);
            b.Transform = Matrix4x4.identity;

            // Neck rising forward from the withers, tapering toward the head
            b.Lathe(new Vector3(0, -0.12f, 0.38f), new Vector3(0, 0.62f, 0.88f),
                    new[] { 0f, 0.35f, 0.75f, 1f }, new[] { 0.21f, 0.17f, 0.12f, 0.1f }, 14, CoatSubmesh);

            // Head angled down, wide at the jaw and narrow at the muzzle
            b.Lathe(new Vector3(0, 0.66f, 0.86f), new Vector3(0, 0.38f, 1.24f),
                    new[] { 0f, 0.25f, 0.7f, 1f }, new[] { 0.1f, 0.115f, 0.075f, 0.065f }, 12, CoatSubmesh);
            b.Sphere(new Vector3(0, 0.385f, 1.235f), 0.068f, 10, CoatSubmesh);

            // Ears
            b.Cone(new Vector3(-0.055f, 0.7f, 0.86f), new Vector3(-0.08f, 0.84f, 0.83f), 0.03f, 6, CoatSubmesh);
            b.Cone(new Vector3(0.055f, 0.7f, 0.86f), new Vector3(0.08f, 0.84f, 0.83f), 0.03f, 6, CoatSubmesh);

            // Mane along the top of the neck, and the forelock
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                Vector3 top = Vector3.Lerp(new Vector3(0, 0.08f, 0.36f), new Vector3(0, 0.72f, 0.84f), t);
                float tilt = Mathf.Lerp(-35f, -55f, t);
                b.Box(top, new Vector3(0.05f, 0.1f, 0.09f), HairSubmesh, Quaternion.Euler(tilt, 0, 0));
            }
            b.Box(new Vector3(0, 0.66f, 0.93f), new Vector3(0.07f, 0.08f, 0.03f), HairSubmesh, Quaternion.Euler(30f, 0, 0));

            // Bridle: noseband, brow band and cheek straps
            b.Torus(new Vector3(0, 0.45f, 1.15f), new Vector3(0, 0.45f, 0.9f).normalized, 0.085f, 0.008f, 16, 4, LeatherSubmesh);
            b.Torus(new Vector3(0, 0.66f, 0.9f), new Vector3(0, 0.6f, 0.8f).normalized, 0.105f, 0.008f, 16, 4, LeatherSubmesh);
            b.Cylinder(new Vector3(-0.09f, 0.64f, 0.9f), BitLeft, 0.007f, 4, LeatherSubmesh);
            b.Cylinder(new Vector3(0.09f, 0.64f, 0.9f), BitRight, 0.007f, 4, LeatherSubmesh);
            b.Torus(BitLeft, Vector3.right, 0.018f, 0.004f, 10, 4, MetalSubmesh);
            b.Torus(BitRight, Vector3.right, 0.018f, 0.004f, 10, 4, MetalSubmesh);

            // Saddle pommel and the front of the seat
            b.Box(new Vector3(0, 0.05f, -0.12f), new Vector3(0.46f, 0.07f, 0.4f), LeatherSubmesh);
            b.Capsule(new Vector3(-0.08f, 0.1f, 0.06f), new Vector3(0.08f, 0.1f, 0.06f), 0.05f, 8, LeatherSubmesh);

            return b.ToMesh("VR Horse", false);
        }

        public static Material[] CreateMaterials()
        {
            Material[] materials = new Material[VRMeshBuilder.SubmeshCount];
            materials[CoatSubmesh] = VRMaterials.CreateWeapon(new Color(0.36f, 0.22f, 0.13f), 0f, 0.35f);
            materials[HairSubmesh] = VRMaterials.CreateWeapon(new Color(0.08f, 0.06f, 0.05f), 0f, 0.2f);
            materials[LeatherSubmesh] = VRMaterials.CreateWeapon(new Color(0.22f, 0.13f, 0.07f), 0f, 0.3f);
            materials[MetalSubmesh] = VRMaterials.CreateWeapon(new Color(0.7f, 0.7f, 0.72f), 0.9f, 0.6f);
            return materials;
        }
    }
}
