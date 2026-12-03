using Lochness.Dialogue;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Story
{
    /// <summary>
    /// "THE END": on <see cref="triggerEvent"/> the screen fades to black (<see cref="ScreenFader"/>), then the
    /// title fades in on top of it and stays. Controls are blocked. Needs a Text child on its own canvas
    /// above the fader (sorting order &gt; 1000).
    /// </summary>
    public class EndTitle : MonoBehaviour
    {
        [Tooltip("Start when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the fade.")]
        [SerializeField, Min(0f)] private float delay = 0.5f;
        [Tooltip("Seconds to fade the scene to black.")]
        [SerializeField, Min(0f)] private float fadeOut = 2.5f;
        [Tooltip("Seconds for the title to appear.")]
        [SerializeField, Min(0.01f)] private float titleFade = 2f;
        [Tooltip("The title text (hidden until the end).")]
        [SerializeField] private Text title;

        private float _t;
        private bool _showingTitle;
        private bool _played;

        private void Awake()
        {
            if (title != null) SetAlpha(0f);
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (_played) return;
            _played = true;
            Invoke(nameof(Play), delay);
        }

        private void Play()
        {
            PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
            if (input != null) input.AddInputBlocker();
            if (DialogueManager.Instance != null) DialogueManager.Instance.StopAll();
            ScreenFader.Instance.FadeOut(fadeOut, () =>
            {
                _showingTitle = true;
                _t = 0f;
                enabled = true;
            });
        }

        private void Update()
        {
            if (!_showingTitle) return;
            _t += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(_t / titleFade);
            SetAlpha(a * a * (3f - 2f * a));
            if (a >= 1f) enabled = false;
        }

        private void SetAlpha(float a)
        {
            Color c = title.color;
            c.a = a;
            title.color = c;
            title.enabled = a > 0f;
        }
    }
}
