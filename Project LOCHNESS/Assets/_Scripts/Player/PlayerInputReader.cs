using UnityEngine;
using UnityEngine.InputSystem;

namespace Lochness.Player
{
    /// <summary>
    /// Reads the "Player" action map from InputSystem_Actions and exposes the values
    /// to the other player components.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Player";

        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _sprint;
        private InputAction _sit;
        private InputAction _attack;
        private InputAction _interact;
        private InputAction _rowLeft;
        private InputAction _rowRight;
        private InputAction _equipWeapon;

        public Vector2 Move => _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 Look => _look != null ? _look.ReadValue<Vector2>() : Vector2.zero;
        public bool JumpPressed => _jump != null && _jump.WasPressedThisFrame();
        public bool SprintHeld => _sprint != null && _sprint.IsPressed();
        public bool SitPressed => _sit != null && _sit.WasPressedThisFrame();
        /// <summary>Left mouse button / gamepad West pressed this frame: start the wind-up, reel in, strike.</summary>
        public bool CastPressed => _attack != null && _attack.WasPressedThisFrame();
        /// <summary>Left mouse button / gamepad West held: winding up; releasing it casts.</summary>
        public bool CastHeld => _attack != null && _attack.IsPressed();
        /// <summary>E / gamepad North pressed this frame: take the fish off the hook.</summary>
        public bool InteractPressed => _interact != null && _interact.WasPressedThisFrame();
        /// <summary>A / left trigger held: row with the left oar (only used while seated).</summary>
        public bool RowLeftHeld => _rowLeft != null && _rowLeft.IsPressed();
        /// <summary>D / right trigger held: row with the right oar (only used while seated).</summary>
        public bool RowRightHeld => _rowRight != null && _rowRight.IsPressed();
        /// <summary>1 / gamepad D-pad up pressed this frame: draw or put away the weapon.</summary>
        public bool EquipWeaponPressed => _equipWeapon != null && _equipWeapon.WasPressedThisFrame();

        /// <summary>True when the last look input came from a mouse (delta in pixels, not per-second).</summary>
        public bool LookIsMouse => _look?.activeControl?.device is Mouse;

        private void Awake()
        {
            if (actions == null)
            {
                Debug.LogError($"{nameof(PlayerInputReader)}: InputActionAsset is not assigned.", this);
                enabled = false;
                return;
            }

            InputActionMap map = actions.FindActionMap(actionMapName, throwIfNotFound: true);
            _move = map.FindAction("Move", true);
            _look = map.FindAction("Look", true);
            _jump = map.FindAction("Jump", true);
            _sprint = map.FindAction("Sprint", true);
            _attack = map.FindAction("Attack", false);
            _sit = map.FindAction("Sit", false);
            _interact = map.FindAction("Interact", false);
            _rowLeft = map.FindAction("RowLeft", false);
            _rowRight = map.FindAction("RowRight", false);
            _equipWeapon = map.FindAction("EquipWeapon", false);
            if (_sit == null)
                Debug.LogWarning($"{nameof(PlayerInputReader)}: action 'Sit' not found in '{actionMapName}'.", this);
        }

        private int _inputBlockers;

        /// <summary>Something (a cutscene, a menu) is holding the controls: every value reads as "not pressed".</summary>
        public bool IsInputBlocked => _inputBlockers > 0;

        /// <summary>Block the player's controls until a matching <see cref="RemoveInputBlocker"/>. Calls are counted.</summary>
        public void AddInputBlocker()
        {
            _inputBlockers++;
            if (_inputBlockers == 1) actions?.FindActionMap(actionMapName)?.Disable();
        }

        public void RemoveInputBlocker()
        {
            if (_inputBlockers == 0) return;
            _inputBlockers--;
            if (_inputBlockers == 0 && isActiveAndEnabled) actions?.FindActionMap(actionMapName)?.Enable();
        }

        private void OnEnable()
        {
            if (_inputBlockers == 0) actions?.FindActionMap(actionMapName)?.Enable();
        }

        private void OnDisable() => actions?.FindActionMap(actionMapName)?.Disable();
    }
}
