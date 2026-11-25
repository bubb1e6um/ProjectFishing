using System.Collections.Generic;
using UnityEngine;

namespace Lochness.Boat
{
    /// <summary>
    /// A place the player can sit. The transform marks the seat surface; its forward (blue axis)
    /// is the direction the player faces when seated. Parent it to the boat so it moves with it.
    /// </summary>
    public class BoatSeat : MonoBehaviour
    {
        private static readonly List<BoatSeat> s_all = new();
        public static IReadOnlyList<BoatSeat> All => s_all;

        [Tooltip("Camera height above the seat surface while seated.")]
        [SerializeField] private float eyeHeight = 0.8f;
        [Tooltip("How far left/right the player can turn their head while seated (degrees).")]
        [SerializeField] private float yawLimit = 120f;
        [Tooltip("Max horizontal distance from the seat at which the player can sit down.")]
        [SerializeField] private float interactRadius = 1.5f;
        [Tooltip("Where the player's feet go when standing up. Empty = right at the seat.")]
        [SerializeField] private Transform standUpPoint;
        [Tooltip("Standing up is only allowed while the stand-up point moves slower than this (m/s). " +
                 "The character controller isn't carried by a moving boat yet.")]
        [SerializeField, Min(0f)] private float maxStandUpSpeed = 0.3f;

        private Rigidbody _body;

        public float EyeHeight => eyeHeight;
        public float YawLimit => yawLimit;
        public float InteractRadius => interactRadius;
        public Vector3 StandUpPosition => standUpPoint != null ? standUpPoint.position : transform.position;

        public GameObject Occupant { get; private set; }
        public bool IsFree => Occupant == null;

        /// <summary>Speed of the stand-up point (m/s): the boat's velocity there, 0 for a static seat.</summary>
        public float StandUpPointSpeed => _body != null ? _body.GetPointVelocity(StandUpPosition).magnitude : 0f;
        /// <summary>False while the boat is moving faster than maxStandUpSpeed.</summary>
        public bool CanStandUp => StandUpPointSpeed <= maxStandUpSpeed;

        private void Awake() => _body = GetComponentInParent<Rigidbody>();

        private void OnEnable() => s_all.Add(this);
        private void OnDisable() => s_all.Remove(this);

        public bool TryOccupy(GameObject who)
        {
            if (!IsFree && Occupant != who) return false;
            Occupant = who;
            return true;
        }

        public void Release(GameObject who)
        {
            if (Occupant == who) Occupant = null;
        }

        public bool IsInReach(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= interactRadius * interactRadius;
        }

        private void OnDrawGizmos()
        {
            Vector3 p = transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(p, new Vector3(0.4f, 0.02f, 0.3f));
            Gizmos.DrawLine(p, p + Vector3.up * eyeHeight);
            Gizmos.DrawLine(p + Vector3.up * eyeHeight, p + Vector3.up * eyeHeight + transform.forward * 0.5f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
