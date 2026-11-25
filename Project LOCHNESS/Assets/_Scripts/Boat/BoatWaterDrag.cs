using UnityEngine;

namespace Lochness.Boat
{
    /// <summary>
    /// Water resistance for a boat Rigidbody: anisotropic, per-second (forces ∝ v and v·|v|,
    /// independent of the physics step). Small along the hull, large sideways (the keel — the boat
    /// doesn't slide sideways in a turn), separate angular resistance around Y.
    /// Also sets the hull's mass properties (centre of mass, yaw inertia), since the compound of
    /// deck + invisible walls gives a meaningless automatic inertia tensor.
    /// Use Rigidbody linear/angular damping = 0: all resistance is here.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BoatWaterDrag : MonoBehaviour
    {
        [Header("Along the hull (bow ↔ stern)")]
        [Tooltip("Linear drag along the hull, N per (m/s). Dominates at low speed: sets how far the boat glides.")]
        [SerializeField, Min(0f)] private float longitudinalLinear = 50f;
        [Tooltip("Quadratic drag along the hull, N per (m/s)². Caps the top speed.")]
        [SerializeField, Min(0f)] private float longitudinalQuadratic = 6f;

        [Header("Sideways (keel)")]
        [Tooltip("Linear sideways drag, N per (m/s). Large: the boat follows its heading instead of drifting.")]
        [SerializeField, Min(0f)] private float lateralLinear = 400f;
        [Tooltip("Quadratic sideways drag, N per (m/s)².")]
        [SerializeField, Min(0f)] private float lateralQuadratic = 200f;

        [Header("Rotation around Y")]
        [Tooltip("Linear angular drag, N·m per (rad/s).")]
        [SerializeField, Min(0f)] private float angularLinear = 80f;
        [Tooltip("Quadratic angular drag, N·m per (rad/s)². Limits the peak turn rate with one oar.")]
        [SerializeField, Min(0f)] private float angularQuadratic = 60f;

        [Header("Hull mass properties")]
        [Tooltip("Override the Rigidbody's automatic centre of mass and inertia tensor.")]
        [SerializeField] private bool overrideMassProperties = true;
        [Tooltip("Centre of mass in boat local space (rower's weight is near the middle bench).")]
        [SerializeField] private Vector3 centerOfMass = new(0f, 0.1f, 0f);
        [Tooltip("Moment of inertia around Y, kg·m². ~m(L²+W²)/12 for the hull, less with the rower in the middle.")]
        [SerializeField, Min(0.01f)] private float yawInertia = 110f;

        private Rigidbody _body;

        public Rigidbody Body => _body;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            ApplyMassProperties();
        }

        public void ApplyMassProperties()
        {
            if (_body == null || !overrideMassProperties) return;
            _body.centerOfMass = centerOfMass;
            // X/Z rotation is frozen, so only the Y component matters; keep the tensor isotropic.
            _body.inertiaTensor = new Vector3(yawInertia, yawInertia, yawInertia);
            _body.inertiaTensorRotation = Quaternion.identity;
        }

        private void FixedUpdate()
        {
            Vector3 local = transform.InverseTransformDirection(_body.linearVelocity);
            var force = new Vector3(
                -(lateralLinear * local.x + lateralQuadratic * local.x * Mathf.Abs(local.x)),
                0f,
                -(longitudinalLinear * local.z + longitudinalQuadratic * local.z * Mathf.Abs(local.z)));
            _body.AddForce(transform.TransformDirection(force), ForceMode.Force);

            float w = _body.angularVelocity.y;
            _body.AddTorque(0f, -(angularLinear * w + angularQuadratic * w * Mathf.Abs(w)), 0f, ForceMode.Force);
        }
    }
}
