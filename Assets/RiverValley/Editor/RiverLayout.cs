using UnityEngine;

namespace RiverValley.EditorTools
{
    /// <summary>World layout: a 2 km square valley with a meandering river running south-north (+z)
    /// through the middle. The cabin site sits on the east (+x) bank at the centre of the map.</summary>
    public static class RiverLayout
    {
        public const float Size = 2000f;
        public const float MaxHeight = 1000f;

        /// <summary>Set by the builder from the generated heights (absolute metres).</summary>
        public static float TreeLine = 280f, SnowLine = 420f;
        public const float Water = 30f;
        public const float SiteZ = 1000f;

        public const float CabinW = 6.4f, CabinD = 8.2f, CabinPorch = 2.3f;
        public const float CabinPadH = Water + 1.9f;
        public const float DockPadH = Water + 0.72f;
        public const float DockDeckY = Water + 0.9f;
        public const float DockLength = 13f;

        public static readonly Vector3 SiteRiver, SiteTangent, SiteNormal;
        public static readonly float SiteHalfWidth;
        public static readonly Vector3 CabinPos, DockRoot, PathStart, CampfirePos;
        public static readonly float CampfirePadH;

        static RiverLayout()
        {
            SiteTangent = Tangent(SiteZ);
            SiteNormal = Normal(SiteZ);
            SiteHalfWidth = HalfWidth(SiteZ);
            SiteRiver = new Vector3(RiverX(SiteZ), Water, SiteZ);

            Vector3 c = SiteRiver + SiteNormal * (SiteHalfWidth + 24f);
            CabinPos = new Vector3(c.x, CabinPadH, c.z);

            Vector3 d = SiteRiver + SiteNormal * (SiteHalfWidth + 3.5f);
            DockRoot = new Vector3(d.x, DockDeckY, d.z);

            Vector3 ps = CabinPos - SiteNormal * (CabinD * 0.5f + CabinPorch + 1.0f);
            PathStart = new Vector3(ps.x, CabinPadH, ps.z);

            Vector3 cf = SiteRiver + SiteNormal * (SiteHalfWidth + 12.5f) - SiteTangent * 9f;
            CampfirePadH = BaseHeight(cf.x, cf.z);
            CampfirePos = new Vector3(cf.x, CampfirePadH, cf.z);
        }

        // ---------- river curve ----------
        public static float RiverX(float z) =>
            1000f + 85f * Mathf.Sin(z * 0.0055f + 0.4f) + 28f * Mathf.Sin(z * 0.0137f + 1.7f) + 8f * Mathf.Sin(z * 0.031f);

        public static float RiverDX(float z) =>
            85f * 0.0055f * Mathf.Cos(z * 0.0055f + 0.4f) + 28f * 0.0137f * Mathf.Cos(z * 0.0137f + 1.7f) + 8f * 0.031f * Mathf.Cos(z * 0.031f);

        public static float HalfWidth(float z) => 15f + 3.5f * Mathf.Sin(z * 0.009f + 2f);

        public static Vector3 Tangent(float z) => new Vector3(RiverDX(z), 0f, 1f).normalized;

        /// <summary>Perpendicular to the river pointing to the east (+x) bank.</summary>
        public static Vector3 Normal(float z) { var t = Tangent(z); return new Vector3(t.z, 0f, -t.x); }

        /// <summary>Approximate signed distance from the river centreline, positive on the east bank.</summary>
        public static float SignedDist(float x, float z)
        {
            float s = RiverDX(z);
            return (x - RiverX(z)) / Mathf.Sqrt(1f + s * s);
        }

        /// <summary>Distance beyond the water's edge (negative inside the channel).</summary>
        public static float BankDist(float x, float z) => Mathf.Abs(SignedDist(x, z)) - HalfWidth(z);

        // ---------- heights ----------
        public static float BaseHeight(float x, float z)
        {
            float hw = HalfWidth(z);
            float d = Mathf.Abs(SignedDist(x, z));
            float b = d - hw;
            if (b < 0f)
            {
                float t = d / hw;
                // shallow mountain river: ~1-1.5 m deep, flat-ish bed with lumpy cobbles and bars
                float depth = 2.0f + 0.5f * (Noise.Fbm(x, z, 1f / 45f, 2, 3.1f, 8.7f) - 0.5f);
                float lumps = (Noise.Ridged(x * 1.3f, z * 1.3f, 1f / 18f) - 0.35f) * 0.35f;
                return Water - 0.15f - depth * (1f - Mathf.Pow(t, 6f)) + lumps * (1f - t);
            }

            float floor = Water - 0.15f + 1.15f * Noise.Smooth(0f, 4f, b) + 0.05f * b
                          + 2.4f * (Noise.Fbm(x, z, 1f / 90f, 3, 5.3f, 9.1f) - 0.5f) * Noise.Smooth(0f, 25f, b);

            float startN = Noise.Fbm(x, z, 1f / 260f, 2, 77.1f, 13.4f);
            float v = Noise.Smooth(25f + 70f * (startN - 0.5f), 340f, b);
            // close off both ends of the valley so the river leaves through a gorge instead of off the map edge
            float ends = Mathf.Max(Noise.Smooth(1500f, 1900f, z), Noise.Smooth(500f, 100f, z));
            v = Mathf.Max(v, ends * Noise.Smooth(0f, 40f, b));
            return floor + Mathf.Pow(v, 1.3f) * Mountain(x, z, b);
        }

