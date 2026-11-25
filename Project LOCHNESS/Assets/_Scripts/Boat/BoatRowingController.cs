using Lochness.Player;
using UnityEngine;

namespace Lochness.Boat
{
    /// <summary>
    /// Rowing: reads the seated rower's RowLeft / RowRight (A / D) through <see cref="BoatSeat.Occupant"/>,
    /// advances both <see cref="BoatOar"/>s and applies their thrust at the oarlocks in FixedUpdate.
    /// Thrust points to the bow (−transform.forward). Both oars → forces add, torques cancel → straight;
    /// left only → turns right; right only → turns left.
    /// If both keys are pressed within <see cref="syncWindow"/> of each other, the later oar copies the
    /// earlier one's phase, so the strokes stay in step.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BoatRowingController : MonoBehaviour
    {
        [Tooltip("The seat whose occupant rows.")]
        [SerializeField] private BoatSeat seat;
        [Tooltip("Oar on the rower's left (boat +X side), controlled by A / left trigger.")]
        [SerializeField] private BoatOar leftOar;
        [Tooltip("Oar on the rower's right (boat −X side), controlled by D / right trigger.")]
        [SerializeField] private BoatOar rightOar;
        [Tooltip("Presses of both keys closer than this (seconds) synchronise the oars' phases.")]
        [SerializeField, Min(0f)] private float syncWindow = 0.15f;
        [Tooltip("Apply the thrust at the height of the centre of mass (avoids pitch/roll torques on the frozen axes).")]
        [SerializeField] private bool applyAtCenterOfMassHeight = true;

        private Rigidbody _body;

        private GameObject _cachedOccupant;
        private PlayerInputReader _input;
        private PlayerSeatController _seatController;

        private bool _leftWasHeld;
        private bool _rightWasHeld;
        private float _leftPressTime = float.NegativeInfinity;
        private float _rightPressTime = float.NegativeInfinity;

        public Rigidbody Body => _body;
        public BoatOar LeftOar => leftOar;
        public BoatOar RightOar => rightOar;
        public BoatSeat Seat => seat;
        /// <summary>A rower is seated and in control (not mid sit/stand transition).</summary>
        public bool HasRower { get; private set; }
        /// <summary>Speed over the water (m/s).</summary>
        public float Speed => _body != null ? _body.linearVelocity.magnitude : 0f;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            if (seat == null) seat = GetComponentInChildren<BoatSeat>();
            if (leftOar == null || rightOar == null)
            {
                foreach (BoatOar oar in GetComponentsInChildren<BoatOar>())
                {
                    if (oar.Side == OarSide.Left && leftOar == null) leftOar = oar;
                    else if (oar.Side == OarSide.Right && rightOar == null) rightOar = oar;
                }
            }
            if (leftOar == null || rightOar == null)
                Debug.LogWarning($"{nameof(BoatRowingController)}: oars are not assigned.", this);
        }

        private void FixedUpdate()
        {
            RefreshRower();

            bool leftHeld = HasRower && _input.RowLeftHeld;
            bool rightHeld = HasRower && _input.RowRightHeld;
            float now = Time.fixedTime;

            bool leftPressed = leftHeld && !_leftWasHeld;
            bool rightPressed = rightHeld && !_rightWasHeld;
            if (leftPressed) _leftPressTime = now;
            if (rightPressed) _rightPressTime = now;

            // Synchronise: the oar pressed later follows the one pressed first (same step → right follows left).
            if (leftOar != null && rightOar != null && leftHeld && rightHeld && (leftPressed || rightPressed)
                && Mathf.Abs(_leftPressTime - _rightPressTime) <= syncWindow)
            {
                BoatOar follower = _rightPressTime >= _leftPressTime ? rightOar : leftOar;
                BoatOar leader = follower == rightOar ? leftOar : rightOar;
                // The follower also gets the leader's head-start impulse, so the late press leaves no yaw.
                float missing = follower.SyncTo(leader);
                if (missing > 0f) _body.AddForceAtPosition(-transform.forward * missing, ThrustPoint(follower), ForceMode.Impulse);
            }

            _leftWasHeld = leftHeld;
            _rightWasHeld = rightHeld;

            float dt = Time.fixedDeltaTime;
            Apply(leftOar, dt, leftHeld);
            Apply(rightOar, dt, rightHeld);
        }

        private void Apply(BoatOar oar, float dt, bool held)
        {
            if (oar == null) return;
            oar.Tick(dt, held);
            if (oar.CurrentForce <= 0f) return;

            _body.AddForceAtPosition(-transform.forward * oar.CurrentForce, ThrustPoint(oar), ForceMode.Force);
        }

        private Vector3 ThrustPoint(BoatOar oar)
        {
            Vector3 point = oar.transform.position;
            if (applyAtCenterOfMassHeight) point.y = _body.worldCenterOfMass.y;
            return point;
        }

        private void RefreshRower()
        {
            GameObject occupant = seat != null ? seat.Occupant : null;
            if (occupant != _cachedOccupant)
            {
                _cachedOccupant = occupant;
                _input = occupant != null ? occupant.GetComponent<PlayerInputReader>() : null;
                _seatController = occupant != null ? occupant.GetComponent<PlayerSeatController>() : null;
                // Rower changed (sat down / stood up): oars back to rest.
                if (leftOar != null) leftOar.ResetStroke();
                if (rightOar != null) rightOar.ResetStroke();
            }

            HasRower = _input != null && _input.isActiveAndEnabled
                       && (_seatController == null || _seatController.IsSeated);
        }
    }
}
