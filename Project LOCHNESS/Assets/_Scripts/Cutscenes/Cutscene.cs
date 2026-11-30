using System;
using System.Collections.Generic;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

namespace Lochness.Cutscenes
{
    /// <summary>
    /// A cutscene: a <see cref="PlayableDirector"/> (Timeline) with an id, so quests and events can play it by name.
    /// While it plays the player's input is blocked and the HUD can be hidden.
    /// Play it from code (<see cref="TryPlay"/>), from a quest (start / complete cutscene id)
    /// or from any UnityEvent (<see cref="Play()"/>). Cameras: put a CinemachineCamera with a higher priority
    /// on an Activation track — the brain blends to it and back.
    /// </summary>
    [RequireComponent(typeof(PlayableDirector))]
    public class Cutscene : MonoBehaviour
    {
        [Tooltip("Id used by quests / code to play this cutscene. Defaults to the GameObject name.")]
        [SerializeField] private string id;
        [Tooltip("Disable the player's controls while the cutscene plays.")]
        [SerializeField] private bool blockPlayerInput = true;
        [Tooltip("Hide gameplay HUD (quest text) while the cutscene plays.")]
        [SerializeField] private bool hideHud = true;
        [Tooltip("Play only the first time it is requested.")]
        [SerializeField] private bool playOnce;

        [Header("Events")]
        [Tooltip("Raised when the cutscene ends (can drive quest objectives).")]
        [SerializeField] private GameEvent finishedEvent;
        [SerializeField] private UnityEvent onStarted = new();
        [SerializeField] private UnityEvent onFinished = new();

        private static readonly Dictionary<string, Cutscene> Registry = new();
        private static int _playingCount;
        private static int _hudHiddenCount;

        private PlayableDirector _director;
        private PlayerInputReader _blockedInput;
        private Action _pendingCallback;
        private bool _playedOnce;

        public string Id => string.IsNullOrEmpty(id) ? gameObject.name : id;
        public bool IsPlaying { get; private set; }
        public PlayableDirector Director => _director;

        /// <summary>Any cutscene is playing right now.</summary>
        public static bool IsAnyPlaying => _playingCount > 0;
        /// <summary>A playing cutscene asked to hide the HUD.</summary>
        public static bool IsHudHidden => _hudHiddenCount > 0;
        public static event Action<Cutscene> AnyStarted;
        public static event Action<Cutscene> AnyFinished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registry.Clear();
            _playingCount = _hudHiddenCount = 0;
            AnyStarted = AnyFinished = null;
        }

        /// <summary>Finds a cutscene by id (only enabled ones are registered).</summary>
        public static bool TryGet(string cutsceneId, out Cutscene cutscene) =>
            Registry.TryGetValue(cutsceneId ?? string.Empty, out cutscene) && cutscene != null;

        /// <summary>
        /// Plays the cutscene with this id; <paramref name="onFinished"/> is called when it ends.
        /// If there is no such cutscene (or it is play-once and already played) the callback runs at once and false is returned.
        /// </summary>
        public static bool TryPlay(string cutsceneId, Action onFinished = null)
        {
            if (!string.IsNullOrEmpty(cutsceneId) && TryGet(cutsceneId, out Cutscene c) && c.Play(onFinished))
                return true;
            if (!string.IsNullOrEmpty(cutsceneId))
                Debug.LogWarning($"{nameof(Cutscene)}: cutscene '{cutsceneId}' not found or can't play.");
            onFinished?.Invoke();
            return false;
        }

        private void Awake()
        {
            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.extrapolationMode = DirectorWrapMode.None;
        }

        private void OnEnable()
        {
            if (Registry.TryGetValue(Id, out Cutscene other) && other != null && other != this)
                Debug.LogWarning($"{nameof(Cutscene)}: duplicate id '{Id}' ({other.name} and {name}).", this);
            Registry[Id] = this;
            _director.stopped += OnDirectorStopped;
        }

        private void OnDisable()
        {
            _director.stopped -= OnDirectorStopped;
            if (IsPlaying) Finish();
            if (Registry.TryGetValue(Id, out Cutscene c) && c == this) Registry.Remove(Id);
        }

        /// <summary>Play from a UnityEvent.</summary>
        public void Play() => Play(null);

        /// <summary>Starts the cutscene. False if it is already playing, has no timeline, or is play-once and done.</summary>
        public bool Play(Action onFinished)
        {
            if (IsPlaying || !isActiveAndEnabled || _director.playableAsset == null) return false;
            if (playOnce && _playedOnce) return false;

            _playedOnce = true;
            IsPlaying = true;
            _pendingCallback = onFinished;
            _playingCount++;
            if (hideHud) _hudHiddenCount++;
            if (blockPlayerInput)
            {
                _blockedInput = FindAnyObjectByType<PlayerInputReader>();
                if (_blockedInput != null) _blockedInput.AddInputBlocker();
            }

            onStarted.Invoke();
            AnyStarted?.Invoke(this);
            _director.time = 0;
            _director.Play();
            return true;
        }

        /// <summary>Stops the cutscene early (counts as finished).</summary>
        public void Stop()
        {
            if (IsPlaying) _director.Stop(); // → OnDirectorStopped → Finish
        }

        private void OnDirectorStopped(PlayableDirector _)
        {
            if (IsPlaying) Finish();
        }

        private void Finish()
        {
            IsPlaying = false;
            _playingCount = Mathf.Max(0, _playingCount - 1);
            if (hideHud) _hudHiddenCount = Mathf.Max(0, _hudHiddenCount - 1);
            if (_blockedInput != null)
            {
                _blockedInput.RemoveInputBlocker();
                _blockedInput = null;
            }

            Action callback = _pendingCallback;
            _pendingCallback = null;

            if (finishedEvent != null) finishedEvent.Raise();
            onFinished.Invoke();
            AnyFinished?.Invoke(this);
            callback?.Invoke();
        }
    }
}
