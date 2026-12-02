using Lochness.Events;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Quests
{
    /// <summary>
    /// Starts a quest: from a UnityEvent / GameEventListener (<see cref="Give"/>), at scene start,
    /// when a <see cref="GameEvent"/> is raised, or when the player walks into this object's trigger collider.
    /// </summary>
    public class QuestGiver : MonoBehaviour
    {
        [Tooltip("Quest to start.")]
        [SerializeField] private QuestDefinition quest;
        [Tooltip("Start the quest when the scene starts.")]
        [SerializeField] private bool giveOnStart;
        [Tooltip("Start the quest when the player enters a trigger collider on this object.")]
        [SerializeField] private bool giveOnPlayerEnter;
        [Tooltip("Start the quest when this event is raised. Empty = off.")]
        [SerializeField] private GameEvent giveOnEvent;
        [Tooltip("Seconds between Give On Event and the quest start.")]
        [SerializeField, Min(0f)] private float eventDelay;

        private void OnEnable()
        {
            if (giveOnEvent != null) giveOnEvent.Raised += OnEvent;
        }

        private void OnDisable()
        {
            if (giveOnEvent != null) giveOnEvent.Raised -= OnEvent;
            CancelInvoke(nameof(Give));
        }

        private void Start()
        {
            if (giveOnStart) Give();
        }

        private void OnEvent(int _)
        {
            if (eventDelay > 0f) Invoke(nameof(Give), eventDelay);
            else Give();
        }

        /// <summary>Start the quest (does nothing if it was already started).</summary>
        public void Give()
        {
            if (quest == null) return;
            QuestManager manager = QuestManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning($"{nameof(QuestGiver)}: no QuestManager in the scene.", this);
                return;
            }
            manager.StartQuest(quest);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (giveOnPlayerEnter && other.GetComponentInParent<PlayerInputReader>() != null) Give();
        }
    }
}
