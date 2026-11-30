using Lochness.Player;
using UnityEngine;

namespace Lochness.Quests
{
    /// <summary>
    /// Starts a quest: from a UnityEvent / GameEventListener (<see cref="Give"/>), at scene start,
    /// or when the player walks into this object's trigger collider.
    /// </summary>
    public class QuestGiver : MonoBehaviour
    {
        [Tooltip("Quest to start.")]
        [SerializeField] private QuestDefinition quest;
        [Tooltip("Start the quest when the scene starts.")]
        [SerializeField] private bool giveOnStart;
        [Tooltip("Start the quest when the player enters a trigger collider on this object.")]
        [SerializeField] private bool giveOnPlayerEnter;

        private void Start()
        {
            if (giveOnStart) Give();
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
