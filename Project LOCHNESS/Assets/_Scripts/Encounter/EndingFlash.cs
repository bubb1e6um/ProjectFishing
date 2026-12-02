using Lochness.Dialogue;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Encounter
{
    /// <summary>
    /// The end: on <see cref="triggerEvent"/> the screen is flooded with white and stays white.
    /// Full-screen Image on top of the HUD; the player's controls are blocked and dialogues stopped.
    /// Update runs only while fading in.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class EndingFlash : MonoBehaviour
    {
        [Tooltip("Play when this event is raised (the monster is killed). Empty = only via Play().")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the flash (lets the last hit register).")]
        [SerializeField, Min(0f)] private float delay = 0.15f;
        [Tooltip("Seconds from transparent to solid white.")]
        [SerializeField, Min(0f)] private float fadeIn = 0.1f;
        [Tooltip("Flash colour.")]
        [SerializeField] private Color color = Color.white;

        private Image _image;
        private float _t;
        private bool _playing;

        /// <summary>The ending has started.</summary>
        public bool HasPlayed { get; private set; }

        private void Awake()
        {
            _image = GetComponent<Image>();
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _image.raycastTarget = false;
            _image.color = new Color(color.r, color.g, color.b, 0f);
            _image.enabled = false;
            // Subscribed here, not in OnEnable/Start: the component disables itself while idle
            // (and Start never runs on a disabled component).
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        public void Play()
        {
            if (HasPlayed) return;
            HasPlayed = true;
            transform.SetAsLastSibling(); // above everything else on the HUD

            PlayerInputReader player = FindAnyObjectByType<PlayerInputReader>();
            if (player != null) player.AddInputBlocker();
            if (DialogueManager.Instance != null) DialogueManager.Instance.StopAll();

            _t = 0f;
            _image.enabled = true;
            _playing = true;
            enabled = true;
            Step();
        }

        private void Update()
        {
            if (!_playing) return;
            _t += Time.unscaledDeltaTime;
            Step();
        }

        private void Step()
        {
            float a = fadeIn > 0f ? Mathf.Clamp01(_t / fadeIn) : 1f;
            _image.color = new Color(color.r, color.g, color.b, a);
            if (a >= 1f)
            {
                _playing = false;
                enabled = false; // stays white
            }
        }
    }
}
