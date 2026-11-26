using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace RiverValley
{
    /// <summary>
    /// Simple multi-point buoyancy against an HDRP water surface. Each float point samples the simulated wave
    /// height (and current) from the water's CPU simulation, then applies an Archimedes-style lift proportional to
    /// how deep that point sits, plus water drag and a pull from the current. Bobbing, pitching and rolling all
    /// come out of the forces rather than being animated.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Buoyancy : MonoBehaviour
    {
        public WaterSurface water;
        [Tooltip("Hull sample points in local space, roughly along the keel at the waterline.")]
        public Vector3[] floatPoints =
        {
            new Vector3(0, -0.06f, 1.55f), new Vector3(0, -0.06f, -1.55f),
            new Vector3(-0.2f, -0.06f, 0.7f), new Vector3(0.2f, -0.06f, 0.7f),
            new Vector3(-0.22f, -0.06f, -0.4f), new Vector3(0.22f, -0.06f, -0.4f),
        };
        [Tooltip("Water volume (m^3) displaced when every float point is fully submerged.")]
        public float displacedVolume = 0.06f;
        [Tooltip("Depth (m) over which a float point goes from dry to fully submerged.")]
        public float submergeDepth = 0.12f;
        public float waterDensity = 1000f;
        public float linearDrag = 1.6f;
        public float angularDrag = 1.4f;
        public float currentStrength = 1.5f;

        [System.NonSerialized] public int queryHits, queryMisses;
        Rigidbody body;
        Vector3[] lastHits;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            lastHits = new Vector3[floatPoints.Length];
            for (int i = 0; i < floatPoints.Length; i++) lastHits[i] = transform.TransformPoint(floatPoints[i]);
        }

        void FixedUpdate() => Step();

        /// <summary>Applies one physics step of buoyancy forces (also callable from editor tests).</summary>
        public void Step()
        {
            if (body == null) Awake();
            int n = floatPoints.Length;
            float perPoint = displacedVolume / n;
            float g = -Physics.gravity.y;
            float wetFraction = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = transform.TransformPoint(floatPoints[i]);
                SampleWater(i, p, out float surfaceY, out Vector3 current);
                float depth = surfaceY - p.y;
                if (depth <= 0f) continue;
                float k = Mathf.Clamp01(depth / submergeDepth);
                wetFraction += k / n;
                body.AddForceAtPosition(Vector3.up * (waterDensity * g * perPoint * k), p);
                Vector3 v = body.GetPointVelocity(p);
                body.AddForceAtPosition(-v * (linearDrag * body.mass / n * k), p);
                Vector3 flow = current * currentStrength - new Vector3(v.x, 0f, v.z);
                body.AddForceAtPosition(flow * (0.5f * body.mass / n * k), p);
            }
            body.AddTorque(-body.angularVelocity * (angularDrag * body.mass * wetFraction));
        }

        void SampleWater(int i, Vector3 p, out float surfaceY, out Vector3 current)
        {
            surfaceY = water != null ? water.transform.position.y : 0f;
            current = Vector3.zero;
            if (water == null) return;
            var search = new WaterSearchParameters
            {
                startPositionWS = lastHits[i],
                targetPositionWS = p,
                error = 0.01f,
                maxIterations = 8,
                includeDeformation = false,
                excludeSimulation = false,
            };
            if (water.ProjectPointOnWaterSurface(search, out var result))
            {
                queryHits++;
                surfaceY = result.projectedPositionWS.y;
                current = new Vector3(result.currentDirectionWS.x, 0f, result.currentDirectionWS.z);
                lastHits[i] = result.candidateLocationWS;
            }
            else queryMisses++;
        }
    }
}
