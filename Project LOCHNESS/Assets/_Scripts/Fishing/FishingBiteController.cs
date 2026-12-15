using System;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// Bites and catching on top of <see cref="FishingRodController"/>:
    /// hook lands in water → random wait → fish takes the hook, "!" mark fades in over the strike window (LMB)
    /// → hook with the fish is reeled in smoothly
    /// → looking at a <see cref="FishBag"/>, E lowers the rod, the fish goes into the bag and the player's
    /// <see cref="PlayerFishCounter"/>, the rod comes back. With no bag in the scene E works anywhere.
    /// A missed window: the mark vanishes the moment it is fully opaque, the fish is gone, and a new wait starts
    /// with the hook left in the water.
    /// Runs in Update, i.e. before the rod's LateUpdate, so a strike press is consumed here first.
    /// </summary>
    [RequireComponent(typeof(FishingRodController))]
    public class FishingBiteController : MonoBehaviour
    {
        public enum Phase { None, Waiting, Biting, FishOnHook, Taking }

        [Header("Bite")]
        [Tooltip("Shortest wait (seconds) from the hook landing in water to a bite.")]
        [SerializeField, Min(0f)] private float minBiteDelay = 10f;
        [Tooltip("Longest wait (seconds) from the hook landing in water to a bite.")]
        [SerializeField, Min(0f)] private float maxBiteDelay = 25f;
        [Tooltip("Seconds the player has after the mark appears to strike with LMB. The mark fades in over exactly this time and vanishes when it runs out.")]
        [SerializeField, Min(0.05f)] private float strikeWindow = 0.4f;

        [Header("Fish")]
        [Tooltip("Fish prefab; its pivot is the mouth, the body hangs down from it.")]
        [SerializeField] private GameObject fishPrefab;
        [Tooltip("Other kinds of fish (same pivot convention). Each bite picks one of these or the fish prefab at random.")]
        [SerializeField] private GameObject[] fishVariants;
        [Tooltip("Where the fish's mouth sits on the hook (hook local space; the hook bend is at about y = -0.3).")]
        [SerializeField] private Vector3 fishLocalPosition = new(0f, -0.27f, 0.085f);
        [Tooltip("Extra rotation of the fish relative to the hook (degrees).")]
        [SerializeField] private Vector3 fishLocalEuler = Vector3.zero;

        [Header("Bag")]
        [Tooltip("How far (m) from the eyes the player can reach a fish bag.")]
        [SerializeField, Min(0.1f)] private float bagReach = 2.5f;
        [Tooltip("Radius (m) of the aiming sphere cast, so a small bag is easy to hit.")]
        [SerializeField, Min(0f)] private float bagAimRadius = 0.12f;

        [Header("Events (optional)")]
        [Tooltip("Raised when a catch is hooked (successful strike). Drives remarks on each catch.")]
        [SerializeField] private GameEvent hookedEvent;

        [Header("References (found automatically if empty)")]
        [SerializeField] private BiteIndicatorUI indicator;
        [SerializeField] private PlayerFishCounter counter;

        private FishingRodController _rod;
        private PlayerInputReader _input;
        private Transform _eye;
        private int _aimMask;
        private Collider _lastAimCollider;
        private FishBag _lastAimBag;
        private FishBag _targetBag;
        private GameObject _fish;
        private float _timer;
        private GameObject _catchOverride;
        private float _overrideBiteDelay = -1f;
        private bool _onHookIsOverride;

        public Phase CurrentPhase { get; private set; } = Phase.None;
        /// <summary>Seconds left in the current wait / strike window.</summary>
        public float TimeLeft => _timer;
        public bool HasFish => _fish != null;
        /// <summary>The bag the player is looking at while holding a fish that can be put away (null otherwise).</summary>
        public FishBag AimedBag { get; private set; }
        /// <summary>What is on the hook now came from <see cref="SetCatchOverride"/>, not the fish prefab.</summary>
        public bool HasCatchOverrideOnHook => _fish != null && _onHookIsOverride;

        /// <summary>
        /// Next bites bring <paramref name="prefab"/> instead of a fish (until <see cref="ClearCatchOverride"/>).
        /// <paramref name="biteDelay"/> ≥ 0 replaces the random wait for those bites.
        /// </summary>
        public void SetCatchOverride(GameObject prefab, float biteDelay = -1f)
        {
            _catchOverride = prefab;
            _overrideBiteDelay = biteDelay;
            if (CurrentPhase == Phase.Waiting && biteDelay >= 0f) _timer = Mathf.Min(_timer, biteDelay);
        }

        public void ClearCatchOverride()
        {
            _catchOverride = null;
            _overrideBiteDelay = -1f;
        }

        public event Action BiteStarted;
        public event Action FishEscaped;
        public event Action FishHooked;
        public event Action FishTaken;

        private void Awake()
        {
            _rod = GetComponent<FishingRodController>();
            _input = GetComponentInParent<PlayerInputReader>();
            PlayerLook look = GetComponentInParent<PlayerLook>();
            _eye = look != null && look.CameraTarget != null ? look.CameraTarget : transform.parent;
            // Aim through the player, the deck walls, the hook and the water.
            _aimMask = ~LayerMask.GetMask("Player", "PlayerBlocker", "Hook", "Water", "Ignore Raycast", "ViewModel");
            if (counter == null) counter = GetComponentInParent<PlayerFishCounter>();
            if (indicator == null) indicator = FindAnyObjectByType<BiteIndicatorUI>(FindObjectsInactive.Include);
            if (fishPrefab == null) Debug.LogWarning($"{nameof(FishingBiteController)}: fish prefab is not assigned.", this);
        }

        private void OnEnable()
        {
            _rod.StateChanged += OnRodStateChanged;
            _rod.VisibilityChanged += OnRodVisibilityChanged;
        }

        private void OnDisable()
        {
            _rod.StateChanged -= OnRodStateChanged;
            _rod.VisibilityChanged -= OnRodVisibilityChanged;
            if (indicator != null) indicator.Hide(instant: true);
            if (CurrentPhase is Phase.Waiting or Phase.Biting)
            {
                DestroyFish();
                CurrentPhase = Phase.None;
            }
            if (CurrentPhase == Phase.Taking) FinishTake(); // don't leave the rod lowered forever
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    if (!_rod.HookInWater) break; // paused while the hook is (briefly) out of the water
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) StartBite();
                    break;

                case Phase.Biting:
                    if (_input != null && _input.CastPressed)
                    {
                        Strike();
                        break;
                    }
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) Escape();
                    break;

                case Phase.FishOnHook:
                {
                    // Only once the hook has been reeled all the way in.
                    bool ready = _rod.IsEquipped && _rod.State == FishingRodController.RodState.Idle;
                    bool anyBag = FishBag.All.Count > 0;
                    AimedBag = ready && anyBag ? FindAimedBag() : null;
                    // With bags in the scene the fish goes only into the bag being looked at.
                    if (ready && _input != null && _input.InteractPressed && (AimedBag != null || !anyBag))
                        StartTake(AimedBag);
                    break;
                }

                case Phase.Taking:
                    if (!_rod.IsVisible) FinishTake(); // fully lowered
                    break;
            }
        }

        // ------------------------------------------------------------------ rod events

        private void OnRodStateChanged(FishingRodController.RodState state)
        {
            if (CurrentPhase is Phase.FishOnHook or Phase.Taking) return;

            if (state == FishingRodController.RodState.HookLanded && _rod.HookInWater)
            {
                StartWaiting();
            }
            else if (CurrentPhase is Phase.Waiting or Phase.Biting)
            {
                // Reeled in (LMB), seated, or landed on ground: no fish.
                if (indicator != null) indicator.Hide();
                DestroyFish();
                CurrentPhase = Phase.None;
            }
        }

        private void OnRodVisibilityChanged(bool visible)
        {
            // The rod and hook are switched off while lowered (e.g. seated): the fish goes with them.
            if (_fish != null) _fish.SetActive(visible);
        }

        // ------------------------------------------------------------------ phases

        private void StartWaiting()
        {
            float min = Mathf.Min(minBiteDelay, maxBiteDelay);
            float max = Mathf.Max(minBiteDelay, maxBiteDelay);
            _timer = _catchOverride != null && _overrideBiteDelay >= 0f ? _overrideBiteDelay : UnityEngine.Random.Range(min, max);
            CurrentPhase = Phase.Waiting;
        }

        private void StartBite()
        {
            _timer = strikeWindow;
            CurrentPhase = Phase.Biting;
            _rod.FreezeHook(); // the fish holds the hook still, upright
            SpawnFish();
            if (indicator != null) indicator.Show(strikeWindow);
            BiteStarted?.Invoke();
        }

        private void Escape()
        {
            if (indicator != null) indicator.Hide(instant: true); // gone the moment it is fully opaque
            DestroyFish();
            _rod.UnfreezeHook();
            FishEscaped?.Invoke();
            StartWaiting(); // the hook stays in the water: wait for the next one
        }

        private void Strike()
        {
            CurrentPhase = Phase.FishOnHook; // first, so the rod's state change below doesn't cancel us
            if (indicator != null) indicator.Hide(instant: true);
            _rod.CastLocked = true;
            _rod.ReelIn(); // smooth: the fish is lifted out of the water to the rod tip
            FishHooked?.Invoke();
            if (hookedEvent != null) hookedEvent.Raise();
        }

        private void SpawnFish()
        {
            GameObject prefab = _catchOverride != null ? _catchOverride : RandomFish();
            if (prefab == null) return;
            _onHookIsOverride = _catchOverride != null;
            Transform hook = _rod.Hook.transform;
            _fish = Instantiate(prefab, hook);
            _fish.transform.SetLocalPositionAndRotation(fishLocalPosition, Quaternion.Euler(fishLocalEuler));
            _fish.SetActive(_rod.IsVisible);
        }

        private GameObject RandomFish()
        {
            int variants = fishVariants != null ? fishVariants.Length : 0;
            int pick = UnityEngine.Random.Range(0, variants + 1); // 0 = fishPrefab
            GameObject chosen = pick == 0 ? fishPrefab : fishVariants[pick - 1];
            return chosen != null ? chosen : fishPrefab;
        }

        private void DestroyFish()
        {
            if (_fish == null) return;
            Destroy(_fish);
            _fish = null;
        }

        private FishBag FindAimedBag()
        {
            if (_eye == null) return null;
            if (!Physics.SphereCast(_eye.position, bagAimRadius, _eye.forward, out RaycastHit hit, bagReach,
                    _aimMask, QueryTriggerInteraction.Collide))
                return null;
            if (hit.collider != _lastAimCollider)
            {
                _lastAimCollider = hit.collider;
                _lastAimBag = hit.collider.GetComponentInParent<FishBag>();
            }
            return _lastAimBag != null && _lastAimBag.isActiveAndEnabled ? _lastAimBag : null;
        }

        private void StartTake(FishBag bag)
        {
            _targetBag = bag;
            AimedBag = null;
            CurrentPhase = Phase.Taking;
            _rod.ForceLowered = true;
        }

        private void FinishTake()
        {
            if (_fish != null)
            {
                Destroy(_fish);
                _fish = null;
                if (_targetBag != null) _targetBag.Store(1);
                if (counter != null) counter.Add(1);
            }
            _targetBag = null;
            _rod.CastLocked = false;
            _rod.ForceLowered = false; // the rod comes back up on its own
            CurrentPhase = Phase.None;
            FishTaken?.Invoke();
        }
    }
}
