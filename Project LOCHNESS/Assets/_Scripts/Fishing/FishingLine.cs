using UnityEngine;
using UnityEngine.Rendering;

namespace Lochness.Fishing
{
    /// <summary>
    /// Visual fishing line: a lightweight Verlet rope pinned at both ends (rod tip and hook eye) and drawn
    /// with a LineRenderer. It sags with the slack given by <see cref="Length"/>, sinks slowly in water and
    /// rests on the ground. It never pushes the hook — the hook is a real Rigidbody (see FishingHook).
    ///
    /// Performance: fixed arrays (no per-frame allocations), one SetPositions call per frame,
    /// O(points × iterations) of plain vector math, time-based damping (frame-rate independent).
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class FishingLine : MonoBehaviour
    {
        [SerializeField, Range(8, 64)] private int pointCount = 24;
        [Tooltip("Constraint passes per substep. More = less stretchy line.")]
        [SerializeField, Range(1, 32)] private int iterations = 8;
        [SerializeField] private float gravity = 9.81f;
        [Tooltip("Air resistance of the line (1/s).")]
        [SerializeField, Min(0f)] private float airDrag = 0.6f;

        [Header("Water")]
        [Tooltip("Gravity multiplier for points under the water surface (line is nearly buoyant).")]
        [SerializeField, Range(0f, 1f)] private float waterGravityScale = 0.12f;
        [Tooltip("Water resistance for points under the surface (1/s).")]
        [SerializeField, Min(0f)] private float waterDrag = 4f;

        [Header("Simulation")]
        [SerializeField] private float maxSubstep = 1f / 90f;
        [SerializeField, Range(1, 8)] private int maxSubsteps = 4;

        private LineRenderer _renderer;
        private Vector3[] _pos;
        private Vector3[] _prev;
        private Vector3 _lastStart;
        private Vector3 _lastEnd;
        private float _lastH;

        /// <summary>Rest length. Longer than the tip–hook distance = slack (sag); never stretches.</summary>
        public float Length { get; set; } = 0.6f;

        /// <summary>When set, points can't go below this height (line lying on the ground).</summary>
        public bool HasSurface { get; set; }
        public float SurfaceY { get; set; }

        /// <summary>When set, points below <see cref="WaterY"/> slowly sink with water resistance.</summary>
        public bool HasWater { get; set; }
        public float WaterY { get; set; }

        public bool Visible
        {
            get => _renderer.enabled;
            set => _renderer.enabled = value;
        }

        private void Awake()
        {
            _renderer = GetComponent<LineRenderer>();
            _renderer.useWorldSpace = true;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.generateLightingData = false;
            _renderer.positionCount = pointCount;

            _pos = new Vector3[pointCount];
            _prev = new Vector3[pointCount];
            Vector3 p = transform.position;
            ResetStraight(p, p + Vector3.down * Length, Length);
        }

        /// <summary>Snap the line straight from <paramref name="start"/> to <paramref name="end"/>, at rest.</summary>
        public void ResetStraight(Vector3 start, Vector3 end, float length)
        {
            Length = length;
            HasSurface = false;
            HasWater = false;
            int last = _pos.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                _pos[i] = Vector3.Lerp(start, end, (float)i / last);
                _prev[i] = _pos[i];
            }
            _lastStart = start;
            _lastEnd = end;
            _lastH = 0f;
            _renderer.SetPositions(_pos);
        }

        public void Step(Vector3 start, Vector3 end, float dt)
        {
            if (dt <= 0f) return;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / maxSubstep), 1, maxSubsteps);
            float h = dt / steps;

            float airKeep = Mathf.Exp(-airDrag * h);
            float waterKeep = Mathf.Exp(-waterDrag * h);
            // Time-corrected Verlet: rescale the stored velocity when the step length changes.
            float rescale = _lastH > 0f ? h / _lastH : 1f;

            for (int s = 1; s <= steps; s++)
            {
                // Move both pins gradually across substeps so fast motion doesn't snap the line.
                float t = (float)s / steps;
                Integrate(h, s == 1 ? rescale : 1f, airKeep, waterKeep);
                Constrain(Vector3.LerpUnclamped(_lastStart, start, t), Vector3.LerpUnclamped(_lastEnd, end, t));
            }

            _lastStart = start;
            _lastEnd = end;
            _lastH = h;
            _renderer.SetPositions(_pos);
        }

        private void Integrate(float h, float rescale, float airKeep, float waterKeep)
        {
            float g = gravity * h * h;
            float gWater = g * waterGravityScale;
            float keepAir = rescale * airKeep;
            float keepWater = rescale * waterKeep;
            int last = _pos.Length - 1;

            for (int i = 1; i < last; i++)
            {
                Vector3 p = _pos[i];
                bool underwater = HasWater && p.y < WaterY;
                Vector3 v = (p - _prev[i]) * (underwater ? keepWater : keepAir);
                _prev[i] = p;
                p += v;
                p.y -= underwater ? gWater : g;
                _pos[i] = p;
            }
        }

        private void Constrain(Vector3 start, Vector3 end)
        {
            int last = _pos.Length - 1;
            float seg = Length / last;

            for (int it = 0; it < iterations; it++)
            {
                _pos[0] = start;
                _pos[last] = end;

                // Alternate sweep direction so corrections travel the whole chain each pass.
                if ((it & 1) == 0)
                    for (int i = 0; i < last; i++) Solve(i, last, seg);
                else
                    for (int i = last - 1; i >= 0; i--) Solve(i, last, seg);
            }

            if (!HasSurface) return;
            float y = SurfaceY;
            for (int i = 1; i < last; i++)
            {
                if (_pos[i].y >= y) continue;
                _pos[i].y = y;
                // Kill vertical motion and add friction so the line settles on the surface.
                Vector3 prev = _prev[i];
                prev.y = y;
                _prev[i] = Vector3.Lerp(prev, _pos[i], 0.3f);
            }
        }

        private void Solve(int i, int last, float seg)
        {
            float wA = i == 0 ? 0f : 1f;          // pinned at the tip
            float wB = i + 1 == last ? 0f : 1f;   // pinned at the hook
            float wSum = wA + wB;
            if (wSum <= 0f) return;

            Vector3 d = _pos[i + 1] - _pos[i];
            float dist = d.magnitude;
            if (dist <= seg || dist < 1e-6f) return; // rope: only resist stretching

            Vector3 corr = d * ((dist - seg) / (dist * wSum));
            _pos[i] += corr * wA;
            _pos[i + 1] -= corr * wB;
        }
    }
}
