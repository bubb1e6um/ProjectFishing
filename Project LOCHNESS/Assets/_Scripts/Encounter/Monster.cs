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
    /// Optionally it dives on <see cref="diveEvent"/> (the empty revolver clicks) — no hits count under water — and
    /// resurfaces <see cref="resurfaceDistance"/> m away on <see cref="resurfaceEvent"/> (the revolver is loaded), then
    /// swims slowly towards the boat, stopping <see cref="closestDistance"/> m from it.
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

        [Header("Dive and come back (optional)")]
        [Tooltip("Dive under the water when this event is raised (once).")]
        [SerializeField] private GameEvent diveEvent;
        [Tooltip("Seconds to sink.")]
        [SerializeField, Min(0.01f)] private float diveDuration = 1.2f;
        [Tooltip("Come back up when this event is raised (after diving).")]
        [SerializeField] private GameEvent resurfaceEvent;
        [Tooltip("Seconds between the event and starting to rise again.")]
        [SerializeField, Min(0f)] private float resurfaceDelay = 1f;
        [Tooltip("Distance (m) from the boat it comes back up at.")]
        [SerializeField, Min(0f)] private float resurfaceDistance = 18f;
        [Tooltip("Speed (m/s) it swims towards the boat after coming back up.")]
        [SerializeField, Min(0f)] private float approachSpeed = 1f;
        [Tooltip("It stops this far (m) from the boat.")]
        [SerializeField, Min(0f)] private float closestDistance = 9f;
        [Tooltip("Raised when it starts rising again.")]
        [SerializeField] private GameEvent resurfacedEvent;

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
        private bool _dived;        // has dived (only once)
        private bool _underwater;   // dived and not back up yet
        private bool _comeBack;     // the resurface event came (maybe while still diving)
        private bool _approaching;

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
            if (diveEvent != null) diveEvent.Raised += OnDiveEvent;
            if (resurfaceEvent != null) resurfaceEvent.Raised += OnResurfaceEvent;
        }

        private void OnDisable()
        {
            if (appearEvent != null) appearEvent.Raised -= OnAppearEvent;
            if (diveEvent != null) diveEvent.Raised -= OnDiveEvent;
            if (resurfaceEvent != null) resurfaceEvent.Raised -= OnResurfaceEvent;
            CancelInvoke(nameof(Appear));
            CancelInvoke(nameof(Resurface));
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
            PlaceAhead(distance);
            body.gameObject.SetActive(true);
            StartCoroutine(Rise(first: true));
        }

        private void PlaceAhead(float dist)
        {
            if (anchor == null) return;
            Vector3 ahead = -anchor.forward;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.forward;
            ahead.Normalize();
            Vector3 pos = anchor.position + ahead * dist;
            pos.y = waterY;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-ahead, Vector3.up));
        }

        private void OnDiveEvent(int _)
        {
            if (!HasAppeared || IsDead || _dived) return;
            _dived = true;
            StartCoroutine(Dive());
        }

        private IEnumerator Dive()
        {
            while (!_risen) yield return null; // still coming up: dive right after
            _underwater = true;
            _risen = false;
            Vector3 from = body.localPosition;
            for (float t = 0f; t < diveDuration; t += Time.deltaTime)
            {
                float u = t / diveDuration;
                body.localPosition = from + Vector3.down * (sinkDepth * u * u); // ease-in: slow, then gone
                yield return null;
            }
            body.gameObject.SetActive(false);
            if (_comeBack) Invoke(nameof(Resurface), resurfaceDelay);
        }

        private void OnResurfaceEvent(int _)
        {
            if (!_dived || _comeBack) return;
            _comeBack = true;
            if (_underwater && !body.gameObject.activeSelf) Invoke(nameof(Resurface), resurfaceDelay);
        }

        /// <summary>Back up, further away, then towards the boat.</summary>
        private void Resurface()
        {
            if (IsDead) return;
            PlaceAhead(resurfaceDistance);
            body.localRotation = _bodyRestRotation;
            body.gameObject.SetActive(true);
            if (resurfacedEvent != null) resurfacedEvent.Raise();
            StartCoroutine(Rise(first: false));
        }

        private IEnumerator Rise(bool first)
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
            if (!first)
            {
                _underwater = false;
                _approaching = true;
                yield break;
            }
            Appeared?.Invoke();
            if (appearedEvent != null) appearedEvent.Raise();
        }

        /// <summary>A shot hit the monster. Returns true if it counted (the monster is visible and alive).</summary>
        public bool Hit(Vector3 point)
        {
            if (!HasAppeared || IsDead || _underwater) return false;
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

            if (_approaching && !IsDead && anchor != null)
            {
                Vector3 toBoat = anchor.position - transform.position;
                toBoat.y = 0f;
                float left = toBoat.magnitude - closestDistance;
                if (left > 0f)
                    transform.position += toBoat.normalized * Mathf.Min(left, approachSpeed * Time.deltaTime);
                else _approaching = false;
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
