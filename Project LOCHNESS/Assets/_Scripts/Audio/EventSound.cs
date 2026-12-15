using Lochness.Events;
using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>
    /// A sound started by a <see cref="GameEvent"/> (or on start): an ambience, music sting or a one-off scare.
    /// Positional sounds play from this object (or follow <see cref="follow"/>) and get louder as the player
    /// gets closer; non-positional ones play flat. Can fade in, and fade out on <see cref="stopEvent"/>.
    /// </summary>
    public class EventSound : MonoBehaviour
    {
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [SerializeField] private float pitch = 1f;
        [SerializeField] private bool loop;

        [Header("When")]
        [Tooltip("Play when the scene starts.")]
        [SerializeField] private bool playOnStart;
        [Tooltip("Play when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the trigger and the sound.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("Seconds to fade in.")]
        [SerializeField, Min(0f)] private float fadeIn;
        [Tooltip("Fade out and stop when this event is raised.")]
        [SerializeField] private GameEvent stopEvent;
        [SerializeField, Min(0f)] private float fadeOut = 1.5f;
        [Tooltip("Fade out by itself this many seconds after it started. 0 = never.")]
        [SerializeField, Min(0f)] private float stopAfter;

        [Header("Where")]
        [Tooltip("Positional (3D): louder the closer the player is. Off = flat (music, ambience around the player).")]
        [SerializeField] private bool positional = true;
        [SerializeField, Min(0.1f)] private float minDistance = 2f;
        [SerializeField, Min(0.2f)] private float maxDistance = 40f;
        [Tooltip("Follow this transform (e.g. a moving creature). Empty = stay here.")]
        [SerializeField] private Transform follow;

        private AudioSource _source;
        private float _target;
        private float _rate;
        private bool _started;

        public AudioSource Source => _source;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.clip = clip;
            _source.loop = loop;
            _source.pitch = pitch;
            _source.volume = 0f;
            if (positional) SoundUtil.Make3D(_source, minDistance, maxDistance);
            else SoundUtil.Make2D(_source);
        }

        private void OnEnable()
        {
            if (triggerEvent != null) triggerEvent.Raised += OnTrigger;
            if (stopEvent != null) stopEvent.Raised += OnStop;
        }

        private void OnDisable()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnTrigger;
            if (stopEvent != null) stopEvent.Raised -= OnStop;
            CancelInvoke();
        }

        private void Start()
        {
            if (playOnStart) OnTrigger(0);
        }

        private void OnTrigger(int _)
        {
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        private void OnStop(int _) => Stop();

        public void Play()
        {
            if (clip == null) return;
            if (_started && loop) return;
            _started = true;
            if (follow != null) transform.position = follow.position;
            if (!loop && _source.isPlaying)
            {
                _source.PlayOneShot(clip, volume);
                return;
            }
            _source.volume = fadeIn > 0f ? 0f : volume;
            _target = volume;
            _rate = fadeIn > 0f ? volume / fadeIn : 0f;
            // Long looped ambiences start at a random point, so scenes don't always sound the same.
            if (loop && clip.length > 10f) _source.time = Random.Range(0f, clip.length * 0.8f);
            _source.Play();
            if (stopAfter > 0f) Invoke(nameof(Stop), stopAfter);
        }

        public void Stop()
        {
            if (!_source.isPlaying) return;
            _target = 0f;
            _rate = fadeOut > 0f ? Mathf.Max(0.01f, _source.volume) / fadeOut : 0f;
            if (_rate <= 0f) _source.Stop();
        }

        private void Update()
        {
            if (follow != null) transform.position = follow.position;
            if (!_source.isPlaying || _rate <= 0f) return;
            _source.volume = Mathf.MoveTowards(_source.volume, _target, _rate * Time.deltaTime);
            if (Mathf.Approximately(_source.volume, _target))
            {
                _rate = 0f;
                if (_target <= 0f) _source.Stop();
            }
        }
    }
}
