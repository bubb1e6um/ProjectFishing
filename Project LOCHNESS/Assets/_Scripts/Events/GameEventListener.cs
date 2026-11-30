using UnityEngine;
using UnityEngine.Events;

namespace Lochness.Events
{
    /// <summary>
    /// Scene-side hook for a <see cref="GameEvent"/> asset: calls a UnityEvent when the event is raised
    /// (play a cutscene, open a door, start a quest...).
    /// </summary>
    public class GameEventListener : MonoBehaviour
    {
        [Tooltip("Event to listen to.")]
        [SerializeField] private GameEvent gameEvent;
        [Tooltip("React only to the first raise, then stop listening.")]
        [SerializeField] private bool once;
        [Tooltip("Called with the event's amount.")]
        [SerializeField] private UnityEvent<int> response = new();

        private bool _fired;

        private void OnEnable()
        {
            if (gameEvent != null) gameEvent.Raised += OnRaised;
        }

        private void OnDisable()
        {
            if (gameEvent != null) gameEvent.Raised -= OnRaised;
        }

        private void OnRaised(int amount)
        {
            if (once && _fired) return;
            _fired = true;
            response.Invoke(amount);
        }
    }
}
