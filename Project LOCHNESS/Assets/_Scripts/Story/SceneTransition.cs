using Lochness.Events;
using Lochness.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lochness.Story
{
    /// <summary>
    /// One per story scene. On start the scene fades in from black (<see cref="ScreenFader"/>); when
    /// <see cref="loadEvent"/> is raised (or <see cref="LoadNext"/> is called) the screen fades to black and
    /// <see cref="nextScene"/> is loaded, where its own SceneTransition fades back in.
    /// The player's controls are blocked while the screen is fading.
    /// </summary>
    public class SceneTransition : MonoBehaviour
    {
        [Header("Fade in")]
        [Tooltip("Seconds the screen stays black after the scene starts.")]
        [SerializeField, Min(0f)] private float blackHold = 0.5f;
        [Tooltip("Seconds from black to clear.")]
        [SerializeField, Min(0f)] private float fadeInDuration = 2f;

        [Header("Fade out")]
        [Tooltip("Scene to load next (name in Build Settings). Empty = only fade in.")]
        [SerializeField] private string nextScene;
        [Tooltip("Load the next scene when this event is raised. Empty = only via LoadNext().")]
        [SerializeField] private GameEvent loadEvent;
        [Tooltip("Seconds between the event and the start of the fade.")]
        [SerializeField, Min(0f)] private float loadDelay = 0.5f;
        [Tooltip("Seconds from clear to black.")]
        [SerializeField, Min(0f)] private float fadeOutDuration = 2f;
        [Tooltip("Instead of fading: cover the screen with Flash Color at once and load the next scene " +
                 "(it then fades in from that colour).")]
        [SerializeField] private bool instantFlash;
        [Tooltip("Colour of the instant flash.")]
        [SerializeField] private Color flashColor = Color.white;
        [Tooltip("Seconds the flash is shown before the next scene loads.")]
        [SerializeField, Min(0f)] private float flashHold = 0.1f;

        private PlayerInputReader _input;
        private bool _blocking;
        private bool _loading;

        public bool IsLoading => _loading;

        private void Awake()
        {
            _input = FindAnyObjectByType<PlayerInputReader>();
        }

        private void OnEnable()
        {
            if (loadEvent != null) loadEvent.Raised += OnLoadEvent;
        }

        private void OnDisable()
        {
            if (loadEvent != null) loadEvent.Raised -= OnLoadEvent;
            CancelInvoke();
            Unblock();
        }

        private void Start()
        {
            ScreenFader fader = ScreenFader.Instance;
            // Opened directly in the editor: start black. Coming from another scene the screen is already
            // covered (black, or the colour of a flash) and fades in from that.
            if (fader.Alpha < 1f || fader.IsFading) fader.SetBlack();
            Block();
            Invoke(nameof(BeginFadeIn), blackHold);
        }

        private void BeginFadeIn()
        {
            ScreenFader.Instance.FadeIn(fadeInDuration, () => { if (!_loading) Unblock(); });
        }

        private void OnLoadEvent(int _)
        {
            if (loadDelay > 0f) Invoke(nameof(LoadNext), loadDelay);
            else LoadNext();
        }

        /// <summary>Fade to black and load <see cref="nextScene"/> (once).</summary>
        public void LoadNext()
        {
            if (_loading || string.IsNullOrEmpty(nextScene)) return;
            _loading = true;
            CancelInvoke(nameof(BeginFadeIn));
            Block();
            if (instantFlash)
            {
                ScreenFader.Instance.Flash(flashColor);
                if (flashHold > 0f) Invoke(nameof(LoadScene), flashHold);
                else LoadScene();
                return;
            }
            ScreenFader.Instance.FadeOut(fadeOutDuration, LoadScene);
        }

        private void LoadScene() => SceneManager.LoadScene(nextScene);

        private void Block()
        {
            if (_blocking || _input == null) return;
            _blocking = true;
            _input.AddInputBlocker();
        }

        private void Unblock()
        {
            if (!_blocking) return;
            _blocking = false;
            if (_input != null) _input.RemoveInputBlocker();
        }
    }
}
