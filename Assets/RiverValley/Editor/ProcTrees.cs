using UnityEngine;

namespace RiverValley.EditorTools
{
    /// <summary>
    /// Card-based trees for photoreal rendering. Submesh 0 = bark (tiling UVs), submesh 1 = foliage cards
    /// (alpha-clipped, UVs into a scanned twig / leaf-cluster texture). Foliage normals are bent towards the
    /// crown's outer hull, the standard trick that makes card trees light like a volume instead of flat planes.
    /// </summary>
    public static class ProcTrees
    {
        class Rng
        {
            readonly System.Random r;
            public Rng(int s) { r = new System.Random(s); }
            public float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            public int I(int a, int b) => r.Next(a, b);
        }

        // Twig rectangles inside the Poly Haven fir_tree_01 twig atlas (UV space, stem at the bottom edge).
        static readonly Rect[] FirTwigs =
        {
            new Rect(0.31f, 0.17f, 0.35f, 0.43f),
            new Rect(0.64f, 0.17f, 0.34f, 0.38f),
            new Rect(0.65f, 0.63f, 0.33f, 0.33f),
        };

        const int Bark = 0, Leaves = 1;

        static void Card(MeshBuilder mb, Vector3 root, Vector3 along, Vector3 side, float width, Rect uv, Vector3 normalCenter, float bend)
        {
            Vector3 hs = side.normalized * (width * 0.5f);
            Vector3 face = Vector3.Cross(side, along).normalized;
            if (face.y < 0) face = -face;
            Vector3 p0 = root - hs, p1 = root + hs, p2 = root + along + hs, p3 = root + along - hs;
            Vector3 N(Vector3 p) => Vector3.Lerp(face, (p - normalCenter).normalized, bend).normalized;
            int i0 = mb.V(p0, N(p0), new Vector2(uv.xMin, uv.yMin));
            int i1 = mb.V(p1, N(p1), new Vector2(uv.xMax, uv.yMin));
            int i2 = mb.V(p2, N(p2), new Vector2(uv.xMax, uv.yMax));
            int i3 = mb.V(p3, N(p3), new Vector2(uv.xMin, uv.yMax));
            mb.Q(i0, i1, i2, i3, face, Leaves);
        }

        static void CenteredCard(MeshBuilder mb, Vector3 center, Vector3 normal, float size, float rot, Vector3 normalCenter, float bend)
        {
            Vector3 n = normal.normalized;
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(n, a);
            Vector3 side = Mathf.Cos(rot) * a + Mathf.Sin(rot) * b;
            Vector3 up = Vector3.Cross(n, side);
            Card(mb, center - up * size * 0.5f, up * size, side, size, new Rect(0, 0, 1, 1), normalCenter, bend);
        }

