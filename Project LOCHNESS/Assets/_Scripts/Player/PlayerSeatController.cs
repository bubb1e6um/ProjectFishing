using System;
using System.Collections;
using Lochness.Boat;
using UnityEngine;

namespace Lochness.Player
{
    /// <summary>
    /// Sit / stand on a <see cref="BoatSeat"/> with the Sit action (F).
    /// While seated the player is parented to the seat (so it rides along with the boat),
    /// walking is disabled and head turning is limited around the seat's forward.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(PlayerMovement))]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerSeatController : MonoBehaviour
    {
        [Tooltip("Duration of the sit-down / stand-up camera transition (seconds).")]
        [SerializeField] private float transitionDuration = 0.7f;

        private PlayerInputReader _input;
        private PlayerLook _look;
        private PlayerMovement _movement;
        private CharacterController _controller;

        private Transform _originalParent;
        private float _standingEyeHeight;
        private Coroutine _transition;

        public BoatSeat CurrentSeat { get; private set; }
        public bool IsSeated => CurrentSeat != null && _transition == null;
        public bool IsTransitioning => _transition != null;
        /// <summary>While true, F does nothing: the story keeps the player seated (breakfast, the boat ride).</summary>
        public bool Locked { get; set; }

        /// <summary>Raised once the player has fully sat down.</summary>
        public event Action<BoatSeat> Seated;
        /// <summary>Raised once the player has fully stood up.</summary>
        public event Action<BoatSeat> StoodUp;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _look = GetComponent<PlayerLook>();
            _movement = GetComponent<PlayerMovement>();
            _controller = GetComponent<CharacterController>();
            if (_look.CameraTarget != null)
                _standingEyeHeight = _look.CameraTarget.localPosition.y;
        }

        private void Update()
        {
            if (Locked || _transition != null || !_input.SitPressed) return;

            if (CurrentSeat != null)
            {
                // The boat is moving: standing up on a moving deck isn't supported yet — ignore F.
                if (CurrentSeat.CanStandUp) StandUp();
            }
            else TrySit();
        }

        public bool TrySit()
        {
            if (CurrentSeat != null || _transition != null) return false;

            return TrySit(FindNearestSeat());
        }

        /// <summary>Sits on this seat wherever the player is (scripted: the chair at breakfast, the boat).</summary>
        public bool TrySit(BoatSeat seat)
        {
            if (seat == null || CurrentSeat != null || _transition != null) return false;
            if (!seat.TryOccupy(gameObject)) return false;

            CurrentSeat = seat;
            _transition = StartCoroutine(SitRoutine(seat));
            return true;
        }

        public void StandUp()
        {
            if (CurrentSeat == null || _transition != null) return;
            _transition = StartCoroutine(StandRoutine(CurrentSeat));
        }

        private BoatSeat FindNearestSeat()
        {
            BoatSeat best = null;
            float bestDist = float.MaxValue;
            foreach (BoatSeat seat in BoatSeat.All)
            {
                if (!seat.IsFree || !seat.IsInReach(transform.position)) continue;
                float d = (seat.transform.position - transform.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = seat;
                }
            }
            return best;
        }

        private IEnumerator SitRoutine(BoatSeat seat)
        {
            _movement.enabled = false;
            _controller.enabled = false;
            _look.InputEnabled = false;
            _look.ClearYawLimit();

            _originalParent = transform.parent;
            transform.SetParent(seat.transform, worldPositionStays: true);
            _look.SyncFromTransform(); // yaw is now relative to the seat

            Vector3 fromPos = transform.localPosition;
            float fromYaw = _look.Yaw;
            float fromPitch = _look.Pitch;
            float fromEye = EyeHeight;

            yield return Animate(t =>
            {
                transform.localPosition = Vector3.Lerp(fromPos, Vector3.zero, t);
                _look.SetAngles(Mathf.LerpAngle(fromYaw, 0f, t), Mathf.Lerp(fromPitch, 0f, t));
                EyeHeight = Mathf.Lerp(fromEye, seat.EyeHeight, t);
            });

            _look.SetYawLimit(seat.YawLimit);
            _look.InputEnabled = true;
            _transition = null;
            Seated?.Invoke(seat);
        }

        private IEnumerator StandRoutine(BoatSeat seat)
        {
            _look.InputEnabled = false;

            // Target in seat space, so the motion stays correct if the boat moves meanwhile.
            Vector3 fromPos = transform.localPosition;
            Vector3 toPos = seat.transform.InverseTransformPoint(seat.StandUpPosition);
            float fromEye = EyeHeight;

            yield return Animate(t =>
            {
                transform.localPosition = Vector3.Lerp(fromPos, toPos, t);
                EyeHeight = Mathf.Lerp(fromEye, _standingEyeHeight, t);
            });

            transform.SetParent(_originalParent, worldPositionStays: true);
            _look.ClearYawLimit();
            _look.SyncFromTransform(); // back to world-relative yaw; also removes any boat tilt

            seat.Release(gameObject);
            CurrentSeat = null;

            _controller.enabled = true;
            _movement.enabled = true;
            _look.InputEnabled = true;
            _transition = null;
            StoodUp?.Invoke(seat);
        }

        private IEnumerator Animate(Action<float> step)
        {
            float duration = Mathf.Max(0.01f, transitionDuration);
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                step(Mathf.SmoothStep(0f, 1f, time / duration));
                yield return null;
            }
            step(1f);
        }

        private float EyeHeight
        {
            get => _look.CameraTarget != null ? _look.CameraTarget.localPosition.y : 0f;
            set
            {
                if (_look.CameraTarget == null) return;
                Vector3 p = _look.CameraTarget.localPosition;
                p.y = value;
                _look.CameraTarget.localPosition = p;
            }
        }
    }
}
