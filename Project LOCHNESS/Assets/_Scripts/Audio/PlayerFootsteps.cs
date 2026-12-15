using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>
    /// Footsteps of the player: a step sound every <see cref="stepDistance"/> metres walked on the ground.
    /// The clip depends on the surface under the feet (<see cref="FootstepSurface"/> on the collider or its
    /// parents; none = grass). Silent while seated (the character controller is off then).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerFootsteps : MonoBehaviour
    {
        [SerializeField] private AudioClip grass;
        [SerializeField] private AudioClip wood;
        [Tooltip("Metres between steps.")]
        [SerializeField, Min(0.2f)] private float stepDistance = 1.7f;
        [SerializeField, Range(0f, 1f)] private float volume = 0.45f;
        [Tooltip("Random pitch spread (±).")]
        [SerializeField, Range(0f, 0.3f)] private float pitchJitter = 0.08f;

        private CharacterController _controller;
        private AudioSource _source;
        private Vector3 _lastPosition;
        private float _walked;
        private int _mask;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            SoundUtil.Make2D(_source);
            _mask = ~LayerMask.GetMask("Player", "PlayerBlocker", "Hook", "Ignore Raycast", "ViewModel");
            _lastPosition = transform.position;
        }

        private void Update()
        {
            Vector3 p = transform.position;
            Vector3 delta = p - _lastPosition;
            _lastPosition = p;
            if (!_controller.enabled || !_controller.isGrounded || transform.parent != null)
            {
                _walked = stepDistance * 0.6f; // the first step comes soon after landing / standing up
                return;
            }
            delta.y = 0f;
            float d = delta.magnitude;
            if (d > 1f) return; // teleported
            _walked += d;
            if (_walked < stepDistance) return;
            _walked = 0f;
            Step();
        }

        private void Step()
        {
            AudioClip clip = grass;
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1.2f, _mask,
                    QueryTriggerInteraction.Ignore))
            {
                var surface = hit.collider.GetComponentInParent<FootstepSurface>();
                if (surface != null && surface.Surface == FootstepSurface.Kind.Wood) clip = wood;
            }
            if (clip == null) return;
            _source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _source.PlayOneShot(clip, volume);
        }
    }
}
