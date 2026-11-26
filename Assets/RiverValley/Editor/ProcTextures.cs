using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RiverValley.EditorTools
{
    /// <summary>Generates tileable, painterly textures (albedo + normal) so the scene needs no external art.</summary>
    public static class ProcTextures
    {
        // ---------- tileable noise ----------
        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        static float VNoise(float x, float y, int px, int py, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            int x0 = Mod(xi, px), x1 = Mod(xi + 1, px), y0 = Mod(yi, py), y1 = Mod(yi + 1, py);
            float a = Noise.Hash01(x0, y0, seed), b = Noise.Hash01(x1, y0, seed);
            float c = Noise.Hash01(x0, y1, seed), d = Noise.Hash01(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        /// <summary>Tileable fBm over u,v in [0,1).</summary>
        public static float Fbm(float u, float v, int px, int py, int oct, int seed, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < oct; i++)
            {
                sum += amp * VNoise(u * px, v * py, px, py, seed + i * 31);
                norm += amp; amp *= gain; px *= 2; py *= 2;
            }
            return sum / norm;
        }

        public static void Worley(float u, float v, int period, int seed, out float f1, out float f2, out float cell)
        {
            float x = u * period, y = v * period;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            f1 = f2 = 9f; cell = 0f;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = xi + dx, cy = yi + dy, wx = Mod(cx, period), wy = Mod(cy, period);
                float px = cx + Noise.Hash01(wx, wy, seed), py = cy + Noise.Hash01(wx, wy, seed + 7);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < f1) { f2 = f1; f1 = d; cell = Noise.Hash01(wx, wy, seed + 13); }
                else if (d < f2) f2 = d;
            }
        }

        static Color Lerp3(Color a, Color b, Color c, float t) =>
            t < 0.5f ? Color.Lerp(a, b, t * 2f) : Color.Lerp(b, c, (t - 0.5f) * 2f);

        // ---------- file helpers ----------
        static string Abs(string assetPath) => Path.Combine(Directory.GetCurrentDirectory(), assetPath);

        static void WritePng(string assetPath, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Abs(assetPath)));
            File.WriteAllBytes(Abs(assetPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        public static Texture2D Import(string path, bool normal = false, bool linear = false, bool alpha = false,
            bool mips = true, TextureWrapMode wrap = TextureWrapMode.Repeat, bool uncompressed = false, int maxSize = 2048, bool keepAlpha = false)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !linear && !normal;
            ti.alphaIsTransparency = alpha;
            ti.alphaSource = alpha || keepAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.mipmapEnabled = mips;
            ti.wrapMode = wrap;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color[] NormalsFromHeight(float[] h, int size, float strength)
        {
            var o = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[y * size + Mod(x - 1, size)], r = h[y * size + Mod(x + 1, size)];
                float d = h[Mod(y - 1, size) * size + x], u = h[Mod(y + 1, size) * size + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                o[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            return o;
        }

        /// <summary>Generates albedo + normal for a terrain layer. fn(u,v) returns colour (alpha = smoothness) and height.</summary>
        public static (Texture2D albedo, Texture2D normal) TerrainSet(string dir, string name, int size, float normalStrength,
            Func<float, float, (Color, float)> fn)
        {
            var col = new Color[size * size];
            var hgt = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var (c, h) = fn(x / (float)size, y / (float)size);
                col[y * size + x] = c; hgt[y * size + x] = h;
            }
            string ap = $"{dir}/{name}_Albedo.png", np = $"{dir}/{name}_Normal.png";
            WritePng(ap, size, size, col);
            WritePng(np, size, size, NormalsFromHeight(hgt, size, normalStrength));
            return (Import(ap, keepAlpha: true), Import(np, normal: true));
        }

        // ---------- terrain layer recipes (u,v tileable in [0,1)) ----------

        public static (Color, float) Grass(float u, float v)
        {
            float n1 = Fbm(u, v, 4, 4, 5, 11), n2 = Fbm(u, v, 8, 8, 3, 12), fine = Fbm(u, v, 64, 64, 2, 13);
            float streak = Fbm(u, v, 32, 96, 2, 14);
            Color a = new Color(0.17f, 0.22f, 0.09f), b = new Color(0.27f, 0.33f, 0.13f), dry = new Color(0.42f, 0.40f, 0.22f);
            Color c = Color.Lerp(a, b, 0.3f + 0.4f * n1);
            c = Color.Lerp(c, dry, Noise.Smooth(0.6f, 0.78f, n2) * 0.35f);
            c *= 0.85f + 0.25f * (fine * 0.6f + streak * 0.4f);
            c.a = 0.05f;
            return (c, fine * 0.6f + streak * 0.4f);
        }

        public static (Color, float) ForestFloor(float u, float v)
        {
            float n1 = Fbm(u, v, 4, 4, 5, 21), moss = Fbm(u, v, 6, 6, 4, 22), needles = Fbm(u, v, 48, 160, 2, 23);
            float needles2 = Fbm(u, v, 160, 48, 2, 24);
            Color a = new Color(0.13f, 0.10f, 0.06f), b = new Color(0.27f, 0.20f, 0.11f), m = new Color(0.17f, 0.24f, 0.08f);
            Color c = Color.Lerp(a, b, n1);
            c = Color.Lerp(c, m, Noise.Smooth(0.52f, 0.68f, moss));
            float nd = Mathf.Max(needles, needles2);
            c = Color.Lerp(c, new Color(0.38f, 0.26f, 0.13f), Noise.Smooth(0.68f, 0.8f, nd) * 0.6f);
            c.a = 0.05f;
            return (c, n1 * 0.5f + nd * 0.5f);
        }

        public static (Color, float) Rock(float u, float v)
        {
            float warp = Fbm(u, v, 4, 4, 3, 31);
            float strata = Fbm(u, Mathf.Repeat(v + warp * 0.15f, 1f), 2, 12, 4, 32);
            float n = Fbm(u, v, 6, 6, 5, 33);
            Worley(u, v, 6, 34, out float f1, out float f2, out float cell);
            float crack = (1f - Noise.Smooth(0.0f, 0.025f, f2 - f1)) * Noise.Smooth(0.45f, 0.6f, Fbm(u, v, 8, 8, 2, 35));
            float streak = Fbm(u, v, 24, 3, 3, 36);
            Color a = new Color(0.25f, 0.26f, 0.27f), b = new Color(0.46f, 0.46f, 0.45f), cool = new Color(0.34f, 0.37f, 0.40f);
            Color c = Color.Lerp(a, b, n);
            c = Color.Lerp(c, cool, cell * 0.25f);
            c *= 0.8f + 0.25f * strata + 0.12f * streak;
            c *= 1f - crack * 0.35f;
            c.a = 0.15f;
            return (c, n * 0.5f + strata * 0.3f + (1 - crack) * 0.4f);
        }

        public static (Color, float) Gravel(float u, float v)
        {
            Worley(u, v, 14, 41, out float f1, out float f2, out float cell);
            Worley(u, v, 29, 42, out float g1, out float g2, out float cell2);
            float edge = Noise.Smooth(0.02f, 0.22f, f2 - f1);
            float edge2 = Noise.Smooth(0.02f, 0.2f, g2 - g1);
            Color sand = new Color(0.30f, 0.27f, 0.21f);
            Color stone = Lerp3(new Color(0.26f, 0.25f, 0.24f), new Color(0.50f, 0.47f, 0.42f), new Color(0.58f, 0.50f, 0.38f), cell);
            Color stone2 = Lerp3(new Color(0.32f, 0.31f, 0.30f), new Color(0.45f, 0.44f, 0.41f), new Color(0.52f, 0.46f, 0.37f), cell2);
            Color c = Color.Lerp(sand, stone2, edge2 * 0.8f);
            c = Color.Lerp(c, stone, edge);
            c *= 0.9f + 0.2f * Fbm(u, v, 32, 32, 2, 43);
            c.a = 0.25f;
            return (c, Mathf.Max(edge, edge2 * 0.6f));
        }

        public static (Color, float) Dirt(float u, float v)
        {
            float n1 = Fbm(u, v, 4, 4, 5, 51), n2 = Fbm(u, v, 24, 24, 3, 52);
            Worley(u, v, 24, 53, out float f1, out float f2, out float cell);
            float peb = Noise.Smooth(0.05f, 0.15f, f2 - f1) * (cell > 0.88f ? 0.6f : 0f);
            Color a = new Color(0.25f, 0.19f, 0.12f), b = new Color(0.40f, 0.31f, 0.20f);
            Color c = Color.Lerp(a, b, n1) * (0.85f + 0.3f * n2);
            c = Color.Lerp(c, new Color(0.48f, 0.45f, 0.40f), peb * 0.8f);
            c.a = 0.08f;
            return (c, n2 * 0.5f + peb * 0.5f);
        }

        public static (Color, float) Snow(float u, float v)
        {
            float n1 = Fbm(u, v, 4, 4, 5, 61), n2 = Fbm(u, v, 16, 16, 3, 62);
            float warp = Fbm(u, v, 3, 3, 2, 63);
            float ripples = Fbm(u, Mathf.Repeat(v + warp * 0.3f, 1f), 3, 40, 3, 64);   // wind-sastrugi streaks
            float sparkle = Noise.Hash01((int)(u * 512), (int)(v * 512), 65) > 0.985f ? 1f : 0f;
            float hgt = n1 * 0.55f + ripples * 0.3f + n2 * 0.15f;
            Color hollow = new Color(0.66f, 0.73f, 0.84f), crest = new Color(0.93f, 0.95f, 0.97f);
            Color c = Color.Lerp(hollow, crest, Noise.Smooth(0.3f, 0.75f, hgt));
            c += new Color(0.05f, 0.05f, 0.05f) * sparkle;
            c.a = 0.3f;
            return (c, hgt);
        }

        // ---------- other textures ----------

        static readonly (int band, Color c0, Color c1, Color c2, float mid)[] PaletteStops =
        {
            (Pal.Bark, new Color(0.10f,0.07f,0.05f), new Color(0.26f,0.18f,0.12f), new Color(0.38f,0.28f,0.19f), 0.6f),
            (Pal.PineA, new Color(0.045f,0.085f,0.05f), new Color(0.13f,0.23f,0.11f), new Color(0.27f,0.36f,0.16f), 0.6f),
            (Pal.Spruce, new Color(0.04f,0.08f,0.07f), new Color(0.12f,0.22f,0.17f), new Color(0.25f,0.35f,0.28f), 0.6f),
            (Pal.PineYellow, new Color(0.05f,0.08f,0.035f), new Color(0.17f,0.26f,0.10f), new Color(0.34f,0.40f,0.16f), 0.6f),
            (Pal.BirchBark, new Color(0.06f,0.055f,0.05f), new Color(0.62f,0.61f,0.57f), new Color(0.86f,0.85f,0.81f), 0.35f),
            (Pal.Aspen, new Color(0.08f,0.13f,0.04f), new Color(0.22f,0.31f,0.10f), new Color(0.42f,0.48f,0.19f), 0.6f),
            (Pal.Autumn, new Color(0.18f,0.08f,0.03f), new Color(0.52f,0.28f,0.08f), new Color(0.76f,0.52f,0.20f), 0.6f),
            (Pal.Rock, new Color(0.14f,0.14f,0.14f), new Color(0.50f,0.49f,0.46f), new Color(0.26f,0.33f,0.12f), 0.82f),
            (Pal.Log, new Color(0.18f,0.10f,0.05f), new Color(0.45f,0.29f,0.16f), new Color(0.62f,0.45f,0.27f), 0.6f),
            (Pal.LogEnd, new Color(0.35f,0.24f,0.14f), new Color(0.66f,0.51f,0.33f), new Color(0.80f,0.67f,0.47f), 0.6f),
            (Pal.Shingle, new Color(0.07f,0.06f,0.055f), new Color(0.20f,0.15f,0.12f), new Color(0.32f,0.25f,0.19f), 0.6f),
            (Pal.Stone, new Color(0.18f,0.17f,0.16f), new Color(0.45f,0.43f,0.40f), new Color(0.62f,0.60f,0.56f), 0.6f),
            (Pal.DockWood, new Color(0.17f,0.15f,0.13f), new Color(0.42f,0.38f,0.33f), new Color(0.60f,0.56f,0.50f), 0.6f),
            (Pal.KayakHull, new Color(0.40f,0.06f,0.02f), new Color(0.85f,0.28f,0.05f), new Color(0.98f,0.45f,0.12f), 0.6f),
            (Pal.DarkTrim, new Color(0.015f,0.015f,0.018f), new Color(0.08f,0.08f,0.09f), new Color(0.20f,0.20f,0.22f), 0.6f),
            (Pal.DoorGreen, new Color(0.05f,0.11f,0.08f), new Color(0.14f,0.28f,0.20f), new Color(0.24f,0.40f,0.30f), 0.6f),
            (Pal.Cream, new Color(0.45f,0.42f,0.36f), new Color(0.80f,0.77f,0.69f), new Color(0.92f,0.90f,0.84f), 0.6f),
            (Pal.PaddleYellow, new Color(0.45f,0.32f,0.03f), new Color(0.88f,0.68f,0.12f), new Color(0.98f,0.84f,0.30f), 0.6f),
            (Pal.Bush, new Color(0.04f,0.08f,0.03f), new Color(0.15f,0.26f,0.08f), new Color(0.30f,0.40f,0.13f), 0.6f),
            (Pal.Metal, new Color(0.05f,0.05f,0.05f), new Color(0.18f,0.18f,0.18f), new Color(0.35f,0.35f,0.35f), 0.6f),
            (Pal.Rope, new Color(0.30f,0.24f,0.15f), new Color(0.60f,0.50f,0.35f), new Color(0.75f,0.66f,0.50f), 0.6f),
        };

        public static Texture2D Palette(string path)
        {
            const int W = 256, rowsPerBand = 8, H = Pal.Bands * rowsPerBand;
            var px = new Color[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = Color.magenta;
            foreach (var s in PaletteStops)
            for (int x = 0; x < W; x++)
            {
                float t = x / (W - 1f);
                Color c = t < s.mid ? Color.Lerp(s.c0, s.c1, t / s.mid) : Color.Lerp(s.c1, s.c2, (t - s.mid) / (1f - s.mid));
                for (int r = 0; r < rowsPerBand; r++) px[(s.band * rowsPerBand + r) * W + x] = c;
            }
            WritePng(path, W, H, px);
            return Import(path, mips: false, wrap: TextureWrapMode.Clamp, uncompressed: true);
        }

        public static Texture2D WaterNormal(string path)
        {
            const int S = 512;
            var h = new float[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float a = Fbm(u, v, 6, 6, 4, 71, 0.55f);
                float b = Fbm(u, v, 3, 9, 3, 72);
                h[y * S + x] = a * 0.7f + b * 0.3f;
            }
            WritePng(path, S, S, NormalsFromHeight(h, S, 18f));
            return Import(path, normal: true);
        }

        public static Texture2D FoamNoise(string path)
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                Worley(u, v, 8, 81, out float f1, out _, out _);
                float n = Fbm(u, v, 8, 8, 3, 82);
                float val = Mathf.Clamp01(f1 * 0.8f + n * 0.45f);
                px[y * S + x] = new Color(val, val, val, 1);
            }
            WritePng(path, S, S, px);
            return Import(path, linear: true);
        }

        /// <summary>Grass tuft card: bright, slightly desaturated blades so the terrain's healthy/dry tint does the colouring.</summary>
        public static Texture2D GrassCard(string path)
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.45f, 0.55f, 0.3f, 0f);
            var rng = new System.Random(5);
            for (int b = 0; b < 70; b++)
            {
                float x0 = Mathf.Lerp(0.08f, 0.92f, (float)rng.NextDouble()) * S;
                float hgt = Mathf.Lerp(0.45f, 0.98f, (float)rng.NextDouble()) * S;
                float bw = Mathf.Lerp(2.5f, 5f, (float)rng.NextDouble());
                float bend = Mathf.Lerp(-40f, 40f, (float)rng.NextDouble());
                float shade = Mathf.Lerp(0.75f, 1.1f, (float)rng.NextDouble());
                for (int y = 0; y < (int)hgt; y++)
                {
                    float t = y / hgt;
                    float cx = x0 + bend * t * t;
                    float w = bw * Mathf.Pow(1f - t, 0.7f) + 0.4f;
                    for (int x = Mathf.FloorToInt(cx - w - 1); x <= Mathf.CeilToInt(cx + w + 1); x++)
                    {
                        if (x < 0 || x >= S) continue;
                        float cov = Mathf.Clamp01(w - Mathf.Abs(x - cx) + 0.5f);
                        if (cov <= 0) continue;
                        Color c = Color.Lerp(new Color(0.26f, 0.31f, 0.17f), new Color(0.66f, 0.70f, 0.50f), Mathf.Pow(t, 0.8f)) * shade;
                        int i = y * S + x;
                        Color prev = px[i];
                        c.a = Mathf.Max(prev.a, cov);
                        px[i] = cov >= prev.a ? c : prev;
                    }
                }
            }
            WritePng(path, S, S, px);
            return Import(path, alpha: true, wrap: TextureWrapMode.Clamp);
        }

        public static Texture2D FlowerCard(string path)
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.4f, 0.5f, 0.3f, 0f);
            var rng = new System.Random(9);
            Color[] petals = { new Color(0.95f, 0.93f, 0.85f), new Color(0.98f, 0.80f, 0.22f), new Color(0.62f, 0.45f, 0.85f), new Color(0.95f, 0.95f, 0.95f) };
            for (int f = 0; f < 9; f++)
            {
                float x0 = Mathf.Lerp(0.15f, 0.85f, (float)rng.NextDouble()) * S;
                float hgt = Mathf.Lerp(0.45f, 0.85f, (float)rng.NextDouble()) * S;
                float bend = Mathf.Lerp(-15f, 15f, (float)rng.NextDouble());
                Color pc = petals[rng.Next(petals.Length)];
                float topX = x0 + bend;
                for (int y = 0; y < (int)hgt; y++)
                {
                    float t = y / hgt; float cx = x0 + bend * t * t;
                    for (int x = (int)cx - 1; x <= (int)cx + 1; x++)
                        if (x >= 0 && x < S) px[y * S + x] = new Color(0.25f, 0.40f, 0.15f, 1f);
                }
                float r = Mathf.Lerp(7f, 12f, (float)rng.NextDouble());
                for (int y = (int)(hgt - r); y <= (int)(hgt + r); y++)
                for (int x = (int)(topX - r); x <= (int)(topX + r); x++)
                {
                    if (x < 0 || x >= S || y < 0 || y >= S) continue;
                    float dx = x - topX, dy = y - hgt; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float petal = r * (0.65f + 0.35f * Mathf.Abs(Mathf.Cos(ang * 2.5f)));
                    if (d > petal) continue;
                    Color c = d < r * 0.28f ? new Color(0.85f, 0.65f, 0.1f) : pc * (0.85f + 0.15f * (1 - d / petal));
                    c.a = 1; px[y * S + x] = c;
                }
            }
            WritePng(path, S, S, px);
            return Import(path, alpha: true, wrap: TextureWrapMode.Clamp);
        }
    }
}
