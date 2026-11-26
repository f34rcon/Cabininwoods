using System.Collections.Generic;
using UnityEngine;

namespace RiverValley.EditorTools
{
    public static class ProcModels
    {
        class Rng
        {
            readonly System.Random r;
            public Rng(int seed) { r = new System.Random(seed); }
            public float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            public int I(int a, int bExclusive) => r.Next(a, bExclusive);
        }

        static Vector3 Random3(Rng rng)
        {
            Vector3 v;
            do v = new Vector3(rng.F(-1f, 1f), rng.F(-1f, 1f), rng.F(-1f, 1f)); while (v.sqrMagnitude > 1f);
            return v;
        }

        static Vector3 SphN(Vector3 p, Vector3 c) => ((p - c).normalized + Vector3.up * 0.35f).normalized;

        // ======================= TREES =======================

        /// <summary>Layered conifer with jagged, drooping branch skirts and soft spherical normals.</summary>
        public static Mesh Conifer(int seed, float h, int band, bool lod1)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            float trunkR = h * 0.022f;
            float crownBase = h * rng.F(0.12f, 0.22f);
            float maxR = h * rng.F(0.17f, 0.23f);
            var crownC = new Vector3(0, Mathf.Lerp(crownBase, h, 0.38f), 0);

            mb.Cylinder(new Vector3(0, -0.6f, 0), new Vector3(0, h * 0.7f, 0), trunkR * 1.35f, trunkR * 0.35f, lod1 ? 5 : 7, Pal.Bark, 0.55f, false);