        /// <summary>Mountain range: domain-warped ridged multifractal (sharp crests, branching spurs) scaled by
        /// large "massif" variation so some summits tower over others. Erosion is applied afterwards by the builder.</summary>
        public static float Mountain(float x, float z, float b)
        {
            float wx = x + 280f * (Noise.Fbm(x, z, 1f / 650f, 3, 11.1f, 7.7f) - 0.5f);
            float wz = z + 280f * (Noise.Fbm(x, z, 1f / 650f, 3, 41.3f, 23.9f) - 0.5f);
            float ridged = Noise.Ridged(wx, wz, 1f / 560f);
            float spurs = Noise.Ridged(wx * 1.7f + 300f, wz * 1.7f - 120f, 1f / 560f);
            float hills = Noise.Fbm(wx, wz, 1f / 220f, 4, 3.3f, 3.9f);
            float massif = 0.5f + 0.85f * Noise.Smooth(0.25f, 0.75f, Noise.Fbm(x, z, 1f / 1100f, 2, 91f, 17f));
            float edge = Mathf.Clamp01(b / 750f);
            float amp = (330f + 430f * edge) * massif;
            float shape = Mathf.Pow(ridged, 1.35f) * 0.8f + spurs * 0.12f + hills * 0.08f;
            return shape * amp;
        }

        public static float Height(float x, float z) => ApplyPads(BaseHeight(x, z), x, z);

        /// <summary>Flattens the cabin clearing, dock landing and campfire area.</summary>
        public static float ApplyPads(float h, float x, float z)
        {
            var p = new Vector2(x, z);

            float dc = Vector2.Distance(p, new Vector2(CabinPos.x, CabinPos.z));
            h = Mathf.Lerp(h, CabinPadH, 1f - Noise.Smooth(15f, 30f, dc));

            float sd = SignedDist(x, z) - HalfWidth(z);
            float dd = Vector2.Distance(p, new Vector2(DockRoot.x, DockRoot.z));
            float w = (1f - Noise.Smooth(3.5f, 9f, dd)) * Noise.Smooth(-0.5f, 1.5f, sd);
            h = Mathf.Lerp(h, DockPadH, w);

            Vector3 de = DockEnd;
            float dPool = Vector2.Distance(p, new Vector2(de.x, de.z));
            float pool = (1f - Noise.Smooth(6f, 13f, dPool)) * (1f - Noise.Smooth(-2.5f, -0.5f, sd));
            h = Mathf.Min(h, Mathf.Lerp(h, Water - 1.3f, pool));

            float df = Vector2.Distance(p, new Vector2(CampfirePos.x, CampfirePos.z));
            h = Mathf.Lerp(h, CampfirePadH, (1f - Noise.Smooth(3f, 7f, df)) * 0.85f);
            return h;
        }

        // ---------- helpers ----------
        public static float DistToSegmentXZ(float x, float z, Vector3 a, Vector3 b)
        {
            var p = new Vector2(x, z); var A = new Vector2(a.x, a.z); var B = new Vector2(b.x, b.z);
            var ab = B - A;
            float t = Mathf.Clamp01(Vector2.Dot(p - A, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, A + ab * t);
        }

        public static Vector3 DockEnd => DockRoot - SiteNormal * DockLength;

        /// <summary>0..1 forest density used for both tree scattering and the forest-floor splat.</summary>
        public static float ForestDensity(float x, float z, float h, float slopeDeg)
        {
            float b = BankDist(x, z);
            float n = Mathf.PerlinNoise(x * 0.004f + 50f, z * 0.004f + 20f) * 0.65f + Mathf.PerlinNoise(x * 0.015f + 3f, z * 0.015f + 9f) * 0.35f;
            float dens = Noise.Smooth(0.33f, 0.55f, n);
            dens = Mathf.Max(dens, 0.9f * Noise.Smooth(7f, 12f, b) * (1f - Noise.Smooth(45f, 70f, b)));
            dens *= 1f - Noise.Smooth(TreeLine - 60f, TreeLine + 10f, h);
            dens *= 1f - Noise.Smooth(38f, 47f, slopeDeg);
            dens *= Noise.Smooth(6f, 9f, b);

            var p = new Vector2(x, z);
            dens *= Noise.Smooth(17f, 27f, Vector2.Distance(p, new Vector2(CabinPos.x, CabinPos.z)));
            dens *= Noise.Smooth(3f, 6f, DistToSegmentXZ(x, z, PathStart, DockRoot));
            dens *= Noise.Smooth(6f, 10f, Vector2.Distance(p, new Vector2(DockRoot.x, DockRoot.z)));
            dens *= Noise.Smooth(5f, 9f, Vector2.Distance(p, new Vector2(CampfirePos.x, CampfirePos.z)));
            return dens;
        }
    }
}
