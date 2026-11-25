using System;
using UnityEngine;

namespace Lochness.Boat
{
    public enum OarSide
    {
        /// <summary>Rower's left (the rower faces the bow, so this is the boat's local +X side).</summary>
        Left,
        /// <summary>Rower's right (boat's local -X side).</summary>
        Right,
    }

    public enum OarPhase
    {
        /// <summary>Never rowed since the last reset: resting at the catch.</summary>
        Idle,
        /// <summary>Blade in the water, pulling. Thrust follows the parabola.</summary>
        Drive,
        /// <summary>Blade above the water, travelling back to the catch. No thrust.</summary>
        Recovery,
    }

    /// <summary>
    /// One oar: the stroke state machine and its thrust curve. Lives on the oarlock transform —
    /// that is where <see cref="BoatRowingController"/> applies its force.
    /// While held the oar cycles Drive → Recovery → Drive …; when released the thrust is cut at once
    /// and the oar stays at its current point of the cycle (<see cref="IsPaused"/>), continuing from
    /// there on the next press. Thrust during the drive: F(u) = maxStrokeForce · 4u(1−u), u = t / driveDuration.
    /// Pure logic, no Update: the controller advances it from FixedUpdate via <see cref="Tick"/>.
    /// </summary>
    public class BoatOar : MonoBehaviour
    {
        [Tooltip("Which side of the boat this oar is on (from the rower's point of view, facing the bow).")]
        [SerializeField] private OarSide side = OarSide.Left;
        [Tooltip("Duration of the drive phase — blade in the water, pulling (seconds).")]
        [SerializeField, Min(0.05f)] private float driveDuration = 0.8f;
        [Tooltip("Duration of the recovery phase — blade above the water, no thrust (seconds).")]
        [SerializeField, Min(0.05f)] private float recoveryDuration = 0.6f;
        [Tooltip("Peak thrust of one oar at the middle of the drive (newtons). Average over a full cycle ≈ 0.38 of this.")]
        [SerializeField, Min(0f)] private float maxStrokeForce = 200f;

        private float _phaseTime;
        private float _impulseSincePress;

        public OarSide Side => side;
        public OarPhase Phase { get; private set; } = OarPhase.Idle;
        /// <summary>Progress through the current phase, 0…1 (u during the drive, recovery progress otherwise).</summary>
        public float PhaseProgress => Phase switch
        {
            OarPhase.Drive => Mathf.Clamp01(_phaseTime / driveDuration),
            OarPhase.Recovery => Mathf.Clamp01(_phaseTime / recoveryDuration),
            _ => 0f,
        };
        /// <summary>Time spent in the current phase (seconds).</summary>
        public float PhaseTime => _phaseTime;
        /// <summary>Thrust to apply this physics step (newtons, average over the last step).</summary>
        public float CurrentForce { get; private set; }
        /// <summary>The key is held and the oar is cycling.</summary>
        public bool IsRowing { get; private set; }
        /// <summary>Started rowing, then released mid-cycle: frozen in place until the next press.</summary>
        public bool IsPaused => !IsRowing && Phase != OarPhase.Idle;
        public float DriveDuration => driveDuration;
        public float RecoveryDuration => recoveryDuration;
        public float MaxStrokeForce => maxStrokeForce;

        /// <summary>Blade enters the water (start of a drive).</summary>
        public event Action<BoatOar> StrokeStarted;
        /// <summary>Blade leaves the water (end of a drive).</summary>
        public event Action<BoatOar> StrokeEnded;

        /// <summary>Thrust curve value for drive progress u ∈ [0,1] (newtons).</summary>
        public float ForceAt(float u)
        {
            u = Mathf.Clamp01(u);
            return maxStrokeForce * 4f * u * (1f - u);
        }

        /// <summary>
        /// Advance the stroke by dt. <see cref="CurrentForce"/> becomes the exact average thrust over the step
        /// (integral of the parabola / dt), so the impulse doesn't depend on the step size.
        /// </summary>
        public void Tick(float dt, bool held)
        {
            if (held && !IsRowing) _impulseSincePress = 0f;
            IsRowing = held;
            CurrentForce = 0f;
            if (!held || dt <= 0f) return;

            if (Phase == OarPhase.Idle)
                EnterPhase(OarPhase.Drive, 0f);

            float impulse = 0f;
            float remaining = dt;
            // Bounded loop: each iteration either consumes the remaining time or finishes a phase (≥ 0.05 s).
            for (int guard = 0; remaining > 0f && guard < 16; guard++)
            {
                if (Phase == OarPhase.Drive)
                {
                    float step = Mathf.Min(remaining, driveDuration - _phaseTime);
                    float u0 = _phaseTime / driveDuration;
                    _phaseTime += step;
                    remaining -= step;
                    float u1 = Mathf.Min(1f, _phaseTime / driveDuration);
                    impulse += maxStrokeForce * driveDuration * (Primitive(u1) - Primitive(u0));
                    if (_phaseTime >= driveDuration) EnterPhase(OarPhase.Recovery, 0f);
                }
                else
                {
                    float step = Mathf.Min(remaining, recoveryDuration - _phaseTime);
                    _phaseTime += step;
                    remaining -= step;
                    if (_phaseTime >= recoveryDuration) EnterPhase(OarPhase.Drive, 0f);
                }
            }

            _impulseSincePress += impulse;
            CurrentForce = impulse / dt;
        }

        /// <summary>
        /// Copy the phase of another oar so both blades work in step (boat goes straight).
        /// Returns the impulse (N·s) the leader has already delivered since its own press and this oar
        /// has not — the caller applies it at this oarlock so the head start doesn't leave a yaw.
        /// </summary>
        public float SyncTo(BoatOar leader)
        {
            if (leader == null || leader == this) return 0f;
            float missing = Mathf.Max(0f,
                (leader.IsRowing ? leader._impulseSincePress : 0f) - (IsRowing ? _impulseSincePress : 0f));
            OarPhase before = Phase;
            Phase = leader.Phase == OarPhase.Idle ? OarPhase.Drive : leader.Phase;
            _phaseTime = leader.Phase == OarPhase.Idle ? 0f : leader._phaseTime;
            if (before != OarPhase.Drive && Phase == OarPhase.Drive) StrokeStarted?.Invoke(this);
            else if (before == OarPhase.Drive && Phase != OarPhase.Drive) StrokeEnded?.Invoke(this);
            if (IsRowing) _impulseSincePress += missing;
            return missing;
        }

        /// <summary>Back to rest (Idle) without events: e.g. the rower stood up.</summary>
        public void ResetStroke()
        {
            Phase = OarPhase.Idle;
            _phaseTime = 0f;
            CurrentForce = 0f;
            IsRowing = false;
            _impulseSincePress = 0f;
        }

        private void EnterPhase(OarPhase phase, float time)
        {
            OarPhase before = Phase;
            Phase = phase;
            _phaseTime = time;
            if (phase == OarPhase.Drive) StrokeStarted?.Invoke(this);
            else if (before == OarPhase.Drive) StrokeEnded?.Invoke(this);
        }

        /// <summary>∫₀ᵘ 4x(1−x) dx.</summary>
        private static float Primitive(float u) => 2f * u * u - 4f / 3f * u * u * u;

        private void OnDrawGizmos()
        {
            Gizmos.color = side == OarSide.Left ? new Color(1f, 0.5f, 0f) : new Color(0f, 0.8f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, 0.04f);
        }
    }
}
