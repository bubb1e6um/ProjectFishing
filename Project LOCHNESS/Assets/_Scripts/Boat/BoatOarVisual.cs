using Lochness.Fishing;
using UnityEngine;

namespace Lochness.Boat
{
    /// <summary>
    /// Turns the oar in its oarlock from the stroke phase of a <see cref="BoatOar"/>. Visual only:
    /// thrust doesn't depend on it.
    /// Drive — blade in the water, sweeping from the catch (towards the bow) to the finish (towards the stern);
    /// recovery — blade lifted, travelling back to the catch.
    ///
    /// <see cref="oarPivot"/> is rotated in the oarlock's space. Model convention: at zero rotation the
    /// oar lies horizontal, shaft along the pivot's outboard axis (+X for the left oar, −X for the right),
    /// blade outboard, handle inboard. Put the oar mesh as a child of the pivot. Without a mesh the oar is
    /// drawn as a gizmo.
    ///
    /// Nobody rowing (seat empty, the rower stood up, or mid sit/stand transition): the oar is let go and
    /// drops to its lowest position — shaft tilted <see cref="restDip"/> down, blade in the water, handle up —
    /// on an underdamped spring, so it falls in and settles. A rower sits down → it springs back to the catch.
    /// </summary>
    [RequireComponent(typeof(BoatOar))]
    public class BoatOarVisual : MonoBehaviour
    {
        [Tooltip("Rotated transform (oar model parent). Usually a child of the oarlock.")]
        [SerializeField] private Transform oarPivot;

        [Header("Sweep (around the oarlock pin, degrees)")]
        [Tooltip("Blade angle towards the bow at the catch (start of the drive).")]
        [SerializeField] private float catchAngle = 35f;
        [Tooltip("Blade angle towards the stern at the finish (end of the drive).")]
        [SerializeField] private float finishAngle = 35f;

        [Header("Blade height (degrees the shaft tilts down outboard)")]
        [Tooltip("Tilt while the blade is in the water.")]
        [SerializeField] private float inWaterDip = 28f;
        [Tooltip("Tilt during the recovery (blade above the water).")]
        [SerializeField] private float liftedDip = 12f;
        [Tooltip("Fraction of the drive at each end spent dipping in / lifting out.")]
        [SerializeField, Range(0.01f, 0.5f)] private float dipBlend = 0.12f;

        [Header("Rest (nobody rowing)")]
        [Tooltip("Shaft tilt when the oar is let go: its lowest position, blade resting in the water (degrees).")]
        [SerializeField] private float restDip = 45f;
        [Tooltip("Sweep angle at rest (degrees towards the stern; 0 = square to the hull).")]
        [SerializeField] private float restSweep = 0f;
        [Tooltip("Spring frequency (Hz) of the drop to rest / rise back to the catch.")]
        [SerializeField, Min(0.1f)] private float restFrequency = 1.1f;
        [Tooltip("Spring damping of the drop (< 1 = the blade bobs a little when it hits the water).")]
        [SerializeField, Range(0.1f, 1f)] private float restDamping = 0.6f;

        [Header("Gizmo (only without a model under the pivot)")]
        [Tooltip("Shaft length from the pin to the blade tip (m).")]
        [SerializeField] private float outboardLength = 1.6f;
        [Tooltip("Handle length from the pin inboard (m).")]
        [SerializeField] private float inboardLength = 0.55f;

        private BoatOar _oar;
        private BoatRowingController _rowing;
        private SpringFloat _rest; // 0 = rowing pose, 1 = rest pose

        /// <summary>Current blade angle towards the stern (degrees; negative = towards the bow).</summary>
        public float SweepAngle { get; private set; }
        /// <summary>Current downward tilt of the shaft (degrees).</summary>
        public float DipAngle { get; private set; }
        /// <summary>How far the oar has dropped to rest: 0 = in the rower's hands, 1 = let go (may overshoot slightly).</summary>
        public float RestBlend => _rest.Value;

        private void Awake()
        {
            _oar = GetComponent<BoatOar>();
            _rowing = GetComponentInParent<BoatRowingController>();
            _rest.Reset(IsRowerPresent() ? 0f : 1f); // start already at rest, no drop on scene load
            Evaluate();
            ApplyPose();
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                float target = IsRowerPresent() ? 0f : 1f;
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
                float h = dt / steps;
                for (int i = 0; i < steps; i++) _rest.Step(target, restFrequency, restDamping, h);
            }
            Evaluate();
            ApplyPose();
        }

        private bool IsRowerPresent() => _rowing != null && _rowing.HasRower;

        private void Evaluate()
        {
            if (_oar == null) _oar = GetComponent<BoatOar>();
            float p = _oar.PhaseProgress;
            switch (_oar.Phase)
            {
                case OarPhase.Drive:
                {
                    // Even sweep in time; the blade goes in at the start and comes out at the end.
                    SweepAngle = Mathf.Lerp(-catchAngle, finishAngle, Smooth(p));
                    float inWater = Mathf.Min(Mathf.Clamp01(p / dipBlend), Mathf.Clamp01((1f - p) / dipBlend));
                    DipAngle = Mathf.Lerp(liftedDip, inWaterDip, Smooth(inWater));
                    break;
                }
                case OarPhase.Recovery:
                    SweepAngle = Mathf.Lerp(finishAngle, -catchAngle, Smooth(p));
                    DipAngle = liftedDip;
                    break;
                default: // rest at the catch, blade just above the water
                    SweepAngle = -catchAngle;
                    DipAngle = liftedDip;
                    break;
            }

            // Let go: blend towards the lowest position (unclamped, so the spring's overshoot shows as a bob).
            float r = _rest.Value;
            if (r != 0f)
            {
                SweepAngle = Mathf.LerpUnclamped(SweepAngle, restSweep, r);
                DipAngle = Mathf.LerpUnclamped(DipAngle, restDip, r);
            }
        }

        private void ApplyPose()
        {
            if (oarPivot == null) return;
            oarPivot.localRotation = PoseRotation();
        }

        /// <summary>Rotation of the oar in oarlock space for the current angles.</summary>
        private Quaternion PoseRotation()
        {
            // Left oar: outboard = +X. +yaw swings +X towards −Z (bow), so a sternward sweep is −yaw;
            // tilting +X downward is −roll. The right oar (outboard −X) mirrors both signs.
            float sign = _oar != null && _oar.Side == OarSide.Right ? 1f : -1f;
            return Quaternion.Euler(0f, sign * SweepAngle, 0f) * Quaternion.Euler(0f, 0f, sign * DipAngle);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private void OnDrawGizmos()
        {
            if (_oar == null) _oar = GetComponent<BoatOar>();
            if (_oar == null) return;
            if (oarPivot != null && oarPivot.childCount > 0) return; // the model is there
            if (!Application.isPlaying) Evaluate();

            Transform frame = oarPivot != null ? oarPivot : transform;
            Quaternion rot = oarPivot != null ? oarPivot.rotation : transform.rotation * PoseRotation();
            Vector3 outboard = rot * (_oar.Side == OarSide.Left ? Vector3.right : Vector3.left);
            Vector3 pin = frame.position;
            Vector3 tip = pin + outboard * outboardLength;

            Gizmos.color = _oar.Phase == OarPhase.Drive ? new Color(0.2f, 0.6f, 1f) : new Color(0.8f, 0.7f, 0.4f);
            Gizmos.DrawLine(pin - outboard * inboardLength, tip);
            Gizmos.DrawWireCube(tip - outboard * 0.25f, new Vector3(0.12f, 0.12f, 0.12f));
        }
    }
}
