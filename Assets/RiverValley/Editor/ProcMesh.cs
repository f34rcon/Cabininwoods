using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiverValley.EditorTools
{
    /// <summary>Palette bands. Every procedural model maps its UVs into one shared gradient palette texture:
    /// v selects the material band, u selects the shade inside that band (dark -> light).</summary>
    public static class Pal
    {
        public const int Bands = 32;
        public const int Bark = 0, PineA = 1, Spruce = 2, PineYellow = 3, BirchBark = 4, Aspen = 5, Autumn = 6,
            Rock = 7, Log = 8, LogEnd = 9, Shingle = 10, Stone = 11, DockWood = 12, KayakHull = 13, DarkTrim = 14,
            DoorGreen = 15, Cream = 16, PaddleYellow = 17, Bush = 18, Metal = 19, Rope = 20;

        public static Vector2 UV(int band, float shade) =>
            new Vector2(Mathf.Lerp(0.01f, 0.99f, Mathf.Clamp01(shade)), (band + 0.5f) / Bands);
    }

    public static class Noise
    {
        public static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        public static float Noise3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x + 11.3f, p.y + 3.7f) + Mathf.PerlinNoise(p.y + 5.1f, p.z + 17.9f) +
             Mathf.PerlinNoise(p.z + 23.3f, p.x + 7.7f)) / 3f;

        public static float Fbm(float x, float z, float freq, int octaves, float ox, float oz)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + ox + i * 13.7f, z * freq + oz + i * 7.3f);
                norm += amp; amp *= 0.5f; freq *= 2.02f;
            }
            return sum / norm;
        }

        public static float Ridged(float x, float z, float freq)
        {
            float sum = 0, amp = 0.5f, weight = 1f;
            for (int i = 0; i < 6; i++)
            {
                float n = Mathf.PerlinNoise(x * freq + 31.7f + i * 5.3f, z * freq + 12.3f + i * 7.1f);
                n = 1f - Mathf.Abs(2f * n - 1f);
                n *= n; n *= weight;
                weight = Mathf.Clamp01(n * 1.6f);
                sum += n * amp; freq *= 2.03f; amp *= 0.5f;
            }
            return sum;
        }

        public static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }
    }

    public class MeshBuilder
    {
        readonly List<Vector3> pos = new List<Vector3>();
        readonly List<Vector3> nrm = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<List<int>> subs = new List<List<int>> { new List<int>() };

        /// <summary>Optional palette-band -> submesh routing (used to give each material band its own PBR material).</summary>
        public static System.Func<int, int> BandSub;
        static int Route(int band, int sub) => sub == 0 && BandSub != null ? BandSub(band) : sub;

        public int Count => pos.Count;
        public Vector3 P(int i) => pos[i];

        public int V(Vector3 p, Vector3 n, Vector2 uv)
        {
            pos.Add(p); nrm.Add(n.sqrMagnitude > 0 ? n.normalized : Vector3.up); uvs.Add(uv);
            return pos.Count - 1;
        }

        /// <summary>Adds a triangle, flipping the winding so it faces <paramref name="expect"/>.</summary>
        public void T(int a, int b, int c, Vector3 expect, int sub = 0)
        {
            Vector3 cr = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            if (Vector3.Dot(cr, expect) < 0) { int t = b; b = c; c = t; }
            while (subs.Count <= sub) subs.Add(new List<int>());
            subs[sub].Add(a); subs[sub].Add(b); subs[sub].Add(c);
        }

        public void Q(int a, int b, int c, int d, Vector3 expect, int sub = 0)
        {
            T(a, b, c, expect, sub); T(a, c, d, expect, sub);
        }

        public Mesh Build(string name, bool recalcNormals = false)
        {
            var m = new Mesh { name = name };
            if (pos.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(pos); m.SetNormals(nrm); m.SetUVs(0, uvs);
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            if (recalcNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        // ---------- primitives ----------

        public void Box(Vector3 center, Vector3 size, Quaternion rot, int band, float shade, int sub = 0, float topBoost = 0.08f)
        {
            sub = Route(band, sub);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                Vector3 n = axes[a] * sgn, u = axes[(a + 1) % 3], w = axes[(a + 2) % 3];
                float hn = size[a] * 0.5f, hu = size[(a + 1) % 3] * 0.5f, hw = size[(a + 2) % 3] * 0.5f;
                Vector3 fc = n * hn;
                Vector3 nw = rot * n;
                float s = shade + (nw.y > 0.5f ? topBoost : nw.y < -0.5f ? -0.15f : 0f);
                Vector2 uv = Pal.UV(band, s);
                int i0 = V(center + rot * (fc - u * hu - w * hw), nw, uv);
                int i1 = V(center + rot * (fc + u * hu - w * hw), nw, uv);
                int i2 = V(center + rot * (fc + u * hu + w * hw), nw, uv);
                int i3 = V(center + rot * (fc - u * hu + w * hw), nw, uv);
                Q(i0, i1, i2, i3, nw, sub);
            }
        }

        public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int sides, int band, float shade,
            bool caps = true, int capBand = -1, float capShade = 0.6f, int sub = 0)
        {
            int sideSub = Route(band, sub);
            Vector3 axis = b - a; float len = axis.magnitude;
            if (len < 1e-4f) return;
            Vector3 ax = axis / len;
            Vector3 refV = Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 p1 = Vector3.Cross(ax, refV).normalized, p2 = Vector3.Cross(ax, p1);
            int[] ia = new int[sides], ib = new int[sides];
            Vector3[] dirs = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = Mathf.PI * 2f * i / sides;
                Vector3 d = Mathf.Cos(ang) * p1 + Mathf.Sin(ang) * p2;
                dirs[i] = d;
                float s = shade * (0.8f + 0.2f * (d.y * 0.5f + 0.5f));
                ia[i] = V(a + d * ra, d, Pal.UV(band, s));
                ib[i] = V(b + d * rb, d, Pal.UV(band, s));
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Q(ia[i], ia[j], ib[j], ib[i], dirs[i] + dirs[j], sideSub);
            }
            if (!caps) return;
            int cb = capBand < 0 ? band : capBand;
            Cap(a, -ax, ra, p1, p2, sides, cb, capShade, sub);
            if (rb > 1e-4f) Cap(b, ax, rb, p1, p2, sides, cb, capShade, sub);
        }

        void Cap(Vector3 c, Vector3 n, float r, Vector3 p1, Vector3 p2, int sides, int band, float shade, int sub)
        {
            sub = Route(band, sub);
            int ci = V(c, n, Pal.UV(band, shade * 0.8f));
            int[] ring = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = Mathf.PI * 2f * i / sides;
                ring[i] = V(c + (Mathf.Cos(ang) * p1 + Mathf.Sin(ang) * p2) * r, n, Pal.UV(band, shade));
            }
            for (int i = 0; i < sides; i++) T(ci, ring[i], ring[(i + 1) % sides], n, sub);
        }

        /// <summary>Noise-displaced sphere blob. Normals blend between the blob and an outer "crown" centre
        /// to give foliage the soft, volumetric shading typical of stylized trees.</summary>
        public void Blob(Vector3 center, Vector3 radii, int subdiv, int band, System.Func<Vector3, Vector3, float> shadeFn,
            Vector3 crownCenter, float crownNormalBlend, float jitter, int seed, int sub = 0)
        {
            sub = Route(band, sub);
            Icosphere.Get(subdiv, out var verts, out var tris);
            int baseIdx = Count;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 d = verts[i];
                float n = Noise.Noise3(d * 2.3f + Vector3.one * (seed * 1.37f));
                Vector3 p = center + Vector3.Scale(d * (1f + jitter * (n - 0.5f) * 2f), radii);
                Vector3 nn = Vector3.Lerp(d, (p - crownCenter).normalized, crownNormalBlend);
                nn = (nn + Vector3.up * 0.25f).normalized;
                V(p, nn, Pal.UV(band, shadeFn(p, d)));
            }
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = baseIdx + tris[i], b = baseIdx + tris[i + 1], c = baseIdx + tris[i + 2];
                Vector3 cen = (pos[a] + pos[b] + pos[c]) / 3f;
                T(a, b, c, cen - center, sub);
            }
        }
    }

    public static class Icosphere
    {
        static readonly Dictionary<int, (List<Vector3>, List<int>)> cache = new Dictionary<int, (List<Vector3>, List<int>)>();

        public static void Get(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            if (!cache.TryGetValue(subdiv, out var c))
            {
                c = Make(subdiv);
                cache[subdiv] = c;
            }
            verts = c.Item1; tris = c.Item2;
        }

        static (List<Vector3>, List<int>) Make(int subdiv)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    mid[key] = v.Count - 1;
                    return v.Count - 1;
                }
                var nf = new List<int>(f.Count * 4);
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            return (v, f);
        }
    }
}
