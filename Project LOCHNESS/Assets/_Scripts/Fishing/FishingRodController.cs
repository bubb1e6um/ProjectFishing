using System;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// First-person fishing rod: procedural spring-driven poses; one button casts (hold LMB = wind up, release = cast).
    /// The hook is a real Rigidbody (<see cref="FishingHook"/>) hanging from a kinematic body that follows
    /// the rod tip; the line is drawn between them by <see cref="FishingLine"/>. Hides while seated.
    ///
    /// Expected hierarchy (built by Tools > Lochness > Setup Fishing Rod):
    ///   CameraTarget / FishingRodRig (this) / RodPivot / ...rod mesh... / RodTip
    ///                                       / FishingLine (LineRenderer + FishingLine)
    ///                                       / FishingHook (Rigidbody + ConfigurableJoint + FishingHook)
    /// At runtime the hook is detached to the scene root: a simulated Rigidbody must not ride a moving parent.
    /// </summary>
    [DefaultExecutionOrder(50)] // after PlayerLook (-100) so sway reads this frame's camera rotation
    public class FishingRodController : MonoBehaviour
    {
        public enum RodState { Idle, WindUp, Casting, HookInFlight, HookLanded, ReelingIn }

        [Header("References")]
        [SerializeField] private Transform rodPivot;
        [SerializeField] private Transform rodTip;
        [SerializeField] private FishingHook hook;
        [SerializeField] private FishingLine line;

        [Header("Poses (RodPivot pitch, degrees; negative = tip up)")]
        [SerializeField] private float idlePitch = -30f;
        [SerializeField] private float idleYaw = -4f;
        [SerializeField] private float windUpPitch = -115f;
        [SerializeField] private float windUpYaw = 8f;
        [SerializeField] private float castPitch = -6f;
        [SerializeField] private float followPitch = -18f;

        [Header("Springs")]
        [SerializeField] private float poseFrequency = 3f;
        [SerializeField, Range(0.1f, 1.5f)] private float poseDamping = 0.75f;
        [SerializeField] private float castFrequency = 4.5f;
        [SerializeField, Range(0.1f, 1.5f)] private float castDamping = 0.4f;

        [Header("Sway (rod lags behind camera turns)")]
        [SerializeField, Range(0f, 1f)] private float swayAmount = 0.5f;
        [SerializeField] private float maxSway = 10f;

        [Header("Wind-up & cast")]
        [Tooltip("Seconds of holding LMB to reach full power.")]
        [SerializeField] private float chargeTime = 1.1f;
        [SerializeField, Range(0f, 1f)] private float minPower = 0.12f;
        [Tooltip("Fraction of the forward swing at which the hook is released.")]
        [SerializeField, Range(0.1f, 0.9f)] private float releaseAt = 0.45f;
        [SerializeField] private float minCastSpeed = 4f;
        [SerializeField] private float maxCastSpeed = 18f;
        [Tooltip("Degrees added above the view direction.")]
        [SerializeField] private float launchAngle = 22f;
        [SerializeField] private Vector2 elevationLimits = new(5f, 60f);
        [Tooltip("Return the hook if it is still flying after this many seconds (cast into nothing).")]
        [SerializeField] private float maxFlightTime = 8f;

        [Header("Line")]
        [SerializeField] private float idleLineLength = 0.6f;
        [Tooltip("Visual slack of the line while the hook flies / after it landed (sag).")]
        [SerializeField] private float flightSlack = 1.04f;
        [SerializeField] private float landedSlack = 1.03f;

        [Header("Smooth reel-in (with a fish)")]
        [Tooltip("Seconds to bring the hook from the water back to the rod tip.")]
        [SerializeField, Min(0.05f)] private float reelInDuration = 0.9f;
        [Tooltip("How high (m) the hook's path bulges upward on the way in, lifting the fish out of the water.")]
        [SerializeField, Min(0f)] private float reelInArc = 1.2f;
        [Tooltip("RodPivot pitch while reeling in (negative = tip up): the rod is lifted.")]
        [SerializeField] private float reelInPitch = -50f;

        [Header("Equip / hide")]
        [SerializeField] private float equipDuration = 0.4f;
        [SerializeField] private Vector3 hiddenOffset = new(0f, -0.7f, -0.15f);
        [SerializeField] private float hiddenPitch = 45f;

        private const float MaxSpringStep = 1f / 120f;

        private PlayerInputReader _input;
        private PlayerSeatController _seat;
        private Transform _aim;
        private Renderer[] _rodRenderers;
        private Renderer[] _hookRenderers;
        private Rigidbody _tipAnchor;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _equip = 1f; // 0 = hidden, 1 = in hands (linear; eased when applied)
        private bool _visible = true;

        private SpringFloat _pitch;
        private SpringFloat _yaw;
        private Quaternion _lastAimRotation;

        private float _charge;
        private float _castStartPitch;
        private float _flightTime;
        private float _reelT;
        private Vector3 _reelStartPos;
        private Quaternion _reelStartRot;

        private RodState _state = RodState.Idle;
        private bool _landedInWater;

        public RodState State
        {
            get => _state;
            private set
            {
                if (_state == value) return;
                _state = value;
                StateChanged?.Invoke(value);
            }
        }

        /// <summary>Wind-up power 0..1.</summary>
        public float Charge => _charge;
        public bool IsEquipped => _equip >= 1f && _visible;
        /// <summary>False once the rod has been fully lowered and switched off (seated, or <see cref="ForceLowered"/>).</summary>
        public bool IsVisible => _visible;
        public FishingHook Hook => hook;
        public FishingLine Line => line;

        /// <summary>The cast hook has landed in water (not on ground) and is still there.</summary>
        public bool HookInWater => _state == RodState.HookLanded && _landedInWater && hook.InWater;

        /// <summary>Not cast yet: hook and line are perfectly still, hanging straight down from the tip.</summary>
        public bool IsHookHeld => _state is RodState.Idle or RodState.WindUp or RodState.Casting;

        /// <summary>While true a new wind-up / cast can't be started (e.g. a fish is on the hook).</summary>
        public bool CastLocked { get; set; }

        /// <summary>While true the rod is lowered out of view like when seated (the hook is reeled in first).</summary>
        public bool ForceLowered { get; set; }

        /// <summary>
        /// While true the rod is put away because something else is in the player's hands (the revolver).
        /// Separate from <see cref="ForceLowered"/>, which the bite controller owns.
        /// </summary>
        public bool Stowed { get; set; }

        /// <summary>Raised whenever <see cref="State"/> changes (new state).</summary>
        public event Action<RodState> StateChanged;
        /// <summary>Raised when the rod is switched off after lowering (false) or shown again (true).</summary>
        public event Action<bool> VisibilityChanged;

        private void Awake()
        {
            _input = GetComponentInParent<PlayerInputReader>();
            _seat = GetComponentInParent<PlayerSeatController>();
            _aim = transform.parent != null ? transform.parent : transform;

            if (rodPivot == null || rodTip == null || hook == null || line == null)
            {
                Debug.LogError($"{nameof(FishingRodController)}: references are not assigned.", this);
                enabled = false;
                return;
            }

            _rodRenderers = rodPivot.GetComponentsInChildren<Renderer>(true);
            _hookRenderers = hook.GetComponentsInChildren<Renderer>(true);
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;

            // Kinematic body that follows the rod tip; the hook's joint hangs from it.
            var anchorGo = new GameObject($"{name}_TipAnchor");
            _tipAnchor = anchorGo.AddComponent<Rigidbody>();
            _tipAnchor.isKinematic = true;
            _tipAnchor.interpolation = RigidbodyInterpolation.None;
            _tipAnchor.position = rodTip.position;

            hook.transform.SetParent(null, worldPositionStays: true);
            hook.Attach(_tipAnchor);
            hook.EnteredWater += OnHookEnteredWater;
            hook.HitGround += OnHookHitGround;
        }

        private void Start()
        {
            _pitch.Reset(idlePitch);
            _yaw.Reset(idleYaw);
            ApplyRigPose();
            _lastAimRotation = _aim.rotation;
            ReturnHook();
        }

        private void OnDestroy()
        {
            if (hook != null)
            {
                hook.EnteredWater -= OnHookEnteredWater;
                hook.HitGround -= OnHookHitGround;
                Destroy(hook.gameObject); // detached at runtime, so it would outlive the rig
            }
            if (_tipAnchor != null) Destroy(_tipAnchor.gameObject);
        }

        private void FixedUpdate()
        {
            if (_tipAnchor != null) _tipAnchor.MovePosition(rodTip.position);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool wantVisible = (_seat == null || _seat.CurrentSeat == null) && !ForceLowered && !Stowed;
            if (!wantVisible && State != RodState.Idle) ReturnHook();
            UpdateEquip(wantVisible, dt);
            if (!_visible) return; // fully hidden: no simulation cost at all

            if (IsEquipped && _input != null) HandleInput(dt);

            ApplySway();
            StepSprings(dt);
            ApplyRigPose();

            if (State == RodState.Casting && _pitch.Value >= Mathf.Lerp(_castStartPitch, castPitch, releaseAt))
                Launch();

            if (State == RodState.HookInFlight)
            {
                _flightTime += dt;
                if (_flightTime > maxFlightTime) ReturnHook();
            }

            if (State == RodState.ReelingIn && StepReelIn(dt))
                ReturnHook(); // arrived: snap the last millimetres and hang as usual

            UpdateLine(dt);
        }

        // ------------------------------------------------------------------ input / states

        private void HandleInput(float dt)
        {
            switch (State)
            {
                case RodState.Idle:
                    // A fresh press only: the press that reeled the hook in / struck a fish must not start a wind-up.
                    if (_input.CastPressed && !CastLocked)
                    {
                        _charge = 0f;
                        State = RodState.WindUp;
                    }
                    break;

                case RodState.WindUp:
                    _charge = Mathf.Min(1f, _charge + dt / Mathf.Max(0.01f, chargeTime));
                    if (!_input.CastHeld) // released (also covers press+release within one frame)
                    {
                        _castStartPitch = _pitch.Value;
                        State = RodState.Casting;
                    }
                    break;

                case RodState.HookInFlight:
                case RodState.HookLanded:
                    if (_input.CastPressed) ReturnHook(); // instant reel-in (placeholder)
                    break;
            }
        }

        private void Launch()
        {
            float power = Mathf.Max(minPower, _charge);

            Vector3 forward = _aim.forward;
            Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(_aim.up, Vector3.up);
            flat.Normalize();

            float viewElevation = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float elevation = Mathf.Clamp(viewElevation + launchAngle, elevationLimits.x, elevationLimits.y) * Mathf.Deg2Rad;
            Vector3 dir = flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);

            // Distance depends on wind-up power only (the rod tip's own whip speed is far too high to inherit).
            // The hook was held static until now: hand it over to physics from where it hangs.
            if (_tipAnchor != null)
            {
                _tipAnchor.position = rodTip.position;
                _tipAnchor.transform.position = rodTip.position;
            }
            hook.SetSimulated(true);
            hook.Launch(dir * Mathf.Lerp(minCastSpeed, maxCastSpeed, power));
            _flightTime = 0f;
            State = RodState.HookInFlight;
        }

        private void OnHookEnteredWater(Vector3 point)
        {
            if (State != RodState.HookInFlight) return;
            _landedInWater = true; // before the state change, so StateChanged listeners see it
            State = RodState.HookLanded;
            line.HasSurface = false;
            line.HasWater = true;
            line.WaterY = point.y;
        }

        private void OnHookHitGround(Vector3 point)
        {
            if (State != RodState.HookInFlight) return;
            _landedInWater = false;
            State = RodState.HookLanded;
            line.HasWater = false;
            line.HasSurface = true;
            line.SurfaceY = point.y;
        }

        /// <summary>
        /// Stop the hook's physics where it is and turn it upright, facing the player (a fish has taken it).
        /// The rod stays in <see cref="RodState.HookLanded"/>; <see cref="UnfreezeHook"/> lets it go again.
        /// </summary>
        public void FreezeHook()
        {
            if (State != RodState.HookLanded) return;
            hook.HoldStatic(hook.EyePosition, HeldHookRotation());
        }

        public void UnfreezeHook()
        {
            if (State != RodState.HookLanded) return;
            hook.SetSimulated(true);
        }

        /// <summary>Bring the cast hook back to the rod tip smoothly over <c>reelInDuration</c> (then Idle).</summary>
        public void ReelIn()
        {
            if (State is not (RodState.HookLanded or RodState.HookInFlight)) return;
            hook.SetSimulated(false); // driven along the reel-in path from here on
            _reelStartPos = hook.EyePosition;
            _reelStartRot = hook.transform.rotation;
            _reelT = 0f;
            State = RodState.ReelingIn;
        }

        /// <returns>True once the hook has arrived at the rod.</returns>
        private bool StepReelIn(float dt)
        {
            _reelT = Mathf.Min(1f, _reelT + dt / reelInDuration);
            float e = Mathf.SmoothStep(0f, 1f, _reelT);
            Vector3 target = rodTip.position + Vector3.down * idleLineLength; // moves with the rod
            Vector3 pos = Vector3.Lerp(_reelStartPos, target, e) + Vector3.up * (reelInArc * Mathf.Sin(e * Mathf.PI));
            hook.HoldStatic(pos, Quaternion.Slerp(_reelStartRot, HeldHookRotation(), e));
            return _reelT >= 1f;
        }

        private Quaternion HeldHookRotation()
        {
            Vector3 flat = Vector3.ProjectOnPlane(_aim.forward, Vector3.up);
            return flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat, Vector3.up) : hook.transform.rotation;
        }

        /// <summary>Instantly reel the hook back to the rod tip (state becomes <see cref="RodState.Idle"/>).</summary>
        public void ReturnHook()
        {
            _landedInWater = false;
            _charge = 0f;
            State = RodState.Idle;

            Vector3 tip = rodTip.position;
            Vector3 eye = tip + Vector3.down * idleLineLength;
            if (_tipAnchor != null)
            {
                _tipAnchor.position = tip; // teleport the anchor too, so the joint doesn't yank
                _tipAnchor.transform.position = tip;
            }
            hook.Teleport(eye);
            hook.LineLength = idleLineLength;
            line.ResetStraight(tip, eye, idleLineLength);
        }

        private void UpdateLine(float dt)
        {
            Vector3 tip = rodTip.position;

            if (IsHookHeld)
            {
                Vector3 heldEye = tip + Vector3.down * idleLineLength;
                hook.HoldStatic(heldEye, HeldHookRotation());
                hook.LineLength = idleLineLength;
                line.ResetStraight(tip, heldEye, idleLineLength); // no simulation while held
                return;
            }

            Vector3 eye = hook.EyePosition;
            float dist = Vector3.Distance(tip, eye);

            float slack = State switch
            {
                RodState.HookInFlight => flightSlack,
                RodState.HookLanded => landedSlack,
                _ => 1f,
            };
            if (State == RodState.ReelingIn)
            {
                // The line is being wound in: its length follows the hook, a little slack only.
                line.Length = dist * landedSlack;
                line.Step(tip, eye, dt);
                return;
            }
            // Never shorter than the real tip–hook distance (the physics joint may overshoot slightly).
            line.Length = Mathf.Max(hook.LineLength, dist) * slack;
            line.Step(tip, eye, dt);
        }

        // ------------------------------------------------------------------ rod motion

        private void ApplySway()
        {
            Quaternion aimRot = _aim.rotation;
            Quaternion delta = Quaternion.Inverse(_lastAimRotation) * aimRot;
            _lastAimRotation = aimRot;
            if (swayAmount <= 0f) return;

            Vector3 e = delta.eulerAngles;
            float dPitch = Mathf.DeltaAngle(0f, e.x);
            float dYaw = Mathf.DeltaAngle(0f, e.y);

            (float targetPitch, float targetYaw) = PoseTarget();
            _pitch.Value = Mathf.Clamp(_pitch.Value - dPitch * swayAmount, targetPitch - maxSway, targetPitch + maxSway);
            _yaw.Value = Mathf.Clamp(_yaw.Value - dYaw * swayAmount, targetYaw - maxSway, targetYaw + maxSway);
        }

        private void StepSprings(float dt)
        {
            (float targetPitch, float targetYaw) = PoseTarget();
            bool casting = State == RodState.Casting;
            float f = casting ? castFrequency : poseFrequency;
            float z = casting ? castDamping : poseDamping;

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSpringStep));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _pitch.Step(targetPitch, f, z, h);
                _yaw.Step(targetYaw, poseFrequency, poseDamping, h);
            }
        }

        private (float pitch, float yaw) PoseTarget()
        {
            switch (State)
            {
                case RodState.WindUp:
                    float k = 1f - (1f - _charge) * (1f - _charge); // ease-out: fast start, slows near the top
                    return (Mathf.Lerp(idlePitch, windUpPitch, k), Mathf.Lerp(idleYaw, windUpYaw, k));
                case RodState.Casting:
                    return (castPitch, idleYaw);
                case RodState.HookInFlight:
                case RodState.HookLanded:
                    return (followPitch, idleYaw);
                case RodState.ReelingIn:
                    return (reelInPitch, idleYaw);
                default:
                    return (idlePitch, idleYaw);
            }
        }

        private void ApplyRigPose()
        {
            float e = Mathf.SmoothStep(0f, 1f, _equip);
            transform.localPosition = _basePosition + hiddenOffset * (1f - e);
            transform.localRotation = _baseRotation * Quaternion.Euler(hiddenPitch * (1f - e), 0f, 0f);
            rodPivot.localRotation = Quaternion.Euler(_pitch.Value, _yaw.Value, 0f);
        }

        private void UpdateEquip(bool wantVisible, float dt)
        {
            float target = wantVisible ? 1f : 0f;
            if (Mathf.Approximately(_equip, target) && _visible == wantVisible) return;

            if (wantVisible && !_visible)
            {
                SetVisible(true);
                ApplyRigPose();
                _lastAimRotation = _aim.rotation;
                ReturnHook();
            }

            _equip = Mathf.MoveTowards(_equip, target, dt / Mathf.Max(0.01f, equipDuration));

            if (!wantVisible && _equip <= 0f)
            {
                ApplyRigPose();
                SetVisible(false);
            }
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            foreach (Renderer r in _rodRenderers) r.enabled = visible;
            foreach (Renderer r in _hookRenderers) r.enabled = visible;
            line.Visible = visible;
            if (!visible) hook.SetSimulated(false); // hidden: hook is frozen and costs nothing
            VisibilityChanged?.Invoke(visible);
        }
    }
}
