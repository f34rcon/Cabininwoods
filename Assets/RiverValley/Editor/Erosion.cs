using System.Threading.Tasks;
using UnityEngine;

namespace RiverValley.EditorTools
{
    /// <summary>
    /// Heightmap erosion. Hydraulic: particle "raindrops" that carve gullies and drop sediment where they slow.
    /// Thermal: material on slopes steeper than the talus angle slides down, forming scree aprons.
    /// Heights are passed in a normalised unit (metres / scale) so the parameters stay resolution independent.
    /// </summary>
    public static class Erosion
    {
        public struct Settings
        {
            public int droplets, maxLifetime, radius, seed;
            public float inertia, capacity, minCapacity, erodeSpeed, depositSpeed, evaporate, gravity;

            public static Settings Default => new Settings
            {
                droplets = 1_000_000, maxLifetime = 45, radius = 3, seed = 7,
                inertia = 0.06f, capacity = 4f, minCapacity = 0.01f, erodeSpeed = 0.3f,
                depositSpeed = 0.25f, evaporate = 0.015f, gravity = 4f
            };
        }

        static float HeightGrad(float[] h, int n, float px, float py, out float gx, out float gy)
        {
            int x = (int)px, y = (int)py;
            float u = px - x, v = py - y;
            int i = y * n + x;
            float nw = h[i], ne = h[i + 1], sw = h[i + n], se = h[i + n + 1];
            gx = (ne - nw) * (1 - v) + (se - sw) * v;
            gy = (sw - nw) * (1 - u) + (se - ne) * u;
            return nw * (1 - u) * (1 - v) + ne * u * (1 - v) + sw * (1 - u) * v + se * u * v;
        }

        /// <summary>Runs hydraulic erosion in place. <paramref name="deposit"/> accumulates deposited sediment (same units).</summary>
        public static void Hydraulic(float[] h, int n, float[] deposit, Settings s)
        {
            // brush of weighted offsets
            int r = s.radius;
            var bx = new System.Collections.Generic.List<int>();
            var by = new System.Collections.Generic.List<int>();
            var bw = new System.Collections.Generic.List<float>();
            float wsum = 0;
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > r) continue;
                float w = 1f - d / r;
                bx.Add(dx); by.Add(dy); bw.Add(w); wsum += w;
            }
            int bc = bx.Count;
            var BX = bx.ToArray(); var BY = by.ToArray(); var BW = bw.ToArray();
            for (int i = 0; i < bc; i++) BW[i] /= wsum;

            // Droplets run in parallel; occasional overlapping writes are harmless for terrain.
            Parallel.For(0, s.droplets, new ParallelOptions { MaxDegreeOfParallelism = System.Environment.ProcessorCount }, d =>
            {
                float px = Noise.Hash01(d, 1, s.seed) * (n - 2) + 0.5f;
                float py = Noise.Hash01(d, 2, s.seed) * (n - 2) + 0.5f;
                float dirX = 0, dirY = 0, speed = 1, water = 1, sediment = 0;
                for (int life = 0; life < s.maxLifetime; life++)
                {
                    int nx = (int)px, ny = (int)py;
                    float cx = px - nx, cy = py - ny;
                    float height = HeightGrad(h, n, px, py, out float gx, out float gy);

                    dirX = dirX * s.inertia - gx * (1 - s.inertia);
                    dirY = dirY * s.inertia - gy * (1 - s.inertia);
                    float len = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                    if (len < 1e-7f) break;
                    dirX /= len; dirY /= len;
                    px += dirX; py += dirY;
                    if (px < 0 || px >= n - 1 || py < 0 || py >= n - 1) break;

                    float newH = HeightGrad(h, n, px, py, out _, out _);
                    float dh = newH - height;
                    float cap = Mathf.Max(-dh * speed * water * s.capacity, s.minCapacity);
                    int idx = ny * n + nx;

                    if (sediment > cap || dh > 0)
                    {
                        float amt = dh > 0 ? Mathf.Min(dh, sediment) : (sediment - cap) * s.depositSpeed;
                        sediment -= amt;
                        h[idx] += amt * (1 - cx) * (1 - cy);
                        h[idx + 1] += amt * cx * (1 - cy);
                        h[idx + n] += amt * (1 - cx) * cy;
                        h[idx + n + 1] += amt * cx * cy;
                        deposit[idx] += amt;
                    }
                    else
                    {
                        float amt = Mathf.Min((cap - sediment) * s.erodeSpeed, -dh);
                        for (int b = 0; b < bc; b++)
                        {
                            int ex = nx + BX[b], ey = ny + BY[b];
                            if (ex < 0 || ey < 0 || ex >= n || ey >= n) continue;
                            int j = ey * n + ex;
                            float want = amt * BW[b];
                            float take = h[j] < want ? h[j] : want;
                            h[j] -= take;
                            sediment += take;
                        }
                    }
                    speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed - dh * s.gravity));
                    water *= 1 - s.evaporate;
                }
            });
        }

        /// <summary>Talus collapse: moves material downhill wherever the drop to a neighbour exceeds <paramref name="talus"/>.</summary>
        public static void Thermal(float[] h, int n, float talus, int iterations, float rate = 0.4f)
        {
            int[] ox = { 1, -1, 0, 0, 1, -1, 1, -1 };
            int[] oy = { 0, 0, 1, -1, 1, 1, -1, -1 };
            float diag = talus * 1.41421356f;
            for (int it = 0; it < iterations; it++)
            {
                for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    int i = y * n + x;
                    float hi = h[i];
                    float maxDiff = 0; int target = -1;
                    for (int k = 0; k < 8; k++)
                    {
                        int j = (y + oy[k]) * n + (x + ox[k]);
                        float diff = hi - h[j] - (k < 4 ? talus : diag);
                        if (diff > maxDiff) { maxDiff = diff; target = j; }
                    }
                    if (target < 0) continue;
                    float move = maxDiff * 0.5f * rate;
                    h[i] -= move; h[target] += move;
                }
            }
        }
    }
}
