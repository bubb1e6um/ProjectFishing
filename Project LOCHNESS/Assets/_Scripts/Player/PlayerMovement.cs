using UnityEngine;

namespace Lochness.Player
{
    /// <summary>
    /// Ground movement for the player via CharacterController: walk, sprint, jump, gravity.
    /// Movement is relative to the player's yaw (set by PlayerLook).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Speed")]
        [SerializeField] private float walkSpeed = 3f;
        [SerializeField] private float sprintSpeed = 5.5f;
        [Tooltip("How fast the speed reaches its target (units/s²).")]
        [SerializeField] private float acceleration = 20f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpHeight = 1f;
        [SerializeField] private float gravity = -15f;
        [Tooltip("Small downward force that keeps the controller grounded on slopes.")]
        [SerializeField] private float groundedStickForce = -2f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;

        public bool IsGrounded => _controller.isGrounded;
        public Vector3 Velocity => _horizontalVelocity + Vector3.up * _verticalVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
        }

        // Disabled while seated; start from rest when walking resumes.
        private void OnEnable() => ResetVelocity();

        public void ResetVelocity()
        {
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Horizontal
            Vector2 move = Vector2.ClampMagnitude(_input.Move, 1f);
            float targetSpeed = _input.SprintHeld ? sprintSpeed : walkSpeed;
            Vector3 wishDir = transform.right * move.x + transform.forward * move.y;
            Vector3 targetVelocity = wishDir * targetSpeed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, acceleration * dt);

            // Vertical
            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f)
                    _verticalVelocity = groundedStickForce;

                if (_input.JumpPressed)
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * dt;

            CollisionFlags flags = _controller.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * dt);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
                _verticalVelocity = 0f;
        }
    }
}
