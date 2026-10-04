using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Procedural mesh construction for Lab 05.
    ///
    /// The important one here is <see cref="ChamferedBox"/>. A raw Unity cube has
    /// perfectly sharp 90-degree edges, which never catch a highlight, and that single
    /// fact is most of why a grey-box scene reads as unfinished. Replacing every cube
    /// with a box that has a 1-2 cm chamfer gives each edge a thin bright line under
    /// the key light, and the whole scene immediately looks modelled rather than
    /// blocked out.
    ///
    /// UVs are generated in world units (metres), so a 2 m wall and a 12 m wall built
    /// from the same material show the same physical texel density without anyone
    /// hand-tuning a tiling value.
    /// </summary>
    public static class Lab05Meshes
    {
        /// <summary>Accumulates geometry, then bakes it into a Mesh.</summary>
        private sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal,
                                 Vector2 ua, Vector2 ub, Vector2 uc)
            {
                // Flip the winding if it disagrees with the normal we were given, so
                // callers never have to reason about vertex order.
                Vector3 geometric = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(geometric, normal) < 0f)
                {
                    (b, c) = (c, b);
                    (ub, uc) = (uc, ub);
                }

                int baseIndex = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
                Normals.Add(normal); Normals.Add(normal); Normals.Add(normal);
                Uvs.Add(ua); Uvs.Add(ub); Uvs.Add(uc);
                Triangles.Add(baseIndex); Triangles.Add(baseIndex + 1); Triangles.Add(baseIndex + 2);
            }

            /// <summary>Quad a-b-c-d, assumed planar and convex, split into two triangles.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
                             Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Triangle(a, b, c, normal, ua, ub, uc);
                Triangle(a, c, d, normal, ua, uc, ud);
            }

            /// <summary>Quad with per-vertex (smooth) normals -- used on curved surfaces.</summary>
            public void QuadSmooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                                   Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
                                   Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
                Normals.Add(na); Normals.Add(nb); Normals.Add(nc); Normals.Add(nd);
                Uvs.Add(ua); Uvs.Add(ub); Uvs.Add(uc); Uvs.Add(ud);
                Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2);
                Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 3);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (Vertices.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                return mesh;
            }
        }

        // ======================================================== chamfered box

        /// <summary>
        /// A box of <paramref name="size"/> metres whose 12 edges are chamfered by
        /// <paramref name="chamfer"/> metres. Origin is the centre.
        /// </summary>
        public static Mesh ChamferedBox(Vector3 size, float chamfer = 0.02f, string name = "ChamferedBox")
        {
            var h = size * 0.5f;
            // Never let the chamfer eat more than 40% of the smallest half-extent.
            float c = Mathf.Min(chamfer, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.4f);
            c = Mathf.Max(c, 0.0005f);

            var b = new Builder();
            float[] half = { h.x, h.y, h.z };

            // A vertex is (corner signs, which axis it belongs to). On its own axis it
            // sits at the full half-extent; on the other two it is pulled in by c.
            Vector3 Vertex(int sx, int sy, int sz, int axis)
            {
                int[] s = { sx, sy, sz };
                var p = new Vector3();
                for (int a = 0; a < 3; a++)
                {
                    float extent = a == axis ? half[a] : half[a] - c;
                    p[a] = s[a] * extent;
                }
                return p;
            }

            Vector3 AxisVector(int axis, int sign)
            {
                var v = Vector3.zero;
                v[axis] = sign;
                return v;
            }

            // --- 6 faces -------------------------------------------------------
            for (int axis = 0; axis < 3; axis++)
            {
                int t1 = (axis + 1) % 3;
                int t2 = (axis + 2) % 3;

                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 normal = AxisVector(axis, sign);
                    var corners = new Vector3[4];
                    var uvs = new Vector2[4];
                    int[,] pattern = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };

                    for (int k = 0; k < 4; k++)
                    {
                        int[] s = new int[3];
                        s[axis] = sign;
                        s[t1] = pattern[k, 0];
                        s[t2] = pattern[k, 1];
                        corners[k] = Vertex(s[0], s[1], s[2], axis);
                        // World-unit UVs: metres along the two tangent axes.
                        uvs[k] = new Vector2(corners[k][t1], corners[k][t2]);
                    }

                    b.Quad(corners[0], corners[1], corners[2], corners[3], normal,
                           uvs[0], uvs[1], uvs[2], uvs[3]);
                }
            }

            // --- 12 edge chamfers ----------------------------------------------
            for (int a1 = 0; a1 < 3; a1++)
            {
                for (int a2 = a1 + 1; a2 < 3; a2++)
                {
                    int a3 = 3 - a1 - a2; // the axis the edge runs along

                    for (int s1 = -1; s1 <= 1; s1 += 2)
                    {
                        for (int s2 = -1; s2 <= 1; s2 += 2)
                        {
                            Vector3 n1 = AxisVector(a1, s1);
                            Vector3 n2 = AxisVector(a2, s2);
                            Vector3 normal = (n1 + n2).normalized;

                            int[] low = new int[3];
                            int[] high = new int[3];
                            low[a1] = high[a1] = s1;
                            low[a2] = high[a2] = s2;
                            low[a3] = -1;
                            high[a3] = 1;

                            Vector3 p0 = Vertex(low[0], low[1], low[2], a1);
                            Vector3 p1 = Vertex(low[0], low[1], low[2], a2);
                            Vector3 p2 = Vertex(high[0], high[1], high[2], a2);
                            Vector3 p3 = Vertex(high[0], high[1], high[2], a1);

                            b.Quad(p0, p1, p2, p3, normal,
                                   new Vector2(p0[a3], 0f), new Vector2(p1[a3], c),
                                   new Vector2(p2[a3], c), new Vector2(p3[a3], 0f));
                        }
                    }
                }
            }

            // --- 8 corner facets ------------------------------------------------
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p0 = Vertex(sx, sy, sz, 0);
                        Vector3 p1 = Vertex(sx, sy, sz, 1);
                        Vector3 p2 = Vertex(sx, sy, sz, 2);
                        Vector3 normal = new Vector3(sx, sy, sz).normalized;

                        b.Triangle(p0, p1, p2, normal,
                                   new Vector2(0f, 0f), new Vector2(c, 0f), new Vector2(0f, c));
                    }
                }
            }

            return b.ToMesh(name);
        }

        // ============================================================= cylinder

        /// <summary>
        /// Capped cylinder about the Y axis, centred on the origin. Pass different top
        /// and bottom radii to get a taper (used for columns, trunks and beacons).
        /// </summary>
        public static Mesh Cylinder(float bottomRadius, float topRadius, float height,
                                    int segments = 32, bool caps = true, string name = "Cylinder")
        {
            var b = new Builder();
            float half = height * 0.5f;
            float step = Mathf.PI * 2f / segments;

            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                Vector3 b0 = d0 * bottomRadius + Vector3.down * half;
                Vector3 b1 = d1 * bottomRadius + Vector3.down * half;
                Vector3 t0 = d0 * topRadius + Vector3.up * half;
                Vector3 t1 = d1 * topRadius + Vector3.up * half;

                // Tilt the side normal to match the taper, otherwise a cone lights flat.
                float slope = (bottomRadius - topRadius) / Mathf.Max(height, 1e-4f);
                Vector3 n0 = new Vector3(d0.x, slope, d0.z).normalized;
                Vector3 n1 = new Vector3(d1.x, slope, d1.z).normalized;

                float u0 = i / (float)segments;
                float u1 = (i + 1) / (float)segments;
                float circumference = Mathf.PI * 2f * Mathf.Max(bottomRadius, topRadius);

                b.QuadSmooth(b0, b1, t1, t0, n0, n1, n1, n0,
                             new Vector2(u0 * circumference, 0f),
                             new Vector2(u1 * circumference, 0f),
                             new Vector2(u1 * circumference, height),
                             new Vector2(u0 * circumference, height));

                if (!caps)
                    continue;

                if (topRadius > 1e-4f)
                {
                    b.Triangle(Vector3.up * half, t0, t1, Vector3.up,
                               Vector2.zero, new Vector2(t0.x, t0.z), new Vector2(t1.x, t1.z));
                }

                if (bottomRadius > 1e-4f)
                {
                    b.Triangle(Vector3.down * half, b1, b0, Vector3.down,
                               Vector2.zero, new Vector2(b1.x, b1.z), new Vector2(b0.x, b0.z));
                }
            }

            return b.ToMesh(name);
        }

        /// <summary>Flat annulus (a ring) in the XZ plane -- anchor rings and reticles.</summary>
        public static Mesh Ring(float innerRadius, float outerRadius, int segments = 64,
                                bool doubleSided = true, string name = "Ring")
        {
            var b = new Builder();
            float step = Mathf.PI * 2f / segments;

            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                Vector3 i0 = d0 * innerRadius, i1 = d1 * innerRadius;
                Vector3 o0 = d0 * outerRadius, o1 = d1 * outerRadius;

                float u0 = i / (float)segments;
                float u1 = (i + 1) / (float)segments;

                b.Quad(i0, i1, o1, o0, Vector3.up,
                       new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));

                if (doubleSided)
                {
                    b.Quad(i0, o0, o1, i1, Vector3.down,
                           new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f));
                }
            }

            return b.ToMesh(name);
        }

        /// <summary>Subdivided ground quad in the XZ plane, centred on the origin.</summary>
        public static Mesh Ground(float size, int subdivisions = 24, string name = "Ground")
        {
            var b = new Builder();
            float half = size * 0.5f;
            float step = size / subdivisions;

            for (int z = 0; z < subdivisions; z++)
            {
                for (int x = 0; x < subdivisions; x++)
                {
                    float x0 = -half + x * step, x1 = x0 + step;
                    float z0 = -half + z * step, z1 = z0 + step;

                    b.Quad(new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0),
                           new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), Vector3.up,
                           new Vector2(x0, z0), new Vector2(x1, z0),
                           new Vector2(x1, z1), new Vector2(x0, z1));
                }
            }

            return b.ToMesh(name);
        }

        // ================================================================= rock

        /// <summary>
        /// A boulder: an icosphere pushed around by layered noise, then flattened
        /// slightly so it sits on the ground instead of looking like it is floating.
        /// </summary>
        public static Mesh Rock(float radius, int seed, int subdivisions = 2, string name = "Rock")
        {
            var (verts, tris) = Icosphere(subdivisions);

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 dir = verts[i].normalized;

                float broad = Lab05Textures.Fbm(dir.x * 0.5f + 0.5f, dir.z * 0.5f + 0.5f, 4, 3, seed);
                float detail = Lab05Textures.Ridged(dir.x * 0.5f + 0.5f, dir.y * 0.5f + 0.5f, 10, 3, seed + 17);

                float r = radius * (0.74f + broad * 0.38f + detail * 0.16f);
                Vector3 p = dir * r;
                p.y *= 0.78f;                      // squash: boulders are wider than tall
                p.y = Mathf.Max(p.y, -radius * 0.55f); // flatten the base
                verts[i] = p;
            }

            var b = new Builder();
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]];
                Vector3 bb = verts[tris[t + 1]];
                Vector3 cc = verts[tris[t + 2]];
                Vector3 n = Vector3.Cross(bb - a, cc - a).normalized;

                // Faceted shading suits rock, and the world-space UVs keep the
                // texture from stretching on the elongated faces.
                b.Triangle(a, bb, cc, n,
                           new Vector2(a.x + a.z, a.y),
                           new Vector2(bb.x + bb.z, bb.y),
                           new Vector2(cc.x + cc.z, cc.y));
            }

            return b.ToMesh(name);
        }

        private static (List<Vector3>, List<int>) Icosphere(int subdivisions)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var verts = new List<Vector3>
            {
                new Vector3(-1,  t, 0), new Vector3( 1,  t, 0), new Vector3(-1, -t, 0), new Vector3( 1, -t, 0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;

            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>(tris.Count * 4);
                var cache = new Dictionary<long, int>();

                int Midpoint(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int existing))
                        return existing;

                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                    int index = verts.Count - 1;
                    cache[key] = index;
                    return index;
                }

                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Midpoint(a, b), bc = Midpoint(b, c), ca = Midpoint(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }

                tris = next;
            }

            return (verts, tris);
        }

        // ================================================================ trees

        /// <summary>
        /// Conifer foliage: a stack of drooping cone skirts that get smaller towards the
        /// tip. Far cheaper than a billboard-card tree and it holds up at VR's close
        /// viewing distance, where cards fall apart.
        /// </summary>
        public static Mesh ConiferFoliage(float height, float baseRadius, int tiers = 6,
                                          int segments = 14, string name = "ConiferFoliage")
        {
            var b = new Builder();

            for (int tier = 0; tier < tiers; tier++)
            {
                float t = tier / (float)tiers;
                float tierBottom = height * (0.12f + t * 0.78f);
                float tierHeight = height * 0.26f * (1f - t * 0.55f);
                float radius = baseRadius * (1f - t * 0.82f);
                float droop = tierHeight * 0.28f;

                float step = Mathf.PI * 2f / segments;
                Vector3 apex = Vector3.up * (tierBottom + tierHeight);

                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * step;
                    float a1 = (i + 1) * step;

                    // Jitter each skirt tip so the silhouette is not a perfect cone.
                    float j0 = 0.82f + Lab05Textures.ValueNoise(a0 / (Mathf.PI * 2f), t, 16, Lab05Design.Seed + tier) * 0.36f;
                    float j1 = 0.82f + Lab05Textures.ValueNoise(a1 / (Mathf.PI * 2f), t, 16, Lab05Design.Seed + tier) * 0.36f;

                    var p0 = new Vector3(Mathf.Cos(a0) * radius * j0, tierBottom - droop, Mathf.Sin(a0) * radius * j0);
                    var p1 = new Vector3(Mathf.Cos(a1) * radius * j1, tierBottom - droop, Mathf.Sin(a1) * radius * j1);

                    Vector3 n = Vector3.Cross(p1 - apex, p0 - apex).normalized;
                    if (n.y < 0f) n = -n;

                    b.Triangle(apex, p0, p1, n,
                               new Vector2(0.5f, 1f),
                               new Vector2(i / (float)segments, 0f),
                               new Vector2((i + 1) / (float)segments, 0f));
                }
            }

            return b.ToMesh(name);
        }

        /// <summary>
        /// Broadleaf canopy: several overlapping deformed spheres, which gives a lumpy
        /// organic silhouette rather than one obvious ball.
        /// </summary>
        public static Mesh BroadleafFoliage(float radius, int seed, int clusters = 5, string name = "BroadleafFoliage")
        {
            var b = new Builder();
            var rng = new System.Random(seed);

            for (int cluster = 0; cluster < clusters; cluster++)
            {
                var centre = cluster == 0
                    ? Vector3.zero
                    : new Vector3(
                        (float)(rng.NextDouble() - 0.5) * radius * 1.25f,
                        (float)(rng.NextDouble() - 0.35) * radius * 0.85f,
                        (float)(rng.NextDouble() - 0.5) * radius * 1.25f);

                float r = radius * (cluster == 0 ? 0.92f : 0.52f + (float)rng.NextDouble() * 0.34f);
                var (verts, tris) = Icosphere(1);

                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 d = verts[i];
                    float n = Lab05Textures.Fbm(d.x * 0.5f + 0.5f, d.z * 0.5f + 0.5f, 5, 3, seed + cluster * 31);
                    verts[i] = centre + d * r * (0.80f + n * 0.42f);
                }

                for (int t = 0; t < tris.Count; t += 3)
                {
                    Vector3 p0 = verts[tris[t]], p1 = verts[tris[t + 1]], p2 = verts[tris[t + 2]];
                    // Sphere-ish normals keep the canopy reading soft instead of faceted.
                    Vector3 n0 = (p0 - centre).normalized;
                    Vector3 n1 = (p1 - centre).normalized;
                    Vector3 n2 = (p2 - centre).normalized;

                    int baseIndex = b.Vertices.Count;
                    b.Vertices.Add(p0); b.Vertices.Add(p1); b.Vertices.Add(p2);
                    b.Normals.Add(n0); b.Normals.Add(n1); b.Normals.Add(n2);
                    b.Uvs.Add(new Vector2(p0.x, p0.y));
                    b.Uvs.Add(new Vector2(p1.x, p1.y));
                    b.Uvs.Add(new Vector2(p2.x, p2.y));
                    b.Triangles.Add(baseIndex); b.Triangles.Add(baseIndex + 1); b.Triangles.Add(baseIndex + 2);
                }
            }

            return b.ToMesh(name);
        }

        /// <summary>Tapered, slightly bent trunk with optional branch stubs.</summary>
        public static Mesh Trunk(float height, float bottomRadius, float topRadius,
                                 int seed, int segments = 10, int rings = 6, string name = "Trunk")
        {
            var b = new Builder();
            float step = Mathf.PI * 2f / segments;
            var rng = new System.Random(seed);
            float leanX = (float)(rng.NextDouble() - 0.5) * height * 0.07f;
            float leanZ = (float)(rng.NextDouble() - 0.5) * height * 0.07f;

            Vector3 Centre(float t) => new Vector3(leanX * t * t, t * height, leanZ * t * t);
            float Radius(float t) => Mathf.Lerp(bottomRadius, topRadius, Mathf.Pow(t, 0.7f));

            for (int r = 0; r < rings; r++)
            {
                float t0 = r / (float)rings;
                float t1 = (r + 1) / (float)rings;
                Vector3 c0 = Centre(t0), c1 = Centre(t1);
                float r0 = Radius(t0), r1 = Radius(t1);

                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * step, a1 = (i + 1) * step;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                    // Gentle lobing so the trunk is not a perfect circle in section.
                    float l00 = 1f + Mathf.Sin(a0 * 3f + t0 * 4f) * 0.07f;
                    float l10 = 1f + Mathf.Sin(a1 * 3f + t0 * 4f) * 0.07f;
                    float l01 = 1f + Mathf.Sin(a0 * 3f + t1 * 4f) * 0.07f;
                    float l11 = 1f + Mathf.Sin(a1 * 3f + t1 * 4f) * 0.07f;

                    Vector3 p00 = c0 + d0 * r0 * l00;
                    Vector3 p10 = c0 + d1 * r0 * l10;
                    Vector3 p11 = c1 + d1 * r1 * l11;
                    Vector3 p01 = c1 + d0 * r1 * l01;

                    float circ = Mathf.PI * 2f * bottomRadius;
                    b.QuadSmooth(p00, p10, p11, p01, d0, d1, d1, d0,
                                 new Vector2(i / (float)segments * circ, t0 * height),
                                 new Vector2((i + 1) / (float)segments * circ, t0 * height),
                                 new Vector2((i + 1) / (float)segments * circ, t1 * height),
                                 new Vector2(i / (float)segments * circ, t1 * height));
                }
            }

            return b.ToMesh(name);
        }

        // =============================================================== saving

        /// <summary>Writes a mesh into the Lab 05 generated-mesh folder, keeping its GUID stable.</summary>
        public static Mesh Save(Mesh mesh, string assetName)
        {
            return Lab05Design.SaveAsset(mesh, $"{Lab05Design.MeshesFolder}/{assetName}.asset");
        }
    }
}