        /// <summary>Tapered trunk/branch with tiling bark UVs (u around, v along; tile in metres).</summary>
        static void BarkTube(MeshBuilder mb, Vector3 a, Vector3 b, float ra, float rb, int sides, float tile)
        {
            Vector3 ax = (b - a).normalized;
            Vector3 p1 = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 p2 = Vector3.Cross(ax, p1);
            float len = (b - a).magnitude;
            float uMax = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * ra / tile));
            var ia = new int[sides + 1]; var ib = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float ang = Mathf.PI * 2f * i / sides;
                Vector3 d = Mathf.Cos(ang) * p1 + Mathf.Sin(ang) * p2;
                float u = uMax * i / sides;
                ia[i] = mb.V(a + d * ra, d, new Vector2(u, a.y / tile));
                ib[i] = mb.V(b + d * rb, d, new Vector2(u, a.y / tile + len / tile));
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 mid = (mb.P(ia[i]) + mb.P(ia[i + 1])) * 0.5f - a;
                mb.Q(ia[i], ia[i + 1], ib[i + 1], ib[i], mid, Bark);
            }
        }

        /// <summary>Spruce / fir: whorls of drooping branches, each made of crossed twig cards.</summary>
        public static Mesh Spruce(int seed, float h, bool lod1)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            float trunkR = h * 0.018f;
            BarkTube(mb, new Vector3(0, -0.6f, 0), new Vector3(0, h * 0.97f, 0), trunkR * 1.3f, trunkR * 0.2f, lod1 ? 5 : 8, 1.4f);

            float crownBase = h * rng.F(0.06f, 0.16f);
            float maxR = h * rng.F(0.19f, 0.25f);
            int whorls = lod1 ? Mathf.Max(8, Mathf.RoundToInt(h / 0.9f)) : Mathf.RoundToInt(h / 0.32f);
            for (int w = 0; w < whorls; w++)
            {
                float t = w / (whorls - 1f);
                float y = Mathf.Lerp(crownBase, h * 0.96f, t) + rng.F(-0.1f, 0.1f);
                float L = maxR * Mathf.Pow(1f - t, 0.9f) * rng.F(0.85f, 1.1f) + 0.35f;
                if (lod1) L *= 1.15f;
                int nb = lod1 ? 6 : rng.I(6, 10);
                float off = rng.F(0, Mathf.PI * 2);
                var nc = new Vector3(0, y - L * 0.35f, 0);
                for (int k = 0; k < nb; k++)
                {
                    float ang = off + k * Mathf.PI * 2f / nb + rng.F(-0.25f, 0.25f);
                    var outDir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    float droop = Mathf.Lerp(-0.5f, 0.35f, t) + rng.F(-0.1f, 0.1f);
                    Vector3 along = (outDir + Vector3.up * droop).normalized * L;
                    Vector3 root = new Vector3(0, y, 0) + outDir * trunkR;
                    Vector3 side = Vector3.Cross(Vector3.up, outDir);
                    var uv = FirTwigs[rng.I(0, FirTwigs.Length)];
                    Card(mb, root, along, side, L * (lod1 ? 1.15f : 0.95f), uv, nc, 0.55f);
                    {
                        Vector3 side2 = Quaternion.AngleAxis(rng.F(55f, 80f), along.normalized) * side;
                        Card(mb, root + along * 0.05f, along * 0.9f, side2, L * 0.6f, FirTwigs[rng.I(0, FirTwigs.Length)], nc, 0.55f);
                    }
                }
            }
            // leader at the tip
            var tip = new Vector3(0, h * 0.93f, 0);
            Card(mb, tip, Vector3.up * h * 0.09f, Vector3.right, h * 0.07f, FirTwigs[1], tip, 0.3f);
            Card(mb, tip, Vector3.up * h * 0.09f, Vector3.forward, h * 0.07f, FirTwigs[1], tip, 0.3f);
            return mb.Build(lod1 ? "SpruceLOD1" : "Spruce");
        }

        /// <summary>Quaking aspen: slender pale trunk, a narrow upper crown of leaf-cluster cards.</summary>
        public static Mesh Aspen(int seed, float h, bool lod1)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            float trunkR = h * 0.013f;
            var lean = new Vector3(rng.F(-0.4f, 0.4f), 0, rng.F(-0.4f, 0.4f));
            int segs = lod1 ? 2 : 4;
            Vector3 prev = new Vector3(0, -0.4f, 0);
            for (int s = 1; s <= segs; s++)
            {
                float t = s / (float)segs;
                var p = new Vector3(lean.x * t * t + rng.F(-0.08f, 0.08f), h * 0.9f * t, lean.z * t * t + rng.F(-0.08f, 0.08f));
                BarkTube(mb, prev, p, Mathf.Lerp(trunkR * 1.25f, trunkR * 0.25f, (s - 1f) / segs), Mathf.Lerp(trunkR * 1.25f, trunkR * 0.25f, t), lod1 ? 5 : 8, 1.2f);
                prev = p;
            }

            float crownBottom = h * rng.F(0.38f, 0.5f), crownTop = h * 1.0f;
            var crownC = new Vector3(lean.x * 0.6f, (crownBottom + crownTop) * 0.5f, lean.z * 0.6f);
            float ry = (crownTop - crownBottom) * 0.5f, rx = h * rng.F(0.13f, 0.18f);

            if (!lod1)
            {
                for (int i = 0; i < 7; i++)
                {
                    float y = rng.F(crownBottom, crownTop * 0.85f);
                    float yt = y / h;
                    var a = new Vector3(lean.x * yt * yt, y, lean.z * yt * yt);
                    float ang = rng.F(0, Mathf.PI * 2);
                    var dir = new Vector3(Mathf.Cos(ang), rng.F(0.6f, 1.2f), Mathf.Sin(ang)).normalized;
                    BarkTube(mb, a, a + dir * rx * 1.1f, trunkR * 0.35f, trunkR * 0.08f, 5, 1.2f);
                }
            }

            int cards = lod1 ? 16 : 75;
            for (int i = 0; i < cards; i++)
            {
                Vector3 r;
                do r = new Vector3(rng.F(-1, 1), rng.F(-1, 1), rng.F(-1, 1)); while (r.sqrMagnitude > 1f);
                // bias towards the hull so the crown reads as a full silhouette
                r = r.normalized * Mathf.Pow(r.magnitude, 0.45f);
                var c = crownC + new Vector3(r.x * rx, r.y * ry, r.z * rx);
                var outward = (c - new Vector3(crownC.x, c.y, crownC.z)).normalized + new Vector3(rng.F(-0.6f, 0.6f), rng.F(-0.2f, 0.7f), rng.F(-0.6f, 0.6f));
                float size = rng.F(1.2f, 1.8f) * (lod1 ? 1.9f : 1f) * (h / 14f);
                CenteredCard(mb, c, outward, size, rng.F(0, Mathf.PI * 2), crownC - Vector3.up * ry * 0.3f, 0.7f);
            }
            return mb.Build(lod1 ? "AspenLOD1" : "Aspen");
        }
    }
}
