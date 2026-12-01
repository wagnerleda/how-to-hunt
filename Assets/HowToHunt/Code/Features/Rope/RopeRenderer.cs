using HowToHunt.Player;
using UnityEngine;

namespace HowToHunt.Rope
{
    /// <summary>
    /// Draws every rope between two hunters: a line from waist to waist that sags when slack and pulls straight when
    /// taut. One pooled LineRenderer per rope slot; nothing allocated per frame.
    /// </summary>
    public sealed class RopeRenderer : MonoBehaviour
    {
        private const int Points = 12;
        private const float Width = 0.045f, WaistHeight = 0.15f, MaxSag = 2.5f;

        private readonly LineRenderer[] _lines = new LineRenderer[Ropes.MaxPairs];
        private readonly Vector3[] _points = new Vector3[Points];

        private void Awake()
        {
            Material rope = Resources.Load<Material>("FX/M_Dust");
            for (int i = 0; i < _lines.Length; i++)
            {
                var go = new GameObject($"Rope {i + 1}");
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = rope;
                lr.positionCount = Points;
                lr.startWidth = lr.endWidth = Width;
                lr.useWorldSpace = true;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                lr.enabled = false;
                _lines[i] = lr;
            }
        }

        private void LateUpdate()
        {
            var pairs = Ropes.All;
            for (int i = 0; i < _lines.Length; i++)
            {
                LineRenderer lr = _lines[i];
                RopePair p = pairs[i];
                PlayerMotor a = p.Active ? Ropes.Motor(p.A) : null, b = p.Active ? Ropes.Motor(p.B) : null;
                if (a == null || b == null) { if (lr.enabled) lr.enabled = false; continue; }
                Vector3 from = Waist(a), to = Waist(b);
                float dist = Vector3.Distance(from, to);
                float sag = dist < p.Length ? Mathf.Min(MaxSag, 0.5f * Mathf.Sqrt(p.Length * p.Length - dist * dist)) : 0f;
                for (int k = 0; k < Points; k++)
                {
                    float t = k / (float)(Points - 1);
                    _points[k] = Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
                }
                lr.SetPositions(_points);
                if (!lr.enabled) lr.enabled = true;
            }
        }

        /// <summary>A hunter's waist, from the smoothed visual (remote players) or the body itself.</summary>
        private static Vector3 Waist(PlayerMotor m)
        {
            Transform visual = m.transform.Find("Visual");
            Vector3 center = visual != null ? visual.position : m.transform.position;
            return center + Vector3.up * WaistHeight;
        }
    }
}
