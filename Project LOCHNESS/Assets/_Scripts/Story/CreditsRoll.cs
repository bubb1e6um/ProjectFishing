using System.Collections;
using Lochness.Dialogue;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// The end of the game: on <see cref="triggerEvent"/> the scene fades to black (<see cref="ScreenFader"/>), then
    /// the <see cref="frames"/> (the game's title, then the credits) are shown one after another on the black screen,
    /// each fading in, holding for its time and fading out to black. The last frame stays on screen.
    /// Controls are blocked. The frames live on a canvas above the fader (sorting order &gt; 1000).
    /// </summary>
    public class CreditsRoll : MonoBehaviour
    {
        [System.Serializable]
        public struct Frame
        {
            [Tooltip("The frame's content (hidden until its turn).")]
            public CanvasGroup group;
            [Tooltip("Seconds the frame stays fully visible.")]
            public float hold;
        }

        [Tooltip("Start when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the fade to black.")]
        [SerializeField, Min(0f)] private float delay = 0.5f;
        [Tooltip("Seconds to fade the scene to black.")]
        [SerializeField, Min(0f)] private float fadeOut = 2.5f;
        [Tooltip("Seconds of black before the first frame.")]
        [SerializeField, Min(0f)] private float blackBefore = 0.8f;
        [Tooltip("Seconds for a frame to fade in or out.")]
        [SerializeField, Min(0.01f)] private float frameFade = 0.8f;
        [Tooltip("Seconds of black between two frames.")]
        [SerializeField, Min(0f)] private float blackBetween = 0.4f;
        [Tooltip("Shown in this order.")]
        [SerializeField] private Frame[] frames;

        private bool _played;

        /// <summary>True from the first frame to the end of the last one.</summary>
        public bool IsRolling { get; private set; }

        private void Awake()
        {
            foreach (Frame f in frames) Show(f.group, 0f);
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _) => Play();

        public void Play()
        {
            if (_played) return;
            _played = true;
            StartCoroutine(Roll());
        }

        private IEnumerator Roll()
        {
            yield return new WaitForSecondsRealtime(delay);
            PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
            if (input != null) input.AddInputBlocker();
            if (DialogueManager.Instance != null) DialogueManager.Instance.StopAll();

            bool black = false;
            ScreenFader.Instance.FadeOut(fadeOut, () => black = true);
            while (!black) yield return null;
            yield return new WaitForSecondsRealtime(blackBefore);

            IsRolling = true;
            for (int i = 0; i < frames.Length; i++)
            {
                CanvasGroup g = frames[i].group;
                if (g == null) continue;
                yield return Fade(g, 0f, 1f);
                yield return new WaitForSecondsRealtime(frames[i].hold);
                if (i == frames.Length - 1) break; // the last frame stays
                yield return Fade(g, 1f, 0f);
                yield return new WaitForSecondsRealtime(blackBetween);
            }
            IsRolling = false;
        }

        private IEnumerator Fade(CanvasGroup g, float from, float to)
        {
            for (float t = 0f; t < frameFade; t += Time.unscaledDeltaTime)
            {
                float a = t / frameFade;
                Show(g, Mathf.Lerp(from, to, a * a * (3f - 2f * a)));
                yield return null;
            }
            Show(g, to);
        }

        private static void Show(CanvasGroup g, float alpha)
        {
            if (g == null) return;
            g.alpha = alpha;
            g.gameObject.SetActive(alpha > 0f);
        }
    }
}
