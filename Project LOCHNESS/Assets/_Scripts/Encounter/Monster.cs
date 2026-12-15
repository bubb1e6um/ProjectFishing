using System;
using System.Collections;
using Lochness.Events;
using Lochness.Story;
using UnityEngine;

namespace Lochness.Encounter
{
    /// <summary>
    /// The lake monster.
    /// Hidden until <see cref="appearEvent"/>: then placed <see cref="distance"/> m from the player (the main camera)
    /// in the direction they look — on the water (<see cref="LakeSpawn"/>: if that spot is land it turns aside until
    /// it finds water) — and rises out of the water over <see cref="riseDuration"/>, then raises
    /// <see cref="appearedEvent"/> and swims straight at the player. It always turns to face the player.
    /// Each <see cref="Hit"/> flashes it and raises <see cref="hitEvent"/>; after <see cref="health"/> hits it raises
    /// <see cref="killedEvent"/>. If it gets within <see cref="reachDistance"/> m of the player it raises
    /// <see cref="reachedEvent"/> (the end, shots or not).
    /// Optionally it dives on <see cref="diveEvent"/> (the first click of the empty revolver; with
    /// <see cref="diveOnlyWhenAimed"/> only when aimed within <see cref="diveAimAngle"/>° of it); no hits count under
    /// water. It comes back up <see cref="resurfaceDelay"/> s after <see cref="resurfaceEvent"/> (the revolver is
    /// loaded), again <see cref="distance"/> m from the player, and swims at them again.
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
        [Tooltip("Distance (m) from the player it appears (and comes back up) at. Mind the fog (exp² 0.059).")]
        [SerializeField, Min(0f)] private float distance = LakeSpawn.DefaultDistance;
        [Tooltip("Where it appears relative to the player's look (degrees, + = right, 0 = straight ahead).")]
        [SerializeField, Range(-180f, 180f)] private float appearYaw;
        [Tooltip("Optional: the first time, appear in the direction where this shape (the hump coming at the boat) " +
                 "went under, still Distance m from the player. Empty = where the player looks.")]
        [SerializeField] private SubmergedShape followShape;
        [Tooltip("Radius (m) of water it needs around itself (checked against the shore).")]
        [SerializeField, Min(0f)] private float footprint = 3f;
        [Tooltip("World height of the water surface (the monster's base).")]
        [SerializeField] private float waterY;
        [Tooltip("How deep (m) the body starts under the water.")]
        [SerializeField, Min(0f)] private float sinkDepth = 6f;
        [Tooltip("Seconds to rise out of the water.")]
        [SerializeField, Min(0.01f)] private float riseDuration = 2.5f;
        [Tooltip("Raised when it starts rising the first time (e.g. the surfacing sound).")]
        [SerializeField] private GameEvent risingEvent;
        [Tooltip("How fast (degrees/s) it turns to keep facing the player.")]
        [SerializeField, Min(0f)] private float turnSpeed = 90f;
        [Tooltip("Idle sway amplitude (degrees) once it has risen.")]
        [SerializeField, Min(0f)] private float swayAngle = 3f;
        [Tooltip("Idle sway frequency (Hz).")]
        [SerializeField, Min(0f)] private float swayFrequency = 0.35f;

        [Header("Dive and come back (optional)")]
        [Tooltip("Dive under the water when this event is raised (once).")]
        [SerializeField] private GameEvent diveEvent;
        [Tooltip("Dive only if the player aims at the monster (otherwise on any click).")]
        [SerializeField] private bool diveOnlyWhenAimed;
        [Tooltip("With 'Dive Only When Aimed': the shot counts as 'at the monster' within this angle (degrees).")]
        [SerializeField, Range(1f, 90f)] private float diveAimAngle = 20f;
        [Tooltip("Seconds to sink.")]
        [SerializeField, Min(0.01f)] private float diveDuration = 1.2f;
        [Tooltip("Come back up after this event is raised (after diving).")]
        [SerializeField] private GameEvent resurfaceEvent;
        [Tooltip("Seconds between the event and starting to rise again.")]
        [SerializeField, Min(0f)] private float resurfaceDelay = 5f;
        [Tooltip("Raised when it starts rising again.")]
        [SerializeField] private GameEvent resurfacedEvent;

        [Header("Approach")]
        [Tooltip("Speed (m/s) it swims straight at the player once it is up.")]
        [SerializeField, Min(0f)] private float approachSpeed = 1f;
        [Tooltip("Within this distance (m) of the player it has got them: Reached Event, the end.")]
        [SerializeField, Min(0f)] private float reachDistance = 2f;
        [Tooltip("Raised when it gets to the player (e.g. MonsterKilled: the white flash and the next scene).")]
        [SerializeField] private GameEvent reachedEvent;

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
        private float _resurfaceAt; // Time.time it may start rising again
        private bool _approaching;
        private bool _reached;

        public bool HasAppeared { get; private set; }
        public bool IsDead => _hp <= 0 || _reached;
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

