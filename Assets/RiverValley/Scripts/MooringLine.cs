using UnityEngine;

namespace RiverValley
{
    /// <summary>Draws a sagging rope between a fixed point (dock cleat) and a point on a moving body (kayak bow).
    /// The physical tether is a SpringJoint on the body; this only keeps the visual rope in sync.</summary>
    [ExecuteAlways, RequireComponent(typeof(LineRenderer))]
    public class MooringLine : MonoBehaviour
    {
        public Transform fixedPoint;
        public Transform body;
        public Vector3 bodyAnchor;
        public float ropeLength = 1.5f;
        public int segments = 12;

        LineRenderer line;

        void OnEnable() { line = GetComponent<LineRenderer>(); line.positionCount = segments + 1; line.useWorldSpace = true; }

        void LateUpdate()
        {
            if (fixedPoint == null || body == null) return;
            if (line == null) OnEnable();
            Vector3 a = fixedPoint.position, b = body.TransformPoint(bodyAnchor);
            float span = Vector3.Distance(a, b);
            float sag = Mathf.Sqrt(Mathf.Max(0f, ropeLength * ropeLength - span * span)) * 0.5f;
            if (line.positionCount != segments + 1) line.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)));
            }
        }
    }
}
