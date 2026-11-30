using UnityEngine;
using UnityEngine.Events;

namespace Lochness.Quests
{
    /// <summary>
    /// Scene reactions to one quest: UnityEvents on start, progress and completion
    /// (play a <see cref="Lochness.Cutscenes.Cutscene"/>, enable an object, spawn something...).
    /// </summary>
    public class QuestEventBinder : MonoBehaviour
    {
        [Tooltip("Quest to react to.")]
        [SerializeField] private QuestDefinition quest;
        [SerializeField] private UnityEvent onStarted = new();
        [Tooltip("Called with the objective index whose progress changed.")]
        [SerializeField] private UnityEvent<int> onProgress = new();
        [SerializeField] private UnityEvent onCompleted = new();

        private QuestManager _manager;

        private void OnEnable()
        {
            _manager = QuestManager.Instance;
            if (_manager == null) _manager = FindAnyObjectByType<QuestManager>();
            if (_manager == null) return;
            _manager.QuestStarted += OnStarted;
            _manager.QuestProgressed += OnProgressed;
            _manager.QuestCompleted += OnCompleted;
        }

        private void OnDisable()
        {
            if (_manager == null) return;
            _manager.QuestStarted -= OnStarted;
            _manager.QuestProgressed -= OnProgressed;
            _manager.QuestCompleted -= OnCompleted;
            _manager = null;
        }

        private void OnStarted(Quest q)
        {
            if (q.Definition == quest) onStarted.Invoke();
        }

        private void OnProgressed(Quest q, int index)
        {
            if (q.Definition == quest) onProgress.Invoke(index);
        }

        private void OnCompleted(Quest q)
        {
            if (q.Definition == quest) onCompleted.Invoke();
        }
    }
}