            if (lod1)
            {
                const int sides = 7;
                int tip = mb.V(new Vector3(0, h, 0), Vector3.up, Pal.UV(band, 0.85f));
                int under = mb.V(new Vector3(0, crownBase + (h - crownBase) * 0.1f, 0), Vector3.down, Pal.UV(band, 0.15f));
                var ring = new int[sides];
                var ringU = new int[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2 * i / sides;
                    var p = new Vector3(Mathf.Cos(a) * maxR, crownBase, Mathf.Sin(a) * maxR);
                    ring[i] = mb.V(p, SphN(p, crownC), Pal.UV(band, 0.6f));
                    ringU[i] = mb.V(p, SphN(p, crownC), Pal.UV(band, 0.2f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Vector3 outDir = (mb.P(ring[i]) + mb.P(ring[j])) * 0.5f; outDir.y = 0;
                    mb.T(tip, ring[i], ring[j], outDir + Vector3.up * 0.3f);
                    mb.T(under, ringU[i], ringU[j], Vector3.down);
                }
                return mb.Build("ConiferLOD1");
            }

            int layers = rng.I(8, 12);
            float span = h * 0.9f - crownBase;
            for (int i = 0; i < layers; i++)
            {
                float t = i / (float)(layers - 1);
                float y = crownBase + span * Mathf.Pow(t, 0.95f);
                float layerH = span / layers * 1.9f;
                float rad = maxR * Mathf.Pow(1f - t * 0.88f, 1.1f) * rng.F(0.88f, 1.08f);
                float droop = rad * rng.F(0.35f, 0.52f);
                int pts = rng.I(9, 13);
                float rot = rng.F(0f, Mathf.PI * 2f);
                var top = new Vector3(rng.F(-0.05f, 0.05f) * rad, y + layerH * 0.55f, rng.F(-0.05f, 0.05f) * rad);
                int topI = mb.V(top, SphN(top, crownC), Pal.UV(band, 0.35f + 0.25f * t));
                var under = new Vector3(0, y - droop * 0.25f, 0);
                int underI = mb.V(under, SphN(under, crownC), Pal.UV(band, 0.08f));

                int n = pts * 2;
                var rimTop = new int[n];
                var rimBot = new int[n];
                for (int k = 0; k < n; k++)
                {
                    float ang = rot + k * Mathf.PI / pts;
                    bool tip = (k & 1) == 0;
                    float rr = rad * (tip ? rng.F(0.92f, 1.08f) : rng.F(0.55f, 0.7f));
                    float yy = y - (tip ? droop : droop * 0.55f) + rng.F(-0.08f, 0.08f) * droop;
                    var p = new Vector3(Mathf.Cos(ang) * rr, yy, Mathf.Sin(ang) * rr);
                    float shade = Mathf.Clamp01((tip ? rng.F(0.74f, 0.94f) : rng.F(0.5f, 0.64f)) + t * 0.06f);
                    rimTop[k] = mb.V(p, SphN(p, crownC), Pal.UV(band, shade));
                    rimBot[k] = mb.V(p, SphN(p, crownC), Pal.UV(band, shade * 0.35f));
                }
                for (int k = 0; k < n; k++)
                {
                    int k2 = (k + 1) % n;
                    mb.T(topI, rimTop[k], rimTop[k2], Vector3.up);
                    mb.T(underI, rimBot[k], rimBot[k2], Vector3.down);
                }
            }
            // spire
            mb.Cylinder(new Vector3(0, h * 0.86f, 0), new Vector3(0, h * 1.02f, 0), maxR * 0.1f, 0.01f, 5, band, 0.8f, false);
            return mb.Build("Conifer");
        }

        /// <summary>Aspen / birch style broadleaf: pale trunk with bark marks and a clumpy crown.</summary>
        public static Mesh Broadleaf(int seed, float h, int foliageBand, bool lod1)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            float trunkR = h * 0.02f;
            var lean = new Vector3(rng.F(-0.35f, 0.35f), 0, rng.F(-0.35f, 0.35f));
            var crownC = new Vector3(lean.x * 0.8f, h * 0.68f, lean.z * 0.8f);
            float rx = h * rng.F(0.17f, 0.22f), ry = h * rng.F(0.27f, 0.32f);

            // trunk in segments so the birch bark can carry dark marks
            int segs = lod1 ? 1 : 5;
            for (int s = 0; s < segs; s++)
            {
                float t0 = s / (float)segs, t1 = (s + 1) / (float)segs;
                var a = new Vector3(lean.x * t0, -0.5f + (h * 0.78f + 0.5f) * t0, lean.z * t0);
                var b = new Vector3(lean.x * t1, -0.5f + (h * 0.78f + 0.5f) * t1, lean.z * t1);
                float shade = rng.F(0f, 1f) < 0.3f ? rng.F(0.05f, 0.2f) : rng.F(0.6f, 0.95f);
                mb.Cylinder(a, b, Mathf.Lerp(trunkR * 1.2f, trunkR * 0.4f, t0), Mathf.Lerp(trunkR * 1.2f, trunkR * 0.4f, t1),
                    lod1 ? 4 : 7, Pal.BirchBark, shade, false);
            }

            if (!lod1)
            {
                for (int i = 0; i < 3; i++)
                {
                    float y = h * rng.F(0.45f, 0.62f);
                    float ang = rng.F(0, Mathf.PI * 2);
                    var a = new Vector3(lean.x * y / h, y, lean.z * y / h);
                    var dir = new Vector3(Mathf.Cos(ang), rng.F(0.8f, 1.3f), Mathf.Sin(ang)).normalized;
                    mb.Cylinder(a, a + dir * h * 0.22f, trunkR * 0.45f, trunkR * 0.15f, 5, Pal.BirchBark, 0.7f, false);
                }
            }

            int blobs = lod1 ? 3 : rng.I(14, 20);
            int seedBase = seed * 13;
            for (int i = 0; i < blobs; i++)
            {
                Vector3 off = lod1 ? new Vector3(0, (i - 1) * ry * 0.45f, 0)
                    : Vector3.Scale(Random3(rng), new Vector3(rx * 0.75f, ry * 0.75f, rx * 0.75f));
                float r = lod1 ? rx * 0.95f : h * rng.F(0.075f, 0.115f);
                var c = crownC + off;
                float bottom = crownC.y - ry, top = crownC.y + ry;
                float jitterShade = rng.F(-0.06f, 0.06f);
                mb.Blob(c, new Vector3(r, r * (lod1 ? 1.1f : 0.95f), r), lod1 ? 0 : 1, foliageBand,
                    (p, d) => Mathf.Clamp01(0.3f + 0.45f * Mathf.InverseLerp(bottom, top, p.y) + 0.2f * (d.y * 0.5f + 0.5f) + jitterShade),
                    crownC, 0.75f, lod1 ? 0.1f : 0.3f, seedBase + i);
            }
            return mb.Build(lod1 ? "BroadleafLOD1" : "Broadleaf");
        }

        public static Mesh Bush(int seed, bool lod1)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            var crownC = new Vector3(0, 0.5f, 0);
            int blobs = lod1 ? 1 : rng.I(3, 6);
            for (int i = 0; i < blobs; i++)
            {
                var c = lod1 ? new Vector3(0, 0.45f, 0) : new Vector3(rng.F(-0.6f, 0.6f), rng.F(0.35f, 0.7f), rng.F(-0.6f, 0.6f));
                float r = lod1 ? 0.95f : rng.F(0.5f, 0.85f);
                float js = rng.F(-0.05f, 0.05f);
                mb.Blob(c, new Vector3(r, r * 0.8f, r), lod1 ? 0 : 1, Pal.Bush,
                    (p, d) => Mathf.Clamp01(0.3f + 0.5f * Mathf.InverseLerp(-0.1f, 1.4f, p.y) + js), crownC, 0.5f, 0.25f, seed * 7 + i);
            }
            return mb.Build(lod1 ? "BushLOD1" : "Bush");
        }