        /// <summary>Places the monster in front of the player and lets it rise out of the water (once).</summary>
        public void Appear()
        {
            if (HasAppeared) return;
            HasAppeared = true;
            PlaceNearPlayer(followShape != null && followShape.HasPlayed ? followShape.EndPoint : (Vector3?)null);
            body.localPosition = _bodyRestPosition + Vector3.down * sinkDepth;
            body.gameObject.SetActive(true);
            if (risingEvent != null) risingEvent.Raise();
            StartCoroutine(Rise(first: true));
        }

        /// <summary>
        /// <see cref="distance"/> m from the player, on the water, facing them: towards <paramref name="towards"/>
        /// if given, otherwise where they look (turned by <see cref="appearYaw"/>).
        /// </summary>
        private void PlaceNearPlayer(Vector3? towards = null)
        {
            if (!LakeSpawn.TryGetViewer(out _, out Vector3 eye, out Vector3 forward)) return;
            Vector3 baseDir = LakeSpawn.Rotate(forward, appearYaw);
            if (towards.HasValue)
            {
                Vector3 d = LakeSpawn.Flat(towards.Value - eye);
                if (d.sqrMagnitude > 1f) baseDir = d.normalized;
            }
            LakeSpawn.TryFindPoint(eye, baseDir, distance, waterY, footprint, out Vector3 pos, out Vector3 dir);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-dir, Vector3.up));
        }

        private void OnDiveEvent(int _)
        {
            if (!HasAppeared || IsDead || _dived) return;
            if (diveOnlyWhenAimed && !IsAimedAt()) return;
            _dived = true;
            StartCoroutine(Dive());
        }

        /// <summary>The player looks (shoots) at the monster: within <see cref="diveAimAngle"/>° of its body.</summary>
        private bool IsAimedAt()
        {
            Camera cam = Camera.main;
            if (cam == null) return true;
            Vector3 target = body.position;
            if (_renderers.Length > 0)
            {
                Bounds b = _renderers[0].bounds;
                for (int i = 1; i < _renderers.Length; i++) b.Encapsulate(_renderers[i].bounds);
                target = b.center;
            }
            Transform eye = cam.transform;
            return Vector3.Angle(eye.forward, target - eye.position) <= diveAimAngle;
        }

        private IEnumerator Dive()
        {
            while (!_risen) yield return null; // still coming up: dive right after
            _underwater = true;
            _risen = false;
            _approaching = false;
            Vector3 from = body.localPosition;
            for (float t = 0f; t < diveDuration; t += Time.deltaTime)
            {
                float u = t / diveDuration;
                body.localPosition = from + Vector3.down * (sinkDepth * u * u); // ease-in: slow, then gone
                yield return null;
            }
            body.gameObject.SetActive(false);
            if (_comeBack) Invoke(nameof(Resurface), Mathf.Max(0f, _resurfaceAt - Time.time));
        }

        private void OnResurfaceEvent(int _)
        {
            if (!_dived || _comeBack) return;
            _comeBack = true;
            // Counted from the moment of the event (the revolver is loaded), not from the end of the dive.
            _resurfaceAt = Time.time + resurfaceDelay;
            if (_underwater && !body.gameObject.activeSelf) Invoke(nameof(Resurface), resurfaceDelay);
        }

        /// <summary>Back up, <see cref="distance"/> m from the player, then towards them.</summary>
        private void Resurface()
        {
            if (IsDead) return;
            PlaceNearPlayer();
            body.localPosition = _bodyRestPosition + Vector3.down * sinkDepth;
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
            _underwater = false;
            _approaching = true; // straight at the player
            if (!first) yield break;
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

            if (!IsDead && body.gameObject.activeSelf && LakeSpawn.TryGetViewer(out _, out Vector3 eye, out _))
            {
                Vector3 toPlayer = LakeSpawn.Flat(eye - transform.position);
                if (toPlayer.sqrMagnitude > 1e-4f)
                {
                    // Keep facing the player (it never stands sideways to them).
                    Quaternion look = Quaternion.LookRotation(toPlayer, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);

                    if (_approaching)
                    {
                        float left = toPlayer.magnitude - reachDistance;
                        if (left > 0f)
                            transform.position += toPlayer.normalized * Mathf.Min(left, approachSpeed * Time.deltaTime);
                        else Reach();
                    }
                }
            }

            if (_risen)
            {
                _swayTime += Time.deltaTime;
                float sway = swayAngle * Mathf.Sin(_swayTime * swayFrequency * 2f * Mathf.PI);
                // −X tilts the top away from the player (it faces the player along +Z).
                body.localRotation = _bodyRestRotation * Quaternion.Euler(-jolt, 0f, sway);
            }
        }

        /// <summary>It got to the player: the end, however many shots hit it.</summary>
        private void Reach()
        {
            _approaching = false;
            _reached = true;
            if (reachedEvent != null) reachedEvent.Raise();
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
