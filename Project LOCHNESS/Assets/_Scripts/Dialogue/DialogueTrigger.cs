using Lochness.Events;
using UnityEngine;

namespace Lochness.Dialogue
{
    /// <summary>
    /// Starts a dialogue when a <see cref="GameEvent"/> is raised (quest completed, fish caught, cutscene over...),
    /// at scene start (<see cref="playOnStart"/>), or from a UnityEvent via <see cref="Play"/>.
    /// </summary>
    public class DialogueTrigger : MonoBehaviour
    {
        [Tooltip("Dialogue to play.")]
        [SerializeField] private DialogueDefinition dialogue;
        [Tooltip("Play the dialogue when this event is raised. Empty = only via Play().")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Also play when the scene starts (after Delay).")]
        [SerializeField] private bool playOnStart;
        [Tooltip("Seconds between the event (or the scene start) and the dialogue.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("Play only the first time.")]
        [SerializeField] private bool playOnce = true;
        [Tooltip("Interrupt a dialogue that is already playing instead of waiting for it.")]
        [SerializeField] private bool interrupt;

        private bool _played;

        private void OnEnable()
        {
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDisable()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
            CancelInvoke(nameof(Play));
        }

        private void Start()
        {
            if (playOnStart) OnEvent(0);
        }

        private void OnEvent(int _)
        {
            if (playOnce && _played) return;
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        /// <summary>Plays the dialogue (respects Play Once).</summary>
        public void Play()
        {
            if (dialogue == null || (playOnce && _played)) return;
            DialogueManager manager = DialogueManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning($"{nameof(DialogueTrigger)}: no DialogueManager in the scene.", this);
                return;
            }
            _played = true;
            if (interrupt) manager.PlayNow(dialogue);
            else manager.Play(dialogue);
        }
    }
}
