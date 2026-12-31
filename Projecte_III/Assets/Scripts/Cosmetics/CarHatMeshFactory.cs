using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Cached zero-leak procedural 3D mesh sculptor for all 6 MotorBrawl unlockable cosmetic hats (F-020).
    /// Builds smooth lathe-revolved silhouettes, curved sweeping Viking horns, stitched baseball cap panels,
    /// twisted airfoil propeller blades, flared scalloped Royal Crown arches, faceted gems, sculpted torus halo,
    /// and feathered angel wings — zero Unity debug primitives and zero runtime mesh leaks!
    /// </summary>
    public static class CarHatMeshFactory
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        private static Mesh GetOrBuild(string key, System.Func<Mesh> builder)
        {
            if (Cache.TryGetValue(key, out Mesh existing) && existing != null)
                return existing;

            Mesh mesh = builder();
            mesh.name = $"MB_HatMesh_{key}";
            mesh.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = mesh;
            return mesh;
        }

        // -------------------------------------------------------------------------
        // GENERIC SCULPTING PRIMITIVES (Lathe, Swept Tube, Torus, Octahedron)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Smooth surface of revolution around +Y from a 2D (radius, y) profile.
        /// Closed cleanly at top and bottom when endpoint radii are > 0.
        /// </summary>
        public static Mesh BuildLatheMesh(string key, Vector2[] profile, int radialSegments = 24, bool capBottom = true, bool capTop = true)
        {
            return GetOrBuild(key, () =>
            {
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();

                int rings = profile.Length;
                int stride = radialSegments + 1;

                for (int r = 0; r < rings; r++)
                {
                    float rad = Mathf.Max(0f, profile[r].x);
                    float y = profile[r].y;
                    float v = rings > 1 ? (float)r / (rings - 1) : 0f;

                    for (int s = 0; s <= radialSegments; s++)
                    {
                        float u = (float)s / radialSegments;
                        float ang = u * Mathf.PI * 2f;
                        verts.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
                        uvs.Add(new Vector2(u, v));
                    }
                }

                for (int r = 0; r < rings - 1; r++)
                {
                    for (int s = 0; s < radialSegments; s++)
                    {
                        int a = r * stride + s;
                        int b = (r + 1) * stride + s;
                        int c = (r + 1) * stride + s + 1;
                        int d = r * stride + s + 1;
                        // Outward-facing winding in Unity left-handed coordinates
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                }

                if (capBottom && profile[0].x > 0.001f)
                {
                    int centerIdx = verts.Count;
                    verts.Add(new Vector3(0f, profile[0].y, 0f));
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < radialSegments; s++)
                    {
                        tris.Add(centerIdx);
                        tris.Add(s);
                        tris.Add(s + 1);
                    }
                }

                if (capTop && profile[rings - 1].x > 0.001f)
                {
                    int topStart = (rings - 1) * stride;
                    int centerIdx = verts.Count;
                    verts.Add(new Vector3(0f, profile[rings - 1].y, 0f));
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < radialSegments; s++)
                    {
                        tris.Add(centerIdx);
                        tris.Add(topStart + s + 1);
                        tris.Add(topStart + s);
                    }
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Smooth beveled rounded-square plate (used for Traffic Cone heavy rubber base).
        /// </summary>
        public static Mesh BuildBeveledSquareBase(string key, float halfSize, float cornerRadius, float height)
        {
            return GetOrBuild(key, () =>
            {
                const int perCorner = 5;
                var ring = new List<Vector2>();
                Vector2[] centers =
                {
                    new Vector2( halfSize - cornerRadius,  halfSize - cornerRadius),
                    new Vector2(-halfSize + cornerRadius,  halfSize - cornerRadius),
                    new Vector2(-halfSize + cornerRadius, -halfSize + cornerRadius),
                    new Vector2( halfSize - cornerRadius, -halfSize + cornerRadius),
                };

                for (int c = 0; c < 4; c++)
                {
                    float a0 = c * Mathf.PI * 0.5f;
                    for (int k = 0; k <= perCorner; k++)
                    {
                        float a = a0 + (k / (float)perCorner) * Mathf.PI * 0.5f;
                        ring.Add(centers[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cornerRadius);
                    }
                }

                int n = ring.Count;
                var verts = new List<Vector3>();
                var tris = new List<int>();

                // Bottom ring, mid lip, beveled top ring
                float[] ys = { 0f, height * 0.65f, height };
                float[] scales = { 1.0f, 1.0f, 0.90f };

                for (int l = 0; l < 3; l++)
                {
                    for (int i = 0; i < n; i++)
                        verts.Add(new Vector3(ring[i].x * scales[l], ys[l], ring[i].y * scales[l]));
                }

                for (int l = 0; l < 2; l++)
                {
                    int r0 = l * n;
                    int r1 = (l + 1) * n;
                    for (int i = 0; i < n; i++)
                    {
                        int next = (i + 1) % n;
                        tris.Add(r0 + i); tris.Add(r1 + i); tris.Add(r1 + next);
                        tris.Add(r0 + i); tris.Add(r1 + next); tris.Add(r0 + next);
                    }
                }

                // Top cap
                int topCenter = verts.Count;
                verts.Add(new Vector3(0f, height, 0f));
                int topStart = 2 * n;
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    tris.Add(topCenter); tris.Add(topStart + next); tris.Add(topStart + i);
                }

                // Bottom cap
                int botCenter = verts.Count;
                verts.Add(new Vector3(0f, 0f, 0f));
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    tris.Add(botCenter); tris.Add(i); tris.Add(next);
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Smooth curved sweeping horn (for Viking Helmet) tapered cleanly from socket to sharp point.
        /// </summary>
        public static Mesh BuildCurvedVikingHorn(string key, bool mirrorX)
        {
            return GetOrBuild(key, () =>
            {
                const int steps = 14;
                const int radial = 12;
                float sx = mirrorX ? -1f : 1f;

                var centers = new Vector3[steps + 1];
                var radii = new float[steps + 1];

                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    // Graceful Viking sweep: flares outward, curves slightly forward, sweeps high upward to a fierce tip
                    float x = sx * (0.34f + 0.44f * Mathf.Sin(t * Mathf.PI * 0.62f) + 0.04f * t);
                    float y = 0.25f + 0.04f * Mathf.Sin(t * Mathf.PI) + 0.50f * Mathf.Pow(t, 1.85f);
                    float z = 0.03f + 0.14f * Mathf.Sin(t * Mathf.PI * 0.85f);
                    centers[i] = new Vector3(x, y, z);
                    radii[i] = Mathf.Lerp(0.115f, 0.008f, Mathf.Pow(t, 0.88f));
                }

                return BuildSweptTubeMesh(centers, radii, radial);
            });
        }

        private static Mesh BuildSweptTubeMesh(Vector3[] centers, float[] radii, int radial)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int rings = centers.Length;
            int stride = radial + 1;

            for (int r = 0; r < rings; r++)
            {
                Vector3 tangent;
                if (r == 0) tangent = (centers[1] - centers[0]).normalized;
                else if (r == rings - 1) tangent = (centers[r] - centers[r - 1]).normalized;
                else tangent = (centers[r + 1] - centers[r - 1]).normalized;

                Vector3 upRef = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
                Vector3 sideA = Vector3.Cross(upRef, tangent).normalized;
                Vector3 sideB = Vector3.Cross(tangent, sideA).normalized;

                for (int s = 0; s <= radial; s++)
                {
                    float ang = (s / (float)radial) * Mathf.PI * 2f;
                    Vector3 offset = (sideA * Mathf.Cos(ang) + sideB * Mathf.Sin(ang)) * radii[r];
                    verts.Add(centers[r] + offset);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < radial; s++)
                {
                    int a = r * stride + s;
                    int b = (r + 1) * stride + s;
                    int c = (r + 1) * stride + s + 1;
                    int d = r * stride + s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            // Cap tip
            int tipCenter = verts.Count;
            verts.Add(centers[rings - 1]);
            int tipStart = (rings - 1) * stride;
            for (int s = 0; s < radial; s++)
            {
                tris.Add(tipCenter);
                tris.Add(tipStart + s);
                tris.Add(tipStart + s + 1);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Single stitched pie-wedge dome panel (1/6th of a hemisphere) so the Propeller Cap has vibrant alternating color panels!
        /// </summary>
        public static Mesh BuildCapDomeWedge(string key, int wedgeIndex, int totalWedges, float radius, float height)
        {
            return GetOrBuild(key, () =>
            {
                const int latSteps = 8;
                const int lonSteps = 5;
                float aStart = (wedgeIndex / (float)totalWedges) * Mathf.PI * 2f;
                float aEnd = ((wedgeIndex + 1) / (float)totalWedges) * Mathf.PI * 2f;

                var verts = new List<Vector3>();
                var tris = new List<int>();
                int stride = lonSteps + 1;

                for (int lat = 0; lat <= latSteps; lat++)
                {
                    float phi = (lat / (float)latSteps) * (Mathf.PI * 0.5f); // 0 = rim, pi/2 = apex
                    float r = Mathf.Cos(phi) * radius;
                    float y = 0.04f + Mathf.Sin(phi) * height;

                    for (int lon = 0; lon <= lonSteps; lon++)
                    {
                        float a = Mathf.Lerp(aStart, aEnd, lon / (float)lonSteps);
                        verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                    }
                }

                for (int lat = 0; lat < latSteps; lat++)
                {
                    for (int lon = 0; lon < lonSteps; lon++)
                    {
                        int a = lat * stride + lon;
                        int b = (lat + 1) * stride + lon;
                        int c = (lat + 1) * stride + lon + 1;
                        int d = lat * stride + lon + 1;
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Smooth curved sporty baseball cap visor sweeping forward (+Z) with classic slight arch.
        /// </summary>
        public static Mesh BuildCurvedCapVisor(string key)
        {
            return GetOrBuild(key, () =>
            {
                const int segs = 12;
                var verts = new List<Vector3>();
                var tris = new List<int>();

                // Top & bottom thin shell arcing over front 130 degrees (+Z)
                for (int layer = 0; layer < 2; layer++)
                {
                    float thick = layer == 0 ? 0.025f : -0.025f;
                    for (int ring = 0; ring < 2; ring++)
                    {
                        for (int s = 0; s <= segs; s++)
                        {
                            float t = s / (float)segs; // 0..1 across width
                            float u = (t - 0.5f) * 2f; // -1..1
                            float ang = u * 1.15f; // ~ +/- 66 deg around +Z
                            float innerR = 0.36f;
                            float outerR = 0.36f + 0.42f * Mathf.Cos(u * Mathf.PI * 0.48f);
                            float r = ring == 0 ? innerR : outerR;
                            float archY = 0.08f - 0.045f * u * u + (ring == 1 ? -0.02f : 0.01f) + thick;
                            verts.Add(new Vector3(Mathf.Sin(ang) * r, archY, Mathf.Cos(ang) * r));
                        }
                    }
                }

                int row = segs + 1;
                // Top surface (layer 0)
                for (int s = 0; s < segs; s++)
                {
                    int a = s;
                    int b = row + s;
                    int c = row + s + 1;
                    int d = s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
                // Bottom surface (layer 1)
                int off = 2 * row;
                for (int s = 0; s < segs; s++)
                {
                    int a = off + s;
                    int b = off + row + s;
                    int c = off + row + s + 1;
                    int d = off + s + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
                // Outer curved front lip
                for (int s = 0; s < segs; s++)
                {
                    int t0 = row + s;
                    int t1 = row + s + 1;
                    int b0 = off + row + s;
                    int b1 = off + row + s + 1;
                    tris.Add(t0); tris.Add(t1); tris.Add(b1);
                    tris.Add(t0); tris.Add(b1); tris.Add(b0);
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Sculpted tapered, slightly pitched airfoil propeller blade extending along +X.
        /// </summary>
        public static Mesh BuildPropellerBlade(string key)
        {
            return GetOrBuild(key, () =>
            {
                const int steps = 8;
                var verts = new List<Vector3>();
                var tris = new List<int>();

                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float x = Mathf.Lerp(0.05f, 0.44f, t);
                    float halfW = Mathf.Sin(Mathf.Pow(t, 0.65f) * Mathf.PI) * 0.095f + 0.015f;
                    float halfH = Mathf.Lerp(0.018f, 0.008f, t);
                    float pitch = Mathf.Lerp(0.32f, 0.14f, t);
                    float cp = Mathf.Cos(pitch);
                    float sp = Mathf.Sin(pitch);

                    // 4 diamond cross-section points around blade chord
                    Vector3[] pts =
                    {
                        new Vector3(x,  halfH * cp,            halfH * sp),
                        new Vector3(x, -halfW * sp,            halfW * cp),
                        new Vector3(x, -halfH * cp,           -halfH * sp),
                        new Vector3(x,  halfW * sp,           -halfW * cp),
                    };
                    verts.AddRange(pts);
                }

                for (int i = 0; i < steps; i++)
                {
                    int r0 = i * 4;
                    int r1 = (i + 1) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int kn = (k + 1) % 4;
                        tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r1 + kn);
                        tris.Add(r0 + k); tris.Add(r1 + kn); tris.Add(r0 + kn);
                    }
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Ornate flared scalloped Royal Crown ring with 6 graceful Gothic pointed spires (solid inner & outer shell).
        /// </summary>
        public static Mesh BuildScallopedCrown(string key, int spires = 6)
        {
            return GetOrBuild(key, () =>
            {
                const int segs = 48;
                const float innerThick = 0.06f;

                var verts = new List<Vector3>();
                var tris = new List<int>();

                // 4 rings: outer bottom, outer top (scalloped), inner top (scalloped), inner bottom
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    float cs = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);

                    float wave = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * spires * 0.5f)), 2.2f);
                    float topY = 0.24f + 0.28f * wave;
                    float botR = 0.36f;
                    float topR = 0.44f + 0.045f * wave;

                    verts.Add(new Vector3(cs * botR, 0.02f, sn * botR));                       // 0: outer bot
                    verts.Add(new Vector3(cs * topR, topY, sn * topR));                        // 1: outer top
                    verts.Add(new Vector3(cs * (topR - innerThick), topY, sn * (topR - innerThick))); // 2: inner top
                    verts.Add(new Vector3(cs * (botR - innerThick), 0.02f, sn * (botR - innerThick))); // 3: inner bot
                }

                for (int s = 0; s < segs; s++)
                {
                    int c0 = s * 4;
                    int c1 = (s + 1) * 4;

                    // Outer wall
                    tris.Add(c0 + 0); tris.Add(c0 + 1); tris.Add(c1 + 1);
                    tris.Add(c0 + 0); tris.Add(c1 + 1); tris.Add(c1 + 0);
                    // Top scalloped rim
                    tris.Add(c0 + 1); tris.Add(c0 + 2); tris.Add(c1 + 2);
                    tris.Add(c0 + 1); tris.Add(c1 + 2); tris.Add(c1 + 1);
                    // Inner wall
                    tris.Add(c0 + 2); tris.Add(c0 + 3); tris.Add(c1 + 3);
                    tris.Add(c0 + 2); tris.Add(c1 + 3); tris.Add(c1 + 2);
                    // Bottom rim
                    tris.Add(c0 + 3); tris.Add(c0 + 0); tris.Add(c1 + 0);
                    tris.Add(c0 + 3); tris.Add(c1 + 0); tris.Add(c1 + 3);
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Crisp faceted diamond/octahedron jewel mesh (for Royal Crown rubies/sapphires & Halo sparkles).
        /// </summary>
        public static Mesh BuildFacetedGem(string key)
        {
            return GetOrBuild(key, () =>
            {
                Vector3[] p =
                {
                    new Vector3(0f,  0.075f, 0f), // top
                    new Vector3(0f, -0.075f, 0f), // bot
                    new Vector3( 0.055f, 0f,  0f),
                    new Vector3(0f,      0f,  0.055f),
                    new Vector3(-0.055f, 0f,  0f),
                    new Vector3(0f,      0f, -0.055f),
                };

                // Flat-shaded split vertices so every gem facet gleams crisply!
                int[] raw =
                {
                    0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 2, 5,
                    1, 2, 3,  1, 3, 4,  1, 4, 5,  1, 5, 2
                };
                var verts = new Vector3[raw.Length];
                var tris = new int[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                {
                    verts[i] = p[raw[i]];
                    tris[i] = i;
                }

                Mesh m = new Mesh();
                m.vertices = verts;
                m.triangles = tris;
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Smooth high-resolution 3D torus ring (for Champion Halo & Top Hat brim/Crown rolled trim).
        /// </summary>
        public static Mesh BuildTorusMesh(string key, float majorRadius, float minorRadius, int majorSegs = 32, int minorSegs = 14)
        {
            return GetOrBuild(key, () =>
            {
                var verts = new List<Vector3>();
                var tris = new List<int>();
                int stride = minorSegs + 1;

                for (int i = 0; i <= majorSegs; i++)
                {
                    float u = (i / (float)majorSegs) * Mathf.PI * 2f;
                    float cu = Mathf.Cos(u);
                    float su = Mathf.Sin(u);

                    for (int j = 0; j <= minorSegs; j++)
                    {
                        float v = (j / (float)minorSegs) * Mathf.PI * 2f;
                        float r = majorRadius + minorRadius * Mathf.Cos(v);
                        verts.Add(new Vector3(cu * r, minorRadius * Mathf.Sin(v), su * r));
                    }
                }

                for (int i = 0; i < majorSegs; i++)
                {
                    for (int j = 0; j < minorSegs; j++)
                    {
                        int a = i * stride + j;
                        int b = (i + 1) * stride + j;
                        int c = (i + 1) * stride + j + 1;
                        int d = i * stride + j + 1;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Sculpted curved feather blade for Champion Halo's golden angel wings.
        /// </summary>
        public static Mesh BuildFeatherBlade(string key, float length, float width)
        {
            return GetOrBuild(key, () =>
            {
                const int steps = 6;
                var verts = new List<Vector3>();
                var tris = new List<int>();

                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float x = t * length;
                    float y = Mathf.Sin(t * Mathf.PI * 0.75f) * length * 0.24f;
                    float hw = Mathf.Sin(Mathf.Pow(t, 0.65f) * Mathf.PI) * width * 0.5f + 0.006f;
                    float hh = 0.012f * (1f - t * 0.5f);

                    verts.Add(new Vector3(x, y + hh, 0f));
                    verts.Add(new Vector3(x, y, hw));
                    verts.Add(new Vector3(x, y - hh, 0f));
                    verts.Add(new Vector3(x, y, -hw));
                }

                for (int i = 0; i < steps; i++)
                {
                    int r0 = i * 4;
                    int r1 = (i + 1) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int kn = (k + 1) % 4;
                        tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r1 + kn);
                        tris.Add(r0 + k); tris.Add(r1 + kn); tris.Add(r0 + kn);
                    }
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// F-245: Sculpted 3D Catalan Barretina crimson wool sack sweeping smoothly upward from the black folded band
        /// and drooping gracefully back-and-sideways with an authentic soft fabric fold and rounded wool tip (~860 tris).
        /// </summary>
        public static Mesh BuildBarretinaBody(string key)
        {
            return GetOrBuild(key, () =>
            {
                const int rings = 18;
                const int segs = 24;
                var verts = new List<Vector3>((rings + 1) * (segs + 1) + 2);
                var tris = new List<int>(rings * segs * 6 + segs * 3);

                // Smooth spine points from head base (y=0.11) up through soft arch and drooping floppy tail (-Z, +X)
                Vector3[] spine = new Vector3[rings + 1];
                float[] rxArr = new float[rings + 1];
                float[] rzArr = new float[rings + 1];

                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    // Rise cleanly to peak at t ~ 0.38, then droop gracefully sideways & back like a classic Catalan barretina!
                    float y = t < 0.40f
                        ? Mathf.Lerp(0.10f, 0.48f, Mathf.Sin((t / 0.40f) * Mathf.PI * 0.5f))
                        : Mathf.Lerp(0.48f, 0.16f, Mathf.Pow((t - 0.40f) / 0.60f, 1.30f));
                    float z = -0.02f - Mathf.Pow(t, 1.65f) * 0.58f;
                    float x = Mathf.Pow(t, 1.55f) * 0.38f;
                    spine[r] = new Vector3(x, y, z);

                    // Broad cozy wool body tapering softly into a flattened drooping pocket tip
                    float fullness = Mathf.Sin(Mathf.Clamp01(t * 0.92f + 0.08f) * Mathf.PI);
                    float baseScale = Mathf.Lerp(0.41f, 0.34f, t) * (0.42f + 0.68f * fullness);
                    if (r == rings) baseScale = 0.015f;
                    rxArr[r] = baseScale * Mathf.Lerp(1.00f, 1.18f, t);
                    rzArr[r] = baseScale * Mathf.Lerp(1.04f, 0.58f, t);
                }

                for (int r = 0; r <= rings; r++)
                {
                    Vector3 tang;
                    if (r == 0) tang = (spine[1] - spine[0]).normalized;
                    else if (r == rings) tang = (spine[rings] - spine[rings - 1]).normalized;
                    else tang = (spine[r + 1] - spine[r - 1]).normalized;

                    Vector3 right = Vector3.Cross(Vector3.up, tang);
                    if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                    right.Normalize();
                    Vector3 up = Vector3.Cross(tang, right).normalized;

                    float t = r / (float)rings;
                    for (int s = 0; s <= segs; s++)
                    {
                        float ang = (s / (float)segs) * Mathf.PI * 2f;
                        // Subtle wool fabric wrinkle near the mid-fold
                        float crease = 1f + 0.055f * Mathf.Sin(ang * 2f + t * 5f) * Mathf.Sin(t * Mathf.PI);
                        Vector3 offset = (right * (Mathf.Cos(ang) * rxArr[r]) + up * (Mathf.Sin(ang) * rzArr[r])) * crease;
                        verts.Add(spine[r] + offset);
                    }
                }

                int stride = segs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int a = r * stride + s;
                        int b = (r + 1) * stride + s;
                        int c = (r + 1) * stride + s + 1;
                        int d = r * stride + s + 1;
                        tris.Add(a); tris.Add(d); tris.Add(b);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                }

                // Close base cleanly
                int bottomCenter = verts.Count;
                verts.Add(spine[0]);
                for (int s = 0; s < segs; s++)
                {
                    tris.Add(bottomCenter);
                    tris.Add(s);
                    tris.Add(s + 1);
                }

                Mesh m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }
    }
}
