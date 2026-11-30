// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Small procedural modelling toolkit for VR weapons and hands.
//                  Lathe/sweep surfaces get smooth normals; blades and plates are faceted like forged metal.
//                  Every vertex carries a colour that the weapon shader multiplies with its material colour,
//                  which gives leather wraps, wood grain and edge highlights without textures.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRMeshBuilder
    {
        public const int SubmeshCount = 4;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int>[] triangles = new List<int>[SubmeshCount];

        Matrix4x4 transform = Matrix4x4.identity;
        Matrix4x4 normalTransform = Matrix4x4.identity;

        /// <summary>Transform applied to every primitive added (posing hands, flattening a torso into an oval, etc.).</summary>
        public Matrix4x4 Transform
        {
            get { return transform; }
            set
            {
                transform = value;
                // Reason: normals need the inverse transpose, or non-uniform scaling tilts them and shading looks wrong
                normalTransform = value.inverse.transpose;
            }
        }

        /// <summary>Vertex colour of following primitives (multiplied with the submesh material colour).</summary>
        public Color Tint = Color.white;

        public VRMeshBuilder()
        {
            for (int i = 0; i < SubmeshCount; i++)
                triangles[i] = new List<int>();
        }

        #region Smooth surfaces

        /// <summary>
        /// Surface of revolution around the line from-to. Profile radii are sampled at ts (0..1 along the line).
        /// Optional ringTints colour each ring (e.g. alternating leather wrap bands).
        /// </summary>
        public void Lathe(Vector3 from, Vector3 to, float[] ts, float[] radii, int sides, int submesh, Color[] ringTints = null)
        {
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < 1e-6f || ts.Length < 2)
                return;
            Vector3 dir = axis / length;
            Vector3 side = Perpendicular(dir);
            Vector3 up = Vector3.Cross(dir, side);

            int rings = ts.Length;
            int start = vertices.Count;
            for (int r = 0; r < rings; r++)
            {
                // Profile slope gives the normal tilt (central difference)
                int r0 = Mathf.Max(r - 1, 0);
                int r1 = Mathf.Min(r + 1, rings - 1);
                float slope = (radii[r1] - radii[r0]) / Mathf.Max((ts[r1] - ts[r0]) * length, 1e-6f);
                Vector3 centre = from + axis * ts[r];
                Color tint = ringTints != null ? ringTints[r] * Tint : Tint;

                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 radial = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    AddVertex(centre + radial * radii[r], (radial - dir * slope).normalized, tint);
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * stride + s;
                    int b = a + stride;
                    AddTriangleOutward(a, b, b + 1, submesh);
                    AddTriangleOutward(a, b + 1, a + 1, submesh);
                }
            }

            if (radii[0] > 1e-5f)
                Cap(from, -dir, side, up, radii[0], sides, submesh);
            if (radii[rings - 1] > 1e-5f)
                Cap(to, dir, side, up, radii[rings - 1], sides, submesh);
        }

        public void Cylinder(Vector3 from, Vector3 to, float radius, int sides, int submesh)
        {
            Lathe(from, to, new[] { 0f, 1f }, new[] { radius, radius }, sides, submesh);
        }

        public void Cone(Vector3 baseCentre, Vector3 tip, float radius, int sides, int submesh)
        {
            Lathe(baseCentre, tip, new[] { 0f, 1f }, new[] { radius, 0f }, sides, submesh);
        }

        public void Sphere(Vector3 centre, float radius, int sides, int submesh)
        {
            Capsule(centre, centre, radius, sides, submesh);
        }

        /// <summary>Cylinder with hemispherical ends, used for fingers, nocks and pommels.</summary>
        public void Capsule(Vector3 a, Vector3 b, float radius, int sides, int submesh)
        {
            Vector3 dir = b - a;
            dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector3.forward;
            Vector3 from = a - dir * radius;
            Vector3 to = b + dir * radius;
            float length = (to - from).magnitude;

            const int capRings = 4;
            List<float> ts = new List<float>();
            List<float> rs = new List<float>();
            for (int i = 0; i <= capRings; i++)
            {
                float angle = Mathf.PI * 0.5f * i / capRings;
                ts.Add(radius * (1f - Mathf.Cos(angle)) / length);
                rs.Add(radius * Mathf.Sin(angle));
            }
            for (int i = capRings; i >= 0; i--)
            {
                float angle = Mathf.PI * 0.5f * i / capRings;
                ts.Add(1f - radius * (1f - Mathf.Cos(angle)) / length);
                rs.Add(radius * Mathf.Sin(angle));
            }
            Lathe(from, to, ts.ToArray(), rs.ToArray(), sides, submesh);
        }

        /// <summary>Ring around centre with the given axis (chain links, collars, shield rims).</summary>
        public void Torus(Vector3 centre, Vector3 axis, float majorRadius, float minorRadius, int segments, int sides, int submesh)
        {
            Vector3 n = axis.normalized;
            Vector3 u = Perpendicular(n);
            Vector3 w = Vector3.Cross(n, u);
            int start = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector3 radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                Vector3 ringCentre = centre + radial * majorRadius;
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    Vector3 normal = radial * Mathf.Cos(b) + n * Mathf.Sin(b);
                    AddVertex(ringCentre + normal * minorRadius, normal, Tint);
                }
            }

            int stride = sides + 1;
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * stride + j;
                    int b = a + stride;
                    AddTriangleOutward(a, b, b + 1, submesh);
                    AddTriangleOutward(a, b + 1, a + 1, submesh);
                }
            }
        }

        #endregion

        #region Faceted surfaces

        /// <summary>
        /// Sweeps a closed cross-section along +Z (in builder space) from section 0 to section N, then closes to tip.
        /// sections[i] are 2D points (x, y) at z = zs[i]. All sections must have the same point count.
        /// Faces are flat for crisp, forged-looking blades.
        /// faceTints[s][i] colours the face from point i to i+1 between section s and s+1 (last row: the tip).
        /// centres[s] is a point inside section s; needed when sections are offset from the Z axis (curved blades).
        /// </summary>
        public void Sweep(Vector2[][] sections, float[] zs, Vector3 tip, int submesh, Color[][] faceTints = null, Vector2[] centres = null)
        {
            int count = sections[0].Length;
            for (int s = 0; s < sections.Length - 1; s++)
            {
                Vector3 centre = (SectionCentre(centres, s, zs[s]) + SectionCentre(centres, s + 1, zs[s + 1])) * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    Vector3 a = To3(sections[s][i], zs[s]);
                    Vector3 b = To3(sections[s][j], zs[s]);
                    Vector3 c = To3(sections[s + 1][j], zs[s + 1]);
                    Vector3 d = To3(sections[s + 1][i], zs[s + 1]);
                    Color tint = faceTints != null ? faceTints[s][i] * Tint : Tint;
                    FlatQuad(a, b, c, d, centre, tint, submesh);
                }
            }

            int last = sections.Length - 1;
            Vector3 tipCentre = (SectionCentre(centres, last, zs[last]) + tip) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                Color tint = faceTints != null ? faceTints[last][i] * Tint : Tint;
                FlatTriangle(To3(sections[last][i], zs[last]), To3(sections[last][j], zs[last]), tip, tipCentre, tint, submesh);
            }

            // Close the base (hidden inside the guard, but avoids see-through gaps)
            Vector3 baseCentre = SectionCentre(centres, 0, zs[0]);
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                FlatTriangle(To3(sections[0][i], zs[0]), To3(sections[0][j], zs[0]), baseCentre, baseCentre + Vector3.forward, Tint, submesh);
            }
        }

        /// <summary>
        /// Lens-shaped plate: thick at centre, thin at the outline. Outline must be star-shaped around centre
        /// and lie in the plane through centre with the given normal (axe blades, mace flanges, claws).
        /// </summary>
        public void Plate(Vector3 centre, Vector3 normal, Vector3[] outline, float centreThickness, float edgeThickness, int submesh, Color? edgeTint = null)
        {
            Vector3 n = normal.normalized;
            Vector3 front = centre + n * centreThickness * 0.5f;
            Vector3 back = centre - n * centreThickness * 0.5f;
            Color edge = (edgeTint ?? Color.white) * Tint;
            for (int i = 0; i < outline.Length; i++)
            {
                int j = (i + 1) % outline.Length;
                Vector3 af = outline[i] + n * edgeThickness * 0.5f;
                Vector3 bf = outline[j] + n * edgeThickness * 0.5f;
                Vector3 ab = outline[i] - n * edgeThickness * 0.5f;
                Vector3 bb = outline[j] - n * edgeThickness * 0.5f;
                FlatTriangle(front, af, bf, centre - n, Tint, submesh);
                FlatTriangle(back, bb, ab, centre + n, Tint, submesh);
                FlatQuad(af, bf, bb, ab, centre, edge, submesh);
            }
        }

        /// <summary>
        /// Smooth tube through centres with rounded-rectangle sections: widths across, thicknesses along ups
        /// (back of the hand / finger). roundness 2 is an ellipse, higher is flatter-sided (palm). Ends are capped.
        /// </summary>
        public void Loft(Vector3[] centres, Vector3[] ups, float[] widths, float[] thicknesses, float roundness, int sides, int submesh)
        {
            int n = centres.Length;
            int first = vertices.Count;
            float e = 2f / roundness;
            for (int i = 0; i < n; i++)
            {
                Vector3 tangent = (centres[Mathf.Min(i + 1, n - 1)] - centres[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 up = Vector3.ProjectOnPlane(ups[i], tangent).normalized;
                Vector3 side = Vector3.Cross(up, tangent);
                float hw = Mathf.Max(widths[i] * 0.5f, 1e-5f), ht = Mathf.Max(thicknesses[i] * 0.5f, 1e-5f);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), y = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), e);
                    // Reason: the gradient of the superellipse gives normals that stay smooth around its flat sides
                    float nx = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f - e) / hw, ny = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f - e) / ht;
                    AddVertex(centres[i] + side * (x * hw) + up * (y * ht), (side * nx + up * ny).normalized, Tint);
                }
            }
            for (int i = 0; i < n - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * sides + s, b = first + i * sides + (s + 1) % sides;
                    AddTriangleOutward(a, b, b + sides, submesh);
                    AddTriangleOutward(a, b + sides, a + sides, submesh);
                }
            }
            for (int end = 0; end < 2; end++)
            {
                int ring = end == 0 ? first : first + (n - 1) * sides;
                Vector3 centre = end == 0 ? centres[0] : centres[n - 1];
                Vector3 outward = end == 0 ? centres[0] - centres[1] : centres[n - 1] - centres[n - 2];
                int middle = vertices.Count;
                AddVertex(centre, outward.normalized, Tint);
                for (int s = 0; s < sides; s++)
                    AddTriangleOutward(middle, ring + s, ring + (s + 1) % sides, submesh);
            }
        }

        public void Box(Vector3 centre, Vector3 size, int submesh, Quaternion? rotation = null)
        {
            Quaternion r = rotation ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            Vector3[] c = new Vector3[8];
            for (int i = 0; i < 8; i++)
                c[i] = centre + r * new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);

            FlatQuad(c[0], c[2], c[3], c[1], centre, Tint, submesh);
            FlatQuad(c[5], c[7], c[6], c[4], centre, Tint, submesh);
            FlatQuad(c[4], c[6], c[2], c[0], centre, Tint, submesh);
            FlatQuad(c[1], c[3], c[7], c[5], centre, Tint, submesh);
            FlatQuad(c[2], c[6], c[7], c[3], centre, Tint, submesh);
            FlatQuad(c[4], c[0], c[1], c[5], centre, Tint, submesh);
        }

        #endregion

        #region Output

        /// <summary>Builds the mesh. Mirror flips X (right-hand model to left hand).</summary>
        public Mesh ToMesh(string name, bool mirror)
        {
            Mesh mesh = new Mesh { name = "VR " + name + (mirror ? " (L)" : "") };
            List<Vector3> v = vertices;
            List<Vector3> n = normals;
            if (mirror)
            {
                v = new List<Vector3>(vertices.Count);
                n = new List<Vector3>(normals.Count);
                for (int i = 0; i < vertices.Count; i++)
                {
                    v.Add(new Vector3(-vertices[i].x, vertices[i].y, vertices[i].z));
                    n.Add(new Vector3(-normals[i].x, normals[i].y, normals[i].z));
                }
            }

            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(colors);
            mesh.subMeshCount = SubmeshCount;
            for (int i = 0; i < SubmeshCount; i++)
            {
                List<int> tris = triangles[i];
                if (mirror)
                {
                    // Mirroring reverses winding; swap two indices per triangle to keep faces pointing outward
                    tris = new List<int>(triangles[i]);
                    for (int t = 0; t < tris.Count; t += 3)
                    {
                        int swap = tris[t + 1];
                        tris[t + 1] = tris[t + 2];
                        tris[t + 2] = swap;
                    }
                }
                mesh.SetTriangles(tris, i);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        #endregion

        #region Helpers

        static Vector3 To3(Vector2 p, float z)
        {
            return new Vector3(p.x, p.y, z);
        }

        static Vector3 SectionCentre(Vector2[] centres, int section, float z)
        {
            return centres == null ? new Vector3(0, 0, z) : To3(centres[section], z);
        }

        static Vector3 Perpendicular(Vector3 dir)
        {
            Vector3 reference = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(reference, dir).normalized;
        }

        void Cap(Vector3 centre, Vector3 outward, Vector3 side, Vector3 up, float radius, int sides, int submesh)
        {
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2f / sides;
                float a1 = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = centre + (side * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * radius;
                Vector3 p1 = centre + (side * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * radius;
                FlatTriangle(centre, p0, p1, centre - outward, Tint, submesh);
            }
        }

        void AddVertex(Vector3 position, Vector3 normal, Color color)
        {
            vertices.Add(transform.MultiplyPoint3x4(position));
            normals.Add(normalTransform.MultiplyVector(normal).normalized);
            colors.Add(color);
        }

        /// <summary>Adds a triangle from existing smooth vertices, wound so its face agrees with the vertex normals.</summary>
        void AddTriangleOutward(int a, int b, int c, int submesh)
        {
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            Vector3 n = normals[a] + normals[b] + normals[c];
            List<int> tris = triangles[submesh];
            tris.Add(a);
            if (Vector3.Dot(face, n) >= 0)
            {
                tris.Add(b);
                tris.Add(c);
            }
            else
            {
                tris.Add(c);
                tris.Add(b);
            }
        }

        /// <summary>Flat-shaded triangle facing away from inside (a point inside the solid, builder space).</summary>
        void FlatTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color tint, int submesh)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f)
                return;
            n.Normalize();
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0)
            {
                Vector3 swap = b;
                b = c;
                c = swap;
                n = -n;
            }

            int index = vertices.Count;
            AddVertex(a, n, tint);
            AddVertex(b, n, tint);
            AddVertex(c, n, tint);
            List<int> tris = triangles[submesh];
            tris.Add(index);
            tris.Add(index + 1);
            tris.Add(index + 2);
        }

        void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color tint, int submesh)
        {
            FlatTriangle(a, b, c, inside, tint, submesh);
            FlatTriangle(a, c, d, inside, tint, submesh);
        }

        #endregion
    }
}
