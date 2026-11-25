using System;
using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// The hook as a real physics object: a Rigidbody hanging by its eye (the transform pivot) from the
    /// rod tip through a ConfigurableJoint whose linear limit is the line length. PhysX does the swinging,
    /// spinning and collisions; this component adds water buoyancy/drag and free-spool line pay-out.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(ConfigurableJoint))]
    public class FishingHook : MonoBehaviour
    {
        [Header("Air")]
        [Tooltip("Linear damping while hanging from the rod. Mostly the drag of the line; keeps the swing calm.")]
        [SerializeField, Min(0f)] private float airDrag = 1.5f;
        [Tooltip("Linear damping while flying after a cast. Low, or the cast distance suffers.")]
        [SerializeField, Min(0f)] private float flightDrag = 0.15f;
        [SerializeField, Min(0f)] private float airAngularDrag = 1f;

        [Header("Water")]
        [SerializeField] private LayerMask waterMask;
        [Tooltip("Share of gravity cancelled under water (0 = sinks like in air, 1 = floats in place).")]
        [SerializeField, Range(0f, 1f)] private float buoyancy = 0.85f;
        [SerializeField, Min(0f)] private float waterDrag = 5f;
        [SerializeField, Min(0f)] private float waterAngularDrag = 3f;
        [Tooltip("The hook stops sinking at this depth and hovers there, like under a float.")]
        [SerializeField, Min(0f)] private float maxDepth = 2f;
        [Tooltip("How firmly the hook is held at max depth (1/s).")]
        [SerializeField, Min(0f)] private float depthHold = 4f;

        [Header("Ground")]
        [Tooltip("Layers that count as ground: the cast ends when the flying hook hits them.")]
        [SerializeField] private LayerMask groundMask;

        private Rigidbody _rb;
        private ConfigurableJoint _joint;
        private Vector3 _lastPosition;
        private float _lineLength;

        /// <summary>Hook eye in world space (rendered, i.e. interpolated, position).</summary>
        public Vector3 EyePosition => transform.position;
        public Rigidbody Body => _rb;

        /// <summary>Max distance from the rod tip: the joint's linear limit.</summary>
        public float LineLength
        {
            get => _lineLength;
            set
            {
                EnsureInit();
                _lineLength = Mathf.Max(0.01f, value);
                SoftJointLimit limit = _joint.linearLimit;
                limit.limit = _lineLength;
                _joint.linearLimit = limit;
            }
        }

        /// <summary>
        /// When true the line pays out freely (open bail): the joint doesn't limit distance at all and
        /// <see cref="LineLength"/> just tracks how much line is out. When set back to false the limit
        /// locks at the current distance.
        /// </summary>
        public bool FreeSpool
        {
            get => _freeSpool;
            set
            {
                EnsureInit();
                _freeSpool = value;
                ConfigurableJointMotion m = value ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Limited;
                _joint.xMotion = _joint.yMotion = _joint.zMotion = m;
                if (!value && _joint.connectedBody != null)
                    LineLength = Mathf.Max(_lineLength, Vector3.Distance(_joint.connectedBody.position, _rb.position));
                ApplyMedium();
            }
        }
        private bool _freeSpool;

        public bool InWater { get; private set; }
        public float WaterSurfaceY { get; private set; }

        /// <summary>Raised the first time the hook crosses a water surface (surface point).</summary>
        public event Action<Vector3> EnteredWater;
        /// <summary>Raised when the hook hits ground while <see cref="ReportGroundHits"/> is on (contact point).</summary>
        public event Action<Vector3> HitGround;
        public bool ReportGroundHits { get; set; }

        private void Awake() => EnsureInit();

        // Lazy, because the rod controller may talk to the hook from its own Awake, before ours ran.
        private void EnsureInit()
        {
            if (_rb != null) return;
            _rb = GetComponent<Rigidbody>();
            _joint = GetComponent<ConfigurableJoint>();

            _rb.interpolation = RigidbodyInterpolation.Interpolate; // smooth next to the per-frame rod
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // fast casts
            _rb.maxAngularVelocity = 50f;

            _joint.autoConfigureConnectedAnchor = false;
            _joint.anchor = Vector3.zero; // the eye
            _joint.connectedAnchor = Vector3.zero;
            _joint.xMotion = _joint.yMotion = _joint.zMotion = ConfigurableJointMotion.Limited;
            _joint.angularXMotion = _joint.angularYMotion = _joint.angularZMotion = ConfigurableJointMotion.Free;
            _joint.enableCollision = false;
            _joint.enablePreprocessing = false; // more stable with a very light body on a kinematic anchor

            if (waterMask.value == 0)
            {
                int water = LayerMask.NameToLayer("Water");
                if (water >= 0) waterMask = 1 << water;
            }

            _lineLength = _joint.linearLimit.limit;
            ApplyMedium();
        }

        /// <summary>Hang the hook from <paramref name="anchor"/> (the kinematic body at the rod tip).</summary>
        public void Attach(Rigidbody anchor)
        {
            EnsureInit();
            _joint.connectedBody = anchor;
        }

        public void SetSimulated(bool simulated)
        {
            EnsureInit();
            if (!simulated && !_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _rb.isKinematic = !simulated;
            // A held (kinematic) hook is placed by transform every frame; interpolation would fight that.
            _rb.interpolation = simulated ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        }

        /// <summary>
        /// Freeze the hook at a fixed pose (no physics): used while the rod is not cast,
        /// so the hook and line stay perfectly still relative to the rod tip.
        /// </summary>
        public void HoldStatic(Vector3 eyePosition, Quaternion rotation)
        {
            EnsureInit();
            if (!_rb.isKinematic) SetSimulated(false);
            _rb.position = eyePosition;
            _rb.rotation = rotation;
            transform.SetPositionAndRotation(eyePosition, rotation);
            _lastPosition = eyePosition;
        }

        /// <summary>Instantly move the hook (no interpolation smear), at rest, out of the water.</summary>
        public void Teleport(Vector3 eyePosition)
        {
            EnsureInit();
            Quaternion rot = Quaternion.identity;
            _rb.position = eyePosition;
            _rb.rotation = rot;
            transform.SetPositionAndRotation(eyePosition, rot);
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _lastPosition = eyePosition;
            InWater = false;
            FreeSpool = false;
            ReportGroundHits = false;
            ApplyMedium();
        }

        public void Launch(Vector3 velocity)
        {
            _rb.linearVelocity = velocity;
            FreeSpool = true;
            ReportGroundHits = true;
        }

        private void FixedUpdate()
        {
            if (_rb.isKinematic) return;
            Vector3 pos = _rb.position;

            if (!InWater) DetectWaterEntry(_lastPosition, pos);
            else if (pos.y > WaterSurfaceY + 0.05f)
            {
                InWater = false; // lifted out (e.g. by the rod)
                ApplyMedium();
            }

            if (InWater && pos.y < WaterSurfaceY)
            {
                float targetY = WaterSurfaceY - maxDepth;
                if (pos.y > targetY)
                {
                    // Buoyancy: cancel part of gravity, so it sinks slowly against the water drag.
                    _rb.AddForce(-Physics.gravity * buoyancy, ForceMode.Acceleration);
                }
                else
                {
                    // At depth: neutral buoyancy plus a soft hold, so it hovers instead of swinging
                    // down under the rod on the long line.
                    Vector3 v = _rb.linearVelocity;
                    float lift = -Physics.gravity.y + (targetY - pos.y) * depthHold * depthHold - v.y * 2f * depthHold;
                    _rb.AddForce(0f, lift, 0f, ForceMode.Acceleration);
                }
            }

            // Free spool: just track how much line is out (the joint doesn't limit it).
            if (_freeSpool && _joint.connectedBody != null)
                _lineLength = Mathf.Max(_lineLength, Vector3.Distance(_joint.connectedBody.position, pos));

            _lastPosition = pos;
        }

        private void DetectWaterEntry(Vector3 from, Vector3 to)
        {
            if (waterMask.value == 0) return;
            Vector3 step = to - from;
            float len = step.magnitude;
            if (len < 1e-5f) return;
            if (!Physics.Raycast(from, step / len, out RaycastHit hit, len, waterMask, QueryTriggerInteraction.Collide))
                return;

            InWater = true;
            WaterSurfaceY = hit.point.y;
            ReportGroundHits = false;
            ApplyMedium();
            EnteredWater?.Invoke(hit.point);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!ReportGroundHits) return;
            if (((1 << collision.gameObject.layer) & groundMask.value) == 0) return;
            ReportGroundHits = false;
            HitGround?.Invoke(collision.GetContact(0).point);
        }

        private void ApplyMedium()
        {
            _rb.linearDamping = InWater ? waterDrag : _freeSpool ? flightDrag : airDrag;
            _rb.angularDamping = InWater ? waterAngularDrag : airAngularDrag;
        }
    }
}