        // ======================= ROCKS =======================

        public static Mesh Rock(int seed, int subdiv = 3)
        {
            var rng = new Rng(seed);
            Icosphere.Get(subdiv, out var verts, out var tris);
            var scale = new Vector3(rng.F(0.9f, 1.4f), rng.F(0.5f, 0.85f), rng.F(0.8f, 1.2f));
            var off = new Vector3(rng.F(0, 50), rng.F(0, 50), rng.F(0, 50));
            var p = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 d = verts[i];
                float n = Noise.Noise3(d * 1.4f + off) * 0.55f + Noise.Noise3(d * 3.8f + off * 1.7f) * 0.3f + Noise.Noise3(d * 9f + off) * 0.15f;
                Vector3 q = d * (0.65f + 0.7f * n);
                // flatten facets a little for a chiselled look
                q = Vector3.Lerp(q, new Vector3(Mathf.Round(q.x * 4f) / 4f, Mathf.Round(q.y * 4f) / 4f, Mathf.Round(q.z * 4f) / 4f), 0.25f);
                q = Vector3.Scale(q, scale);
                if (q.y < -0.3f) q.y = -0.3f + (q.y + 0.3f) * 0.25f;
                p[i] = q;
            }
            var m = new Mesh { name = "Rock" };
            m.vertices = p;
            var tri = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 cr = Vector3.Cross(p[tris[i + 1]] - p[tris[i]], p[tris[i + 2]] - p[tris[i]]);
                Vector3 cen = (p[tris[i]] + p[tris[i + 1]] + p[tris[i + 2]]) / 3f;
                bool flip = Vector3.Dot(cr, cen) < 0;
                tri[i] = tris[i]; tri[i + 1] = flip ? tris[i + 2] : tris[i + 1]; tri[i + 2] = flip ? tris[i + 1] : tris[i + 2];
            }
            m.triangles = tri;
            m.RecalculateNormals();
            var nrm = m.normals;
            var uv = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                float j = Noise.Noise3(p[i] * 2.5f + off);
                float shade = 0.22f + 0.5f * (nrm[i].y * 0.5f + 0.5f) + 0.25f * (j - 0.5f);
                if (nrm[i].y > 0.55f && j > 0.45f) shade = 0.97f; // moss on top
                uv[i] = Pal.UV(Pal.Rock, Mathf.Min(shade, nrm[i].y > 0.55f && j > 0.45f ? 1f : 0.8f));
            }
            m.uv = uv;
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        // ======================= CABIN =======================

        struct Opening
        {
            public int wall; public float c, hw, y0, y1; public bool door;
            public Opening(int wall, float c, float hw, float y0, float y1, bool door = false)
            { this.wall = wall; this.c = c; this.hw = hw; this.y0 = y0; this.y1 = y1; this.door = door; }
        }

        /// <summary>Log cabin in local space: ground at y=0, front porch facing -z. Submesh 0 = palette, 1 = glass.</summary>
        public static Mesh Cabin()
        {
            var mb = new MeshBuilder();
            var rng = new Rng(4242);
            const float W = RiverLayout.CabinW, D = RiverLayout.CabinD, F = 0.65f, r = 0.17f, s = 0.30f, ext = 0.4f;
            const int rows = 10;
            float wallTop = F + r + (rows - 1) * s + r;
            float pitch = 35f * Mathf.Deg2Rad, tanP = Mathf.Tan(pitch);
            float ridgeY = wallTop + (W / 2 + r + 0.05f) * tanP;
            const float porch = RiverLayout.CabinPorch;
            float zFront = -D / 2 - porch;

            var openings = new List<Opening>
            {
                new Opening(0, 0f, 0.5f, F, F + 2.05f, true),
                new Opening(0, 1.95f, 0.55f, F + 0.95f, F + 2.0f),
                new Opening(0, -1.95f, 0.55f, F + 0.95f, F + 2.0f),
                new Opening(1, 0f, 0.45f, F + 1.1f, F + 1.95f),
                new Opening(2, 0.3f, 0.6f, F + 0.95f, F + 2.0f),
                new Opening(3, -0.6f, 0.6f, F + 0.95f, F + 2.0f),
            };

            Vector3 WallPt(int wall, float t, float y)
            {
                switch (wall)
                {
                    case 0: return new Vector3(t, y, -D / 2);
                    case 1: return new Vector3(t, y, D / 2);
                    case 2: return new Vector3(-W / 2, y, t);
                    default: return new Vector3(W / 2, y, t);
                }
            }
            Vector3 WallOut(int wall) => wall == 0 ? Vector3.back : wall == 1 ? Vector3.forward : wall == 2 ? Vector3.left : Vector3.right;
            Quaternion WallRot(int wall) => wall < 2 ? Quaternion.identity : Quaternion.Euler(0, 90, 0);

            void Log(Vector3 a, Vector3 b, float rad)
            {
                float rr = rad * rng.F(0.93f, 1.05f);
                mb.Cylinder(a, b, rr, rr * rng.F(0.96f, 1f), 10, Pal.Log, rng.F(0.5f, 0.85f), true, Pal.LogEnd, rng.F(0.45f, 0.8f));
            }

            // stone piers + floor
            for (int xi = -1; xi <= 1; xi++)
            for (int zi = -1; zi <= 1; zi++)
                mb.Box(new Vector3(xi * W / 2, (F - 0.9f) / 2f, zi * D / 2), new Vector3(0.5f, F + 0.8f, 0.5f), Quaternion.Euler(0, rng.F(-8, 8), 0), Pal.Stone, rng.F(0.4f, 0.8f));
            mb.Box(new Vector3(0, F - 0.1f, 0), new Vector3(W + 0.2f, 0.2f, D + 0.2f), Quaternion.identity, Pal.Log, 0.4f);

            // interior shell so openings never show the sky through the building
            mb.Box(new Vector3(0, (F + wallTop) / 2f, 0), new Vector3(W - 0.3f, wallTop - F, D - 0.3f), Quaternion.identity, Pal.DarkTrim, 0.25f);

            // walls
            for (int wall = 0; wall < 4; wall++)
            {
                float L = wall < 2 ? W : D;
                float yOff = wall < 2 ? 0f : s * 0.5f;
                for (int k = 0; k < rows; k++)
                {
                    float y = F + r + k * s + yOff;
                    var cuts = new List<Vector2>();
                    foreach (var o in openings)
                        if (o.wall == wall && y + r * 0.5f > o.y0 && y - r * 0.5f < o.y1)
                            cuts.Add(new Vector2(o.c - o.hw, o.c + o.hw));
                    cuts.Sort((p, q) => p.x.CompareTo(q.x));
                    float start = -L / 2 - ext;
                    foreach (var cut in cuts)
                    {
                        if (cut.x - start > 0.1f) Log(WallPt(wall, start, y), WallPt(wall, cut.x, y), r);
                        start = cut.y;
                    }
                    float end = L / 2 + ext;
                    if (end - start > 0.1f) Log(WallPt(wall, start, y), WallPt(wall, end, y), r);
                }
            }

            // gable logs (front and back), shortening up to the ridge
            for (int wall = 0; wall < 2; wall++)
            for (int j = 0; ; j++)
            {
                float y = wallTop + r + j * s;
                float half = (ridgeY - y - r) / tanP;
                if (half < 0.25f) break;
                Log(WallPt(wall, -half, y), WallPt(wall, half, y), r * 0.95f);
            }

            // openings: frames, glass, door
            foreach (var o in openings)
            {
                var outN = WallOut(o.wall);
                var rot = WallRot(o.wall);
                Vector3 C(float t, float y, float outward) => WallPt(o.wall, t, y) + outN * outward;
                float hgt = o.y1 - o.y0;
                int frameBand = o.door ? Pal.Log : Pal.Cream;
                float fShade = o.door ? 0.35f : 0.75f;
                mb.Box(C(o.c - o.hw - 0.05f, o.y0 + hgt / 2, 0), new Vector3(0.12f, hgt, 2 * r + 0.1f), rot, frameBand, fShade);
                mb.Box(C(o.c + o.hw + 0.05f, o.y0 + hgt / 2, 0), new Vector3(0.12f, hgt, 2 * r + 0.1f), rot, frameBand, fShade);
                mb.Box(C(o.c, o.y1 + 0.06f, 0.02f), new Vector3(o.hw * 2 + 0.34f, 0.14f, 2 * r + 0.14f), rot, frameBand, fShade);
                if (o.door)
                {
                    mb.Box(C(o.c, o.y0 + hgt / 2, 0.02f), new Vector3(o.hw * 2 - 0.02f, hgt - 0.02f, 0.08f), rot, Pal.DoorGreen, 0.55f);
                    for (int bt = 0; bt < 3; bt++)
                        mb.Box(C(o.c, o.y0 + 0.3f + bt * 0.72f, 0.07f), new Vector3(o.hw * 2 - 0.12f, 0.12f, 0.04f), rot, Pal.DoorGreen, 0.7f);
                    mb.Box(C(o.c + o.hw * 0.65f, o.y0 + 1.0f, 0.1f), new Vector3(0.05f, 0.16f, 0.05f), rot, Pal.Metal, 0.6f);
                }
                else
                {
                    mb.Box(C(o.c, o.y0 - 0.05f, 0.08f), new Vector3(o.hw * 2 + 0.3f, 0.08f, 2 * r + 0.25f), rot, Pal.Cream, 0.7f);
                    mb.Box(C(o.c, o.y0 + hgt / 2, 0f), new Vector3(o.hw * 2, hgt, 0.03f), rot, Pal.DarkTrim, 0.1f, 1);
                    mb.Box(C(o.c, o.y0 + hgt / 2, 0.04f), new Vector3(0.05f, hgt, 0.05f), rot, Pal.Cream, 0.8f);
                    mb.Box(C(o.c, o.y0 + hgt / 2, 0.04f), new Vector3(o.hw * 2, 0.05f, 0.05f), rot, Pal.Cream, 0.8f);
                }
            }

            // roof (extends over the porch)
            float zMin = zFront - 0.3f, zMax = D / 2 + 0.6f, Lz = zMax - zMin, zMid = (zMin + zMax) / 2;
            float eaveX = W / 2 + 0.75f, Ls = eaveX / Mathf.Cos(pitch);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var down = new Vector3(sgn * Mathf.Cos(pitch), -Mathf.Sin(pitch), 0);
                var nrm = new Vector3(sgn * Mathf.Sin(pitch), Mathf.Cos(pitch), 0);
                var ridge = new Vector3(0, ridgeY, zMid);
                var rot = Quaternion.Euler(0, 0, -sgn * 35f);
                mb.Box(ridge + down * (Ls / 2) + nrm * 0.09f, new Vector3(Ls, 0.18f, Lz), rot, Pal.Log, 0.3f, 0, 0f);
                int row = 0;
                for (float p = 0.18f; p < Ls; p += 0.32f, row++)
                {
                    float z = zMin - 0.04f;
                    while (z < zMax + 0.04f)
                    {
                        float segW = Mathf.Min(rng.F(0.6f, 1.4f), zMax + 0.04f - z);
                        if (segW < 0.15f) break;
                        var c = ridge + down * p + nrm * (0.205f + (row & 1) * 0.012f);
                        c.z = z + segW / 2;
                        mb.Box(c, new Vector3(0.40f, 0.05f, segW - 0.025f), rot, Pal.Shingle, rng.F(0.35f, 0.8f), 0, 0.04f);
                        z += segW;
                    }
                }
            }
            mb.Box(new Vector3(0, ridgeY + 0.27f, zMid), new Vector3(0.42f, 0.1f, Lz + 0.1f), Quaternion.identity, Pal.Shingle, 0.25f);

            // porch deck, beam, posts, railings, steps
            for (float z = -D / 2 - 0.1f; z > zFront; z -= 0.2f)
                mb.Box(new Vector3(0, F - 0.03f, z), new Vector3(W + 0.2f, 0.06f, 0.18f), Quaternion.Euler(0, rng.F(-0.4f, 0.4f), 0), Pal.Log, rng.F(0.45f, 0.8f));
            mb.Box(new Vector3(0, F - 0.25f, zFront + 0.1f), new Vector3(W + 0.2f, 0.3f, 0.2f), Quaternion.identity, Pal.Log, 0.35f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float x = sgn * (W / 2 - 0.05f);
                float roofUnder = ridgeY - Mathf.Abs(x) * tanP;
                mb.Cylinder(new Vector3(x, F, zFront + 0.15f), new Vector3(x, roofUnder, zFront + 0.15f), 0.11f, 0.1f, 8, Pal.Log, 0.65f, true, Pal.LogEnd);
                mb.Box(new Vector3(x, (F - 0.9f) / 2f, zFront + 0.15f), new Vector3(0.45f, F + 0.8f, 0.45f), Quaternion.identity, Pal.Stone, rng.F(0.4f, 0.8f));
                // front rail (gap for steps) and side rail
                float x0 = sgn * 0.9f, x1 = sgn * (W / 2 - 0.05f);
                mb.Cylinder(new Vector3(x0, F + 0.95f, zFront + 0.15f), new Vector3(x1, F + 0.95f, zFront + 0.15f), 0.055f, 0.055f, 6, Pal.Log, 0.7f);
                mb.Cylinder(new Vector3(x0, F, zFront + 0.15f), new Vector3(x0, F + 1.0f, zFront + 0.15f), 0.07f, 0.07f, 6, Pal.Log, 0.6f);
                mb.Cylinder(new Vector3(x1, F + 0.95f, zFront + 0.15f), new Vector3(x1, F + 0.95f, -D / 2), 0.055f, 0.055f, 6, Pal.Log, 0.7f);
                for (int b = 1; b < 4; b++)
                {
                    float bx = Mathf.Lerp(x0, x1, b / 4f);
                    mb.Cylinder(new Vector3(bx, F, zFront + 0.15f), new Vector3(bx, F + 0.95f, zFront + 0.15f), 0.035f, 0.035f, 5, Pal.Log, 0.55f, false);
                }
            }
            for (int k = 0; k < 2; k++)
            {
                float top = F - (k + 1) * (F / 3f);
                mb.Box(new Vector3(0, (top - 0.3f) / 2f, zFront - 0.17f - 0.3f * k), new Vector3(1.6f, top + 0.3f, 0.32f), Quaternion.identity, Pal.Log, rng.F(0.45f, 0.7f));
            }

            // stone chimney on the east wall
            {
                float x0 = W / 2 + 0.5f, z0 = 1.6f, topY = ridgeY + 0.9f;
                int course = 0;
                for (float y = -0.3f; y < topY; y += 0.28f, course++)
                {
                    float w = y < wallTop ? 1.05f : 0.75f;
                    float shift = (course & 1) * 0.12f;
                    for (int st = -1; st <= 1; st += 2)
                        mb.Box(new Vector3(x0 + rng.F(-0.03f, 0.03f), y + 0.14f, z0 + st * (w / 4) + shift * st * 0.2f),
                            new Vector3(w * rng.F(0.95f, 1.04f), 0.26f, w / 2 - 0.02f), Quaternion.Euler(0, rng.F(-2, 2), 0), Pal.Stone, rng.F(0.35f, 0.85f));
                }
                mb.Box(new Vector3(x0, topY + 0.06f, z0), new Vector3(0.9f, 0.12f, 0.9f), Quaternion.identity, Pal.Stone, 0.3f);
                mb.Box(new Vector3(x0, topY + 0.13f, z0), new Vector3(0.4f, 0.04f, 0.4f), Quaternion.identity, Pal.DarkTrim, 0.02f);
            }

            // firewood stack along the west wall, chopping block
            {
                float x = -W / 2 - 0.55f;
                for (int layer = 0; layer < 5; layer++)
                {
                    float y = 0.08f + layer * 0.145f;
                    for (float z = -2.6f + (layer & 1) * 0.075f; z < 1.4f - layer * 0.12f; z += 0.15f)
                    {
                        float rr = rng.F(0.06f, 0.08f);
                        mb.Cylinder(new Vector3(x - 0.25f + rng.F(-0.03f, 0.03f), y, z), new Vector3(x + 0.25f + rng.F(-0.03f, 0.03f), y, z), rr, rr, 7,
                            Pal.Bark, rng.F(0.4f, 0.9f), true, Pal.LogEnd, rng.F(0.5f, 0.9f));
                    }
                }
                mb.Cylinder(new Vector3(-W / 2 - 1.7f, -0.1f, -3.4f), new Vector3(-W / 2 - 1.7f, 0.48f, -3.4f), 0.3f, 0.28f, 10, Pal.Bark, 0.55f, true, Pal.LogEnd, 0.75f);
            }

            // porch bench
            mb.Box(new Vector3(1.8f, F + 0.45f, -D / 2 - 0.4f), new Vector3(1.6f, 0.07f, 0.4f), Quaternion.identity, Pal.Log, 0.7f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                mb.Box(new Vector3(1.8f + sgn * 0.65f, F + 0.21f, -D / 2 - 0.4f), new Vector3(0.08f, 0.42f, 0.36f), Quaternion.identity, Pal.Log, 0.5f);

            return mb.Build("LogCabin");
        }

        // ======================= DOCK / KAYAK =======================

        /// <summary>Dock in local space: deck top at y=0, starts at z=0 on the bank and runs along +z over the water.</summary>
        public static Mesh Dock()
        {
            var mb = new MeshBuilder();
            var rng = new Rng(77);
            const float L = RiverLayout.DockLength, Wd = 2.2f;
            for (int sgn = -1; sgn <= 1; sgn += 2)
                mb.Box(new Vector3(sgn * 0.85f, -0.17f, L / 2), new Vector3(0.14f, 0.22f, L), Quaternion.identity, Pal.DockWood, 0.3f);
            for (float z = 0.12f; z < L; z += 0.245f)
                mb.Box(new Vector3(rng.F(-0.03f, 0.03f), -0.035f, z), new Vector3(Wd * rng.F(0.97f, 1.02f), 0.07f, 0.21f),
                    Quaternion.Euler(0, rng.F(-1.2f, 1.2f), rng.F(-0.5f, 0.5f)), Pal.DockWood, rng.F(0.4f, 0.85f));
            float[] postZ = { 0.3f, 4.4f, 8.6f, L - 0.2f };
            foreach (float z in postZ)
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float x = sgn * (Wd / 2 + 0.08f);
                float top = z > L - 1f ? 0.5f : 0.12f;
                mb.Cylinder(new Vector3(x, -4.6f, z), new Vector3(x, top, z), 0.14f, 0.12f, 8, Pal.DockWood, rng.F(0.3f, 0.5f), true, Pal.LogEnd, 0.5f);
            }
            for (int i = 0; i < 3; i++) // cross bracing under the deck
            {
                float z0 = postZ[i], z1 = postZ[i + 1];
                mb.Cylinder(new Vector3(-Wd / 2 - 0.08f, -0.35f, z0), new Vector3(Wd / 2 + 0.08f, -1.2f, (z0 + z1) / 2), 0.06f, 0.06f, 6, Pal.DockWood, 0.3f);
            }
            mb.Box(new Vector3(Wd / 2 - 0.18f, 0.04f, L - 1.6f), new Vector3(0.07f, 0.07f, 0.32f), Quaternion.identity, Pal.Metal, 0.5f);
            mb.Box(new Vector3(-Wd / 2 + 0.18f, 0.04f, L - 1.6f), new Vector3(0.07f, 0.07f, 0.32f), Quaternion.identity, Pal.Metal, 0.5f);
            return mb.Build("Dock");
        }

        static float KayakDeckY(float t)
        {
            float s = Mathf.Sin(Mathf.PI * t);
            float g = 0.06f + 0.07f * Mathf.Pow(Mathf.Abs(2 * t - 1), 3);
            return g + 0.07f * s;
        }

        /// <summary>Sea-kayak in local space: length along z, waterline at y=0.</summary>
        public static Mesh Kayak()
        {
            var mb = new MeshBuilder();
            const float L = 3.9f; const int segs = 32, ring = 16;
            var rings = new int[segs + 1, ring];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * L;
                float s = Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)); // sin(PI) is slightly negative in float; Pow of that is NaN
                float hw = 0.33f * Mathf.Pow(s, 0.6f);
                float hullD = 0.17f * Mathf.Pow(s, 0.5f);
                float g = 0.06f + 0.07f * Mathf.Pow(Mathf.Abs(2 * t - 1), 3);
                for (int j = 0; j < ring; j++)
                {
                    float a = Mathf.PI * 2 * j / ring;
                    float cx = Mathf.Cos(a), sy = Mathf.Sin(a);
                    float y = sy >= 0 ? g + 0.07f * s * sy : g + (-hullD - g) * Mathf.Pow(-sy, 0.85f);
                    var p = new Vector3(hw * cx, y, z);
                    float shade = sy >= 0 ? 0.88f : 0.5f + 0.2f * (1 + sy);
                    rings[i, j] = mb.V(p, new Vector3(cx, sy, 0), Pal.UV(Pal.KayakHull, shade));
                }
            }
            for (int i = 0; i < segs; i++)
            for (int j = 0; j < ring; j++)
            {
                int j2 = (j + 1) % ring;
                float a = Mathf.PI * 2 * (j + 0.5f) / ring;
                mb.Q(rings[i, j], rings[i, j2], rings[i + 1, j2], rings[i + 1, j], new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0));
            }

            // cockpit coaming + dark opening
            float cz = -0.15f, crx = 0.24f, crz = 0.40f;
            float cy = KayakDeckY((cz / L) + 0.5f) + 0.015f;
            const int cn = 18;
            var rim = new Vector3[cn];
            for (int k = 0; k < cn; k++)
            {
                float a = Mathf.PI * 2 * k / cn;
                rim[k] = new Vector3(Mathf.Cos(a) * crx, cy, cz + Mathf.Sin(a) * crz);
            }
            for (int k = 0; k < cn; k++)
                mb.Cylinder(rim[k], rim[(k + 1) % cn], 0.028f, 0.028f, 6, Pal.DarkTrim, 0.5f, false);
            int ctr = mb.V(new Vector3(0, cy - 0.01f, cz), Vector3.up, Pal.UV(Pal.DarkTrim, 0.02f));
            var ri = new int[cn];
            for (int k = 0; k < cn; k++) ri[k] = mb.V(rim[k] + Vector3.down * 0.01f, Vector3.up, Pal.UV(Pal.DarkTrim, 0.04f));
            for (int k = 0; k < cn; k++) mb.T(ctr, ri[k], ri[(k + 1) % cn], Vector3.up, MeshBuilder.BandSub != null ? MeshBuilder.BandSub(Pal.DarkTrim) : 0);
            // seat back
            mb.Box(new Vector3(0, cy + 0.08f, cz + crz * 0.75f), new Vector3(0.36f, 0.18f, 0.04f), Quaternion.Euler(-12, 0, 0), Pal.DarkTrim, 0.3f);
            // deck bungees
            for (int k = 0; k < 2; k++)
            {
                float z = 0.55f + k * 0.35f;
                float yy = KayakDeckY(z / L + 0.5f) + 0.01f;
                mb.Cylinder(new Vector3(-0.2f, yy - 0.02f, z), new Vector3(0.2f, yy - 0.02f, z + 0.15f), 0.008f, 0.008f, 4, Pal.DarkTrim, 0.4f, false);
                mb.Cylinder(new Vector3(0.2f, yy - 0.02f, z), new Vector3(-0.2f, yy - 0.02f, z + 0.15f), 0.008f, 0.008f, 4, Pal.DarkTrim, 0.4f, false);
            }
            return mb.Build("Kayak");
        }

        public static Mesh Paddle()
        {
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, 0, -1.1f), new Vector3(0, 0, 1.1f), 0.016f, 0.016f, 8, Pal.DarkTrim, 0.6f);
            mb.Box(new Vector3(0, 0, 1.12f), new Vector3(0.17f, 0.012f, 0.46f), Quaternion.identity, Pal.PaddleYellow, 0.8f);
            mb.Box(new Vector3(0, 0, -1.12f), new Vector3(0.17f, 0.012f, 0.46f), Quaternion.Euler(0, 0, 60f), Pal.PaddleYellow, 0.8f);
            return mb.Build("Paddle");
        }

        public static Mesh Rope(Vector3 a, Vector3 b, float sag)
        {
            var mb = new MeshBuilder();
            const int n = 8;
            Vector3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                var p = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1 - t);
                mb.Cylinder(prev, p, 0.012f, 0.012f, 5, Pal.Rope, 0.7f, false);
                prev = p;
            }
            return mb.Build("Rope");
        }

        // ======================= CAMPFIRE =======================

        public static Mesh Campfire()
        {
            var mb = new MeshBuilder();
            var rng = new Rng(31);
            // ash bed
            int c = mb.V(new Vector3(0, 0.03f, 0), Vector3.up, Pal.UV(Pal.DarkTrim, 0.15f));
            const int n = 14;
            var ring = new int[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2 * i / n;
                ring[i] = mb.V(new Vector3(Mathf.Cos(a) * 0.75f, 0.0f, Mathf.Sin(a) * 0.75f), Vector3.up, Pal.UV(Pal.DarkTrim, 0.3f));
            }
            for (int i = 0; i < n; i++) mb.T(c, ring[i], ring[(i + 1) % n], Vector3.up);
            // stone ring
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 2 * i / 10 + rng.F(-0.1f, 0.1f);
                var p = new Vector3(Mathf.Cos(a) * 0.85f, 0.08f, Mathf.Sin(a) * 0.85f);
                float r = rng.F(0.14f, 0.2f);
                float js = rng.F(-0.08f, 0.08f);
                mb.Blob(p, new Vector3(r, r * 0.75f, r), 1, Pal.Stone, (pp, d) => Mathf.Clamp01(0.45f + 0.35f * d.y + js), p, 0f, 0.2f, i + 5);
            }
            // charred logs in a teepee
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 2 * i / 4 + 0.4f;
                var foot = new Vector3(Mathf.Cos(a) * 0.5f, 0.04f, Mathf.Sin(a) * 0.5f);
                mb.Cylinder(foot, new Vector3(0, 0.55f, 0), 0.05f, 0.04f, 6, Pal.Bark, 0.12f, true, Pal.DarkTrim, 0.1f);
            }
            // log benches
            for (int sgn = -1; sgn <= 1; sgn += 2)
                mb.Cylinder(new Vector3(-1.1f, 0.22f, sgn * 2.3f), new Vector3(1.1f, 0.22f, sgn * 2.3f + 0.2f), 0.24f, 0.22f, 10, Pal.Bark, 0.6f, true, Pal.LogEnd, 0.7f);
            mb.Cylinder(new Vector3(2.3f, -0.05f, 0.2f), new Vector3(2.3f, 0.42f, 0.2f), 0.26f, 0.25f, 10, Pal.Bark, 0.55f, true, Pal.LogEnd, 0.75f);
            return mb.Build("Campfire");
        }
    }
}
