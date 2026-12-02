using System;
using System.Collections;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Encounter
{
    /// <summary>
    /// The lake monster (placeholder: a red capsule with a collider).
    /// Hidden until <see cref="appearEvent"/>: then placed <see cref="distance"/> m ahead of <see cref="anchor"/>'s
    /// bow (the boat), facing it, and rises out of the water over <see cref="riseDuration"/>, then raises
    /// <see cref="appearedEvent"/>. Each <see cref="Hit"/> flashes it and raises <see cref="hitEvent"/>;
    /// after <see cref="health"/> hits it raises <see cref="killedEvent"/>.
    /// The object itself stays active (it listens to events); the visible part is <see cref="body"/>.
    /// </summary>
    public class Monster : MonoBehaviour
    {
        [Tooltip("Visible part with the renderer and collider; inactive until the monster appears.")]
        [SerializeField] private Transform body;

        [Header("Appearance")]
        [Tooltip("Appear when this event is raised. Empty = only via Appear().")]
        [SerializeField] private GameEvent appearEvent;
        [Tooltip("Seconds between the event and the monster starting to rise.")]
        [SerializeField, Min(0f)] private float appearDelay = 0.5f;
        [Tooltip("Place relative to this transform (the boat; its bow is −Z). Empty = stay where it is.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Distance (m) from the anchor, ahead of its bow. Mind the fog (exp² 0.059): at 25 m only ~10% of the colour is left.")]
        [SerializeField, Min(0f)] private float distance = 14f;
        [Tooltip("World height of the water surface (the monster's base).")]
        [SerializeField] private float waterY;
        [Tooltip("How deep (m) the body starts under the water.")]
        [SerializeField, Min(0f)] private float sinkDepth = 6f;
        [Tooltip("Seconds to rise out of the water.")]
        [SerializeField, Min(0.01f)] private float riseDuration = 2.5f;
        [Tooltip("Idle sway amplitude (degrees) once it has risen.")]
        [SerializeField, Min(0f)] private float swayAngle = 3f;
        [Tooltip("Idle sway frequency (Hz).")]
        [SerializeField, Min(0f)] private float swayFrequency = 0.35f;

        [Header("Health")]
        [Tooltip("Hits needed to kill it.")]
        [SerializeField, Min(1)] private int health = 3;
        [Tooltip("Colour flashed on a hit.")]
        [SerializeField] private Color hitColor = Color.white;
        [Tooltip("Seconds of the hit flash and jolt.")]
        [SerializeField, Min(0.01f)] private float hitFlashTime = 0.15f;
        [Tooltip("Jolt backwards on a hit (degrees).")]
        [SerializeField] private float hitJolt = 6f;

        [Header("Events (optional)")]
        [SerializeField] private GameEvent appearedEvent;
        [SerializeField] private GameEvent hitEvent;
        [SerializeField] private GameEvent killedEvent;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Color _baseColor = Color.red;
        private Vector3 _bodyRestPosition;
        private Quaternion _bodyRestRotation;
        private bool _risen;
        private float _hitTimer;
        private float _swayTime;
        private int _hp;

        public bool HasAppeared { get; private set; }
        public bool IsDead => _hp <= 0;
        public int Health => _hp;

        public event Action Appeared;
        public event Action<int> Damaged; // health left
        public event Action Killed;

        private void Awake()
        {
            _hp = health;
            _block = new MaterialPropertyBlock();
            if (body == null) body = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _renderers = body.GetComponentsInChildren<Renderer>(true);
            if (_renderers.Length > 0 && _renderers[0].sharedMaterial != null && _renderers[0].sharedMaterial.HasProperty(BaseColorId))
                _baseColor = _renderers[0].sharedMaterial.GetColor(BaseColorId);
            _bodyRestPosition = body.localPosition;
            _bodyRestRotation = body.localRotation;
            if (body != transform) body.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (appearEvent != null) appearEvent.Raised += OnAppearEvent;
        }

        private void OnDisable()
        {
            if (appearEvent != null) appearEvent.Raised -= OnAppearEvent;
            CancelInvoke(nameof(Appear));
        }

        private void OnAppearEvent(int _)
        {
            if (appearDelay > 0f) Invoke(nameof(Appear), appearDelay);
            else Appear();
        }

        /// <summary>Places the monster ahead of the boat and lets it rise out of the water (once).</summary>
        public void Appear()
        {
            if (HasAppeared) return;
            HasAppeared = true;

            if (anchor != null)
            {
                Vector3 ahead = -anchor.forward;
                ahead.y = 0f;
                if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.forward;
                ahead.Normalize();
                Vector3 pos = anchor.position + ahead * distance;
                pos.y = waterY;
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-ahead, Vector3.up));
            }

            body.gameObject.SetActive(true);
            StartCoroutine(Rise());
        }

        private IEnumerator Rise()
        {
            for (float t = 0f; t < riseDuration; t += Time.deltaTime)
            {
                float u = t / riseDuration;
                u = 1f - (1f - u) * (1f - u); // ease-out: fast out of the water, slows at the top
                body.localPosition = _bodyRestPosition + Vector3.down * (sinkDepth * (1f - u));
                yield return null;
            }
            body.localPosition = _bodyRestPosition;
            _risen = true;
            Appeared?.Invoke();
            if (appearedEvent != null) appearedEvent.Raise();
        }

        /// <summary>A shot hit the monster. Returns true if it counted (the monster is visible and alive).</summary>
        public bool Hit(Vector3 point)
        {
            if (!HasAppeared || IsDead) return false;
            _hp--;
            _hitTimer = hitFlashTime;
            Damaged?.Invoke(_hp);
            if (hitEvent != null) hitEvent.Raise();
            if (_hp <= 0)
            {
                Killed?.Invoke();
                if (killedEvent != null) killedEvent.Raise();
            }
            return true;
        }

        private void Update()
        {
            if (!HasAppeared) return;

            float jolt = 0f;
            if (_hitTimer > 0f)
            {
                _hitTimer -= Time.deltaTime;
                float k = Mathf.Clamp01(_hitTimer / hitFlashTime);
                SetColor(Color.Lerp(_baseColor, hitColor, k));
                jolt = hitJolt * k;
                if (_hitTimer <= 0f) ClearColor();
            }

            if (_risen)
            {
                _swayTime += Time.deltaTime;
                float sway = swayAngle * Mathf.Sin(_swayTime * swayFrequency * 2f * Mathf.PI);
                // −X tilts the top away from the player (it faces the boat along +Z).
                body.localRotation = _bodyRestRotation * Quaternion.Euler(-jolt, 0f, sway);
            }
        }

        private void SetColor(Color c)
        {
            _block.SetColor(BaseColorId, c);
            foreach (Renderer r in _renderers) r.SetPropertyBlock(_block);
        }

        private void ClearColor()
        {
            foreach (Renderer r in _renderers) r.SetPropertyBlock(null);
        }
    }
}
