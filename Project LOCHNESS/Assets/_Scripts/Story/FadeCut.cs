using Lochness.Events;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// A cut through black (time passes off screen): after <see cref="triggerEvent"/> (+ delay) the screen fades to
    /// black (<see cref="ScreenFader"/>), the controls are blocked; on black the <see cref="activate"/> /
    /// <see cref="deactivate"/> objects are switched and <see cref="blackEvent"/> is raised (e.g. seat the player);
    /// after <see cref="hold"/> seconds the screen fades back in and <see cref="finishedEvent"/> is raised.
    /// </summary>
    public class FadeCut : MonoBehaviour
    {
        [Tooltip("Start when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the fade to black.")]
        [SerializeField, Min(0f)] private float delay = 1f;
        [Tooltip("Seconds to fade to black.")]
        [SerializeField, Min(0f)] private float fadeOut = 1.2f;
        [Tooltip("Seconds of black.")]
        [SerializeField, Min(0f)] private float hold = 3f;
        [Tooltip("Seconds to fade back in.")]
        [SerializeField, Min(0f)] private float fadeIn = 1.5f;
        [Tooltip("Switched on while the screen is black.")]
        [SerializeField] private GameObject[] activate;
        [Tooltip("Switched off while the screen is black.")]
        [SerializeField] private GameObject[] deactivate;
        [Tooltip("Raised when the screen is fully black.")]
        [SerializeField] private GameEvent blackEvent;
        [Tooltip("Raised when the screen has faded back in.")]
        [SerializeField] private GameEvent finishedEvent;

        private bool _played;
        private PlayerInputReader _input;

        private void Awake()
        {
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (_played) return;
            _played = true;
            Invoke(nameof(FadeOut), delay);
        }

        private void FadeOut()
        {
            _input = FindAnyObjectByType<PlayerInputReader>();
            if (_input != null) _input.AddInputBlocker();
            ScreenFader.Instance.FadeOut(fadeOut, OnBlack);
        }

        private void OnBlack()
        {
            foreach (GameObject go in deactivate)
                if (go != null) go.SetActive(false);
            foreach (GameObject go in activate)
                if (go != null) go.SetActive(true);
            if (blackEvent != null) blackEvent.Raise();
            Invoke(nameof(FadeIn), hold);
        }

        private void FadeIn()
        {
            if (_input != null) _input.RemoveInputBlocker();
            ScreenFader.Instance.FadeIn(fadeIn, () =>
            {
                if (finishedEvent != null) finishedEvent.Raise();
            });
        }
    }
}
