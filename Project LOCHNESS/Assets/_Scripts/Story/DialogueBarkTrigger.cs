using Lochness.Dialogue;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Short one-off remarks ("barks") on a repeating event: each time <see cref="triggerEvent"/> is raised,
    /// one dialogue from <see cref="barks"/> is played — random without repeats, or in order.
    /// Can be switched on / off by events (fish remarks stop once the fishing part of the story is over).
    /// </summary>
    public class DialogueBarkTrigger : MonoBehaviour
    {
        [Tooltip("Remarks; each is a short dialogue asset.")]
        [SerializeField] private DialogueDefinition[] barks = new DialogueDefinition[0];
        [Tooltip("Play a remark each time this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the remark.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("On: random order without repeats until all were used. Off: in order, once each.")]
        [SerializeField] private bool random = true;
        [Tooltip("Interrupt a dialogue that is already playing. Off: skip the remark if one is playing.")]
        [SerializeField] private bool interrupt;
        [Tooltip("Active from the start. Off = waits for Enable Event.")]
        [SerializeField] private bool startEnabled = true;
        [Tooltip("Starts reacting when this event is raised.")]
        [SerializeField] private GameEvent enableEvent;
        [Tooltip("Stops reacting when this event is raised.")]
        [SerializeField] private GameEvent disableEvent;

        private bool _on;
        private int _next;
        private int[] _order;

        private void Awake()
        {
            _on = startEnabled;
            _order = new int[barks.Length];
            for (int i = 0; i < _order.Length; i++) _order[i] = i;
            if (random) Shuffle(-1);
            if (triggerEvent != null) triggerEvent.Raised += OnTrigger;
            if (enableEvent != null) enableEvent.Raised += OnEnableEvent;
            if (disableEvent != null) disableEvent.Raised += OnDisableEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnTrigger;
            if (enableEvent != null) enableEvent.Raised -= OnEnableEvent;
            if (disableEvent != null) disableEvent.Raised -= OnDisableEvent;
        }

        private void OnEnableEvent(int _) => _on = true;

        private void OnDisableEvent(int _)
        {
            _on = false;
            CancelInvoke(nameof(Play));
        }

        private void OnTrigger(int _)
        {
            if (!_on || _order.Length == 0) return;
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        /// <summary>Plays the next remark.</summary>
        public void Play()
        {
            DialogueManager manager = DialogueManager.Instance;
            if (manager == null || _order.Length == 0) return;
            if (!random && _next >= _order.Length) return; // in order: each once
            if (manager.IsPlaying && !interrupt) return;

            if (_next >= _order.Length)
            {
                int last = _order[_order.Length - 1];
                Shuffle(last);
                _next = 0;
            }
            DialogueDefinition bark = barks[_order[_next++]];
            if (bark == null) return;
            if (interrupt) manager.PlayNow(bark);
            else manager.Play(bark);
        }

        // Fisher–Yates; the first element is not `avoidFirst` (no immediate repeat across rounds).
        private void Shuffle(int avoidFirst)
        {
            for (int i = _order.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
            if (_order.Length > 1 && _order[0] == avoidFirst)
                (_order[0], _order[_order.Length - 1]) = (_order[_order.Length - 1], _order[0]);
        }
    }
}
