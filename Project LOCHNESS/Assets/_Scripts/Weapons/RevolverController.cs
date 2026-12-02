using System;
using Lochness.Encounter;
using Lochness.Events;
using Lochness.Fishing;
using Lochness.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Weapons
{
    /// <summary>
    /// The revolver in the player's right hand (child of the camera target).
    /// Locked for most of the game; <see cref="unlockEvent"/> (or <see cref="Unlock"/>) makes it available.
    /// 1 — draw / put away: the fishing rod is stowed first (<see cref="FishingRodController.Stowed"/>), then the
    /// revolver comes up; putting it away brings the rod back. Works standing and seated.
    /// LMB while drawn — fire: hitscan from the screen centre, <see cref="Monster.Hit"/> on a monster, recoil of the
    /// model (back + muzzle up, springs) and of the camera (<see cref="PlayerLook.AddRecoil"/>), muzzle light flash.
    /// Empty — the hammer clicks on an empty chamber (small kick, <see cref="dryFireEvent"/>).
    /// E while aiming at an <see cref="AmmoSource"/> (the backpack) and not full — loaded at once.
    /// Effects are placeholders; reference for the future: the shots in Buckshot Roulette (heavy kick,
    /// flash, camera shake, sound, smoke).
    /// </summary>
    // After PlayerLook (-100) and the rod (50): aims with this frame's camera.
    [DefaultExecutionOrder(60)]
    public class RevolverController : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("Moved and rotated for equip and recoil; its origin is the hand (grip). The model is its child.")]
        [SerializeField] private Transform pivot;
        [Tooltip("Muzzle point (shot origin for effects).")]
        [SerializeField] private Transform muzzle;
        [Tooltip("Light flashed at the muzzle on a shot. Optional.")]
        [SerializeField] private Light muzzleLight;
        [Tooltip("Crosshair shown while the revolver is ready. Optional.")]
        [SerializeField] private Graphic crosshair;

        [Header("Availability")]
        [Tooltip("Available from the start (otherwise only after Unlock Event / Unlock()).")]
        [SerializeField] private bool startUnlocked;
        [Tooltip("Raising this event makes the revolver available.")]
        [SerializeField] private GameEvent unlockEvent;

        [Header("Ammo")]
        [Tooltip("Rounds in the cylinder.")]
        [SerializeField, Min(1)] private int capacity = 6;
        [Tooltip("Rounds loaded at the start.")]
        [SerializeField, Min(0)] private int rounds;
        [Tooltip("How far (m) from the eyes the player can reach the ammo (backpack).")]
        [SerializeField, Min(0.1f)] private float ammoReach = 2.5f;
        [Tooltip("Radius (m) of the aiming sphere cast for the ammo.")]
        [SerializeField, Min(0f)] private float ammoAimRadius = 0.12f;

        [Header("Equip")]
        [Tooltip("Seconds to raise / lower the revolver.")]
        [SerializeField, Min(0.01f)] private float equipDuration = 0.35f;
        [Tooltip("Pivot offset when fully lowered (local, m).")]
        [SerializeField] private Vector3 hiddenOffset = new(0f, -0.3f, -0.1f);
        [Tooltip("Muzzle-down tilt when fully lowered (degrees).")]
        [SerializeField] private float hiddenPitch = 50f;

        [Header("Shooting")]
        [Tooltip("Seconds between shots (cocking the hammer).")]
        [SerializeField, Min(0f)] private float fireInterval = 0.6f;
        [Tooltip("Seconds between clicks on an empty cylinder.")]
        [SerializeField, Min(0f)] private float dryFireInterval = 0.35f;
        [Tooltip("Max shot distance (m).")]
        [SerializeField, Min(1f)] private float range = 150f;

        [Header("Recoil")]
        [Tooltip("Muzzle flip of the model (degrees, peak).")]
        [SerializeField] private float kickPitch = 24f;
        [Tooltip("How far the model jumps back towards the player (m, peak).")]
        [SerializeField] private float kickBack = 0.09f;
        [Tooltip("Spring frequency (Hz) of the model recoil.")]
        [SerializeField, Min(0.1f)] private float kickFrequency = 3.5f;
        [Tooltip("Spring damping of the model recoil (< 1 = settles with a little wobble).")]
        [SerializeField, Range(0.1f, 1f)] private float kickDamping = 0.55f;
        [Tooltip("Camera kick up (degrees, peak).")]
        [SerializeField] private float cameraKick = 4.5f;
        [Tooltip("Random sideways camera kick (± degrees, peak).")]
        [SerializeField] private float cameraKickYaw = 0.8f;
        [Tooltip("Muzzle flip of the dry fire click (degrees).")]
        [SerializeField] private float dryKickPitch = 4f;
        [Tooltip("Seconds the muzzle light stays on.")]
        [SerializeField, Min(0f)] private float muzzleFlashTime = 0.05f;

        [Header("Events (optional)")]
        [SerializeField] private GameEvent drawnEvent;
        [SerializeField] private GameEvent firedEvent;
        [SerializeField] private GameEvent dryFireEvent;
        [SerializeField] private GameEvent loadedEvent;

        private PlayerInputReader _input;
        private PlayerLook _look;
        private PlayerSeatController _seat;
        private FishingRodController _rod;
        private Transform _eye;
        private int _aimMask;
        private Collider _lastAimCollider;
        private AmmoSource _lastAimSource;

        private bool _unlocked;
        private bool _wantDrawn;
        private float _equip; // 0 = put away, 1 = in hand
        private bool _shown;
        private float _cooldown;
        private float _flashTimer;
        private SpringFloat _kickPitch;
        private SpringFloat _kickBack;

        public bool Unlocked => _unlocked;
        /// <summary>The player wants it in hand (it may still be coming up).</summary>
        public bool IsDrawn => _wantDrawn;
        /// <summary>Fully up and able to fire.</summary>
        public bool IsReady => _wantDrawn && _equip >= 1f;
        public int Rounds => rounds;
        public int Capacity => capacity;
        /// <summary>The ammo source the player is aiming at while it can be loaded (null otherwise).</summary>
        public AmmoSource AimedAmmo { get; private set; }

        /// <summary>A shot was fired (true = hit a monster).</summary>
        public event Action<bool> Fired;
        public event Action DryFired;
        public event Action Loaded;

        private void Awake()
        {
            _input = GetComponentInParent<PlayerInputReader>();
            _look = GetComponentInParent<PlayerLook>();
            _seat = GetComponentInParent<PlayerSeatController>();
            Transform player = _input != null ? _input.transform : transform.root;
            _rod = player.GetComponentInChildren<FishingRodController>(true);
            _eye = _look != null && _look.CameraTarget != null ? _look.CameraTarget : transform.parent;
            _aimMask = ~LayerMask.GetMask("Player", "PlayerBlocker", "Hook", "Water", "Ignore Raycast", "ViewModel");
            _unlocked = startUnlocked;
            rounds = Mathf.Clamp(rounds, 0, capacity);
            if (pivot == null) Debug.LogError($"{nameof(RevolverController)}: pivot is not assigned.", this);
            if (muzzleLight != null) muzzleLight.enabled = false;
            if (crosshair != null) crosshair.enabled = false;
            SetShown(false);
            ApplyPose();
        }

        private void OnEnable()
        {
            if (unlockEvent != null) unlockEvent.Raised += OnUnlockEvent;
        }

        private void OnDisable()
        {
            if (unlockEvent != null) unlockEvent.Raised -= OnUnlockEvent;
            if (_rod != null) _rod.Stowed = false;
        }

        private void OnUnlockEvent(int _) => Unlock();

        /// <summary>Makes the revolver available (1 draws it).</summary>
        public void Unlock() => _unlocked = true;

        /// <summary>Loads up to <paramref name="amount"/> rounds (default: full). Returns how many went in.</summary>
        public int Load(int amount = int.MaxValue)
        {
            int added = Mathf.Clamp(amount, 0, capacity - rounds);
            if (added <= 0) return 0;
            rounds += added;
            Loaded?.Invoke();
            if (loadedEvent != null) loadedEvent.Raise(added);
            return added;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_unlocked && _input != null && _input.EquipWeaponPressed) SetDrawn(!_wantDrawn);

            UpdateEquip(dt);
            if (_cooldown > 0f) _cooldown -= dt;

            AimedAmmo = null;
            if (IsReady && _input != null)
            {
                bool busy = _seat != null && _seat.IsTransitioning;
                if (!busy && _input.CastPressed && _cooldown <= 0f)
                {
                    if (rounds > 0) Fire();
                    else DryFire();
                }

                if (rounds < capacity && AmmoSource.All.Count > 0)
                {
                    AimedAmmo = FindAimedAmmo();
                    if (AimedAmmo != null && _input.InteractPressed)
                    {
                        Load();
                        AimedAmmo = null;
                    }
                }
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
            }

            StepSprings(dt);
            ApplyPose();
            if (crosshair != null && crosshair.enabled != IsReady) crosshair.enabled = IsReady;
        }

        // ------------------------------------------------------------------ equip

        private void SetDrawn(bool drawn)
        {
            if (_wantDrawn == drawn) return;
            _wantDrawn = drawn;
            if (drawn && drawnEvent != null) drawnEvent.Raise();
        }

        private void UpdateEquip(float dt)
        {
            // The rod stays stowed while the revolver is in hand or on its way.
            if (_rod != null) _rod.Stowed = _wantDrawn || _equip > 0f;

            float target = _wantDrawn ? 1f : 0f;
            // Draw only once the rod is out of the hands.
            if (_wantDrawn && _rod != null && _rod.IsVisible) target = _equip;

            _equip = Mathf.MoveTowards(_equip, target, dt / equipDuration);
            SetShown(_equip > 0f);
        }

        private void SetShown(bool shown)
        {
            if (_shown == shown && pivot != null && pivot.gameObject.activeSelf == shown) return;
            _shown = shown;
            if (pivot != null) pivot.gameObject.SetActive(shown);
            if (!shown)
            {
                _kickPitch.Reset(0f);
                _kickBack.Reset(0f);
                if (muzzleLight != null) muzzleLight.enabled = false;
            }
        }

        // ------------------------------------------------------------------ shooting

        private void Fire()
        {
            rounds--;
            _cooldown = fireInterval;

            bool hitMonster = false;
            if (_eye != null && Physics.Raycast(_eye.position, _eye.forward, out RaycastHit hit, range, _aimMask,
                    QueryTriggerInteraction.Ignore))
            {
                Monster monster = hit.collider.GetComponentInParent<Monster>();
                if (monster != null) hitMonster = monster.Hit(hit.point);
            }

            Kick(kickPitch, kickBack);
            if (_look != null) _look.AddRecoil(cameraKick, UnityEngine.Random.Range(-cameraKickYaw, cameraKickYaw));
            if (muzzleLight != null && muzzleFlashTime > 0f)
            {
                muzzleLight.enabled = true;
                _flashTimer = muzzleFlashTime;
            }

            Fired?.Invoke(hitMonster);
            if (firedEvent != null) firedEvent.Raise();
        }

        private void DryFire()
        {
            _cooldown = dryFireInterval;
            Kick(dryKickPitch, 0f);
            DryFired?.Invoke();
            if (dryFireEvent != null) dryFireEvent.Raise();
        }

        private void Kick(float pitch, float back)
        {
            // Velocity impulse on a spring at rest: for damping ≈ 1 the peak is v0 / (ω·e).
            float w = 2f * Mathf.PI * kickFrequency;
            const float e = 2.7182818f;
            _kickPitch.Velocity += pitch * w * e;
            _kickBack.Velocity += back * w * e;
        }

        private void StepSprings(float dt)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _kickPitch.Step(0f, kickFrequency, kickDamping, h);
                _kickBack.Step(0f, kickFrequency, kickDamping, h);
            }
        }

        private void ApplyPose()
        {
            if (pivot == null) return;
            float e = _equip * _equip * (3f - 2f * _equip);
            Vector3 pos = Vector3.Lerp(hiddenOffset, Vector3.zero, e) + new Vector3(0f, 0f, -_kickBack.Value);
            float pitch = Mathf.Lerp(hiddenPitch, 0f, e) - _kickPitch.Value; // −X = muzzle up
            pivot.SetLocalPositionAndRotation(pos, Quaternion.Euler(pitch, 0f, 0f));
        }

        private AmmoSource FindAimedAmmo()
        {
            if (_eye == null) return null;
            if (!Physics.SphereCast(_eye.position, ammoAimRadius, _eye.forward, out RaycastHit hit, ammoReach,
                    _aimMask, QueryTriggerInteraction.Collide))
                return null;
            if (hit.collider != _lastAimCollider)
            {
                _lastAimCollider = hit.collider;
                _lastAimSource = hit.collider.GetComponentInParent<AmmoSource>();
            }
            return _lastAimSource != null && _lastAimSource.isActiveAndEnabled ? _lastAimSource : null;
        }
    }
}
