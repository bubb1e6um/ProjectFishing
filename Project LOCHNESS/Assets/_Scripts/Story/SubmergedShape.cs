using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Something big moving in the water (placeholder: a dark hump). On <see cref="triggerEvent"/> it surfaces at
    /// <see cref="from"/>, glides to <see cref="to"/> over <see cref="duration"/> seconds with a slow bob, and then
    /// either sinks (<see cref="sinkAtEnd"/>) or simply vanishes; raises <see cref="finishedEvent"/> at the end.
    /// Positions are in the anchor's (the boat's) space, flattened to the water surface; bow = −Z.
    /// The root stays active (listens to the event); the visible part is <see cref="body"/>.
    /// </summary>
    public class SubmergedShape : MonoBehaviour
    {
        [Tooltip("Visible part (renderers); off until triggered.")]
        [SerializeField] private Transform body;
        [Tooltip("Start when this event is raised (once).")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the start.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("Positions are relative to this transform (the boat). Empty = world space.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Start point in anchor space (y ignored). The boat's bow is −Z, the rower's left is +X.")]
        [SerializeField] private Vector3 from = new(14f, 0f, -18f);
        [Tooltip("End point in anchor space (y ignored).")]
        [SerializeField] private Vector3 to = new(12f, 0f, 14f);
        [Tooltip("Seconds from start to end.")]
        [SerializeField, Min(0.1f)] private float duration = 6f;
        [Tooltip("Height of the water surface.")]
        [SerializeField] private float waterY;
        [Tooltip("How far the top sticks out of the water at most (m).")]
        [SerializeField] private float surfaceHeight;
        [Tooltip("Depth (m) it rises from and sinks to.")]
        [SerializeField, Min(0f)] private float depth = 2.5f;
        [Tooltip("Fraction of the time spent rising at the start / sinking at the end.")]
        [SerializeField, Range(0f, 0.5f)] private float riseFraction = 0.2f;
        [Tooltip("Sink at the end. Off = stay up until the end, then disappear at once.")]
        [SerializeField] private bool sinkAtEnd = true;
        [Tooltip("Bob amplitude (m) and frequency (Hz) while moving.")]
        [SerializeField] private float bobAmplitude = 0.12f;
        [SerializeField] private float bobFrequency = 0.6f;
        [Tooltip("Raised at the end.")]
        [SerializeField] private GameEvent finishedEvent;

        private Vector3 _fromWorld;
        private Vector3 _toWorld;
        private float _t;
        private bool _started;

        private void Awake()
        {
            if (body == null) body = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (body != null) body.gameObject.SetActive(false);
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (_started) return;
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        public void Play()
        {
            if (_started) return;
            _started = true;
            _fromWorld = ToWorld(from);
            _toWorld = ToWorld(to);
            _t = 0f;
            if (body != null) body.gameObject.SetActive(true);
            enabled = true;
            Step();
        }

        private Vector3 ToWorld(Vector3 local)
        {
            if (anchor == null) return new Vector3(local.x, waterY, local.z);
            Vector3 fwd = anchor.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            Quaternion yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            Vector3 p = anchor.position + yaw * new Vector3(local.x, 0f, local.z);
            p.y = waterY;
            return p;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            Step();
            if (_t < duration) return;
            enabled = false;
            if (body != null) body.gameObject.SetActive(false);
            if (finishedEvent != null) finishedEvent.Raise();
        }

        private void Step()
        {
            float u = Mathf.Clamp01(_t / duration);
            Vector3 pos = Vector3.Lerp(_fromWorld, _toWorld, u);

            // 0 → 1 while rising, 1 in the middle, 1 → 0 while sinking.
            float up = riseFraction > 0f ? Mathf.Clamp01(u / riseFraction) : 1f;
            if (sinkAtEnd && riseFraction > 0f) up = Mathf.Min(up, Mathf.Clamp01((1f - u) / riseFraction));
            up = up * up * (3f - 2f * up);
            float bob = bobAmplitude * Mathf.Sin(_t * bobFrequency * 2f * Mathf.PI);
            pos.y = waterY + surfaceHeight - depth * (1f - up) + bob * up;

            Vector3 dir = _toWorld - _fromWorld;
            dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir, Vector3.up) : transform.rotation;
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
