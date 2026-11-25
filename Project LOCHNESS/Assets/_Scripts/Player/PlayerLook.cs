using UnityEngine;

namespace Lochness.Player
{
    /// <summary>
    /// First-person look: yaws the player body and pitches the camera target.
    /// The Cinemachine camera follows <see cref="cameraTarget"/> and copies its rotation.
    ///
    /// Yaw is stored relative to the player's parent (world when unparented, the seat when seated),
    /// so it can be limited around a reference direction and animated by other components.
    /// </summary>
    // Runs before CinemachineBrain (order 0) so the camera never lags the target by a frame —
    // otherwise anything parented to the camera target (the rod) visibly jitters while turning.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] private Transform cameraTarget;

        [Header("Sensitivity")]
        [Tooltip("Degrees per pixel of mouse movement.")]
        [SerializeField] private float mouseSensitivity = 0.1f;
        [Tooltip("Degrees per second at full stick deflection.")]
        [SerializeField] private float gamepadSensitivity = 150f;
        [SerializeField] private bool invertY;

        [Header("Limits")]
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Header("Cursor")]
        [SerializeField] private bool lockCursor = true;

        private PlayerInputReader _input;
        private float _yaw;
        private float _pitch;
        private float _yawLimit = -1f; // < 0 = unlimited

        public Transform CameraTarget => cameraTarget;

        /// <summary>When false, look input is ignored (e.g. while a camera transition is playing).</summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>Yaw in degrees relative to the parent transform.</summary>
        public float Yaw => _yaw;
        public float Pitch => _pitch;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            if (cameraTarget == null)
                Debug.LogError($"{nameof(PlayerLook)}: camera target is not assigned.", this);
            SyncFromTransform();
        }

        private void OnEnable()
        {
            if (lockCursor) SetCursorLocked(true);
        }

        private void OnDisable() => SetCursorLocked(false);

        private void LateUpdate()
        {
            if (cameraTarget == null) return;

            if (InputEnabled)
            {
                Vector2 look = _input.Look;
                // Mouse delta is already per-frame; stick input is a rate and needs deltaTime.
                look *= _input.LookIsMouse ? mouseSensitivity : gamepadSensitivity * Time.deltaTime;

                _yaw += look.x;
                _pitch += invertY ? look.y : -look.y;
            }

            Apply();
        }

        /// <summary>Sets yaw (relative to parent) and pitch directly. Limits are applied.</summary>
        public void SetAngles(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = pitch;
            Apply();
        }

        /// <summary>Limits yaw to ±<paramref name="limit"/> degrees around the parent's forward.</summary>
        public void SetYawLimit(float limit) => _yawLimit = limit;
        public void ClearYawLimit() => _yawLimit = -1f;

        /// <summary>Re-reads yaw from the current local rotation, e.g. after re-parenting.</summary>
        public void SyncFromTransform()
        {
            _yaw = Mathf.DeltaAngle(0f, transform.localEulerAngles.y);
            if (cameraTarget != null)
                _pitch = Mathf.DeltaAngle(0f, cameraTarget.localEulerAngles.x);
        }

        private void Apply()
        {
            _yaw = _yawLimit >= 0f
                ? Mathf.Clamp(Mathf.DeltaAngle(0f, _yaw), -_yawLimit, _yawLimit)
                : Mathf.Repeat(_yaw + 180f, 360f) - 180f;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraTarget != null)
                cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && lockCursor && enabled) SetCursorLocked(true);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
