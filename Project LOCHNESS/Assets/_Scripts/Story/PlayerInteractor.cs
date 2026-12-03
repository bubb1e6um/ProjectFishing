using Lochness.Player;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// On the Player: finds the <see cref="Interactable"/> under the crosshair (sphere cast from the eyes) and
    /// uses it on E. <see cref="Aimed"/> drives <see cref="InteractPromptUI"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerInteractor : MonoBehaviour
    {
        [Tooltip("How far (m) from the eyes the player can reach.")]
        [SerializeField, Min(0.1f)] private float reach = 2.5f;
        [Tooltip("Radius (m) of the aiming sphere cast, so small things are easy to hit.")]
        [SerializeField, Min(0f)] private float aimRadius = 0.1f;

        private PlayerInputReader _input;
        private Transform _eye;
        private int _mask;
        private Collider _lastCollider;
        private Interactable _lastInteractable;

        /// <summary>The usable interactable being looked at, or null.</summary>
        public Interactable Aimed { get; private set; }

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            PlayerLook look = GetComponent<PlayerLook>();
            _eye = look != null && look.CameraTarget != null ? look.CameraTarget : transform;
            _mask = ~LayerMask.GetMask("Player", "PlayerBlocker", "Hook", "Water", "Ignore Raycast", "ViewModel");
        }

        private void Update()
        {
            Aimed = Interactable.All.Count > 0 && !_input.IsInputBlocked ? FindAimed() : null;
            if (Aimed != null && _input.InteractPressed) Aimed.Use();
        }

        private Interactable FindAimed()
        {
            if (!Physics.SphereCast(_eye.position, aimRadius, _eye.forward, out RaycastHit hit, reach, _mask,
                    QueryTriggerInteraction.Collide))
                return null;
            if (hit.collider != _lastCollider)
            {
                _lastCollider = hit.collider;
                _lastInteractable = hit.collider.GetComponentInParent<Interactable>();
            }
            return _lastInteractable != null && _lastInteractable.IsUsable ? _lastInteractable : null;
        }
    }
}
