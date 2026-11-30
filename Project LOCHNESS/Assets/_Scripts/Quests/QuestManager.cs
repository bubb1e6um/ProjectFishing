using System;
using System.Collections;
using System.Collections.Generic;
using Lochness.Cutscenes;
using UnityEngine;

namespace Lochness.Quests
{
    /// <summary>
    /// Runs quests in the scene. A started quest listens to its objectives' <see cref="Lochness.Events.GameEvent"/>s;
    /// when every objective is done it is completed:
    /// QuestCompleted → wait CompleteDelay → completion cutscene → CompletedEvent → next quest.
    /// One per scene, reachable as <see cref="Instance"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class QuestManager : MonoBehaviour
    {
        [Tooltip("Quests started when the scene starts.")]
        [SerializeField] private List<QuestDefinition> startingQuests = new();
        [Tooltip("Log quest start / progress / completion.")]
        [SerializeField] private bool debugLog = true;

        private readonly List<Quest> _quests = new();
        private readonly Dictionary<QuestDefinition, Quest> _byDefinition = new();

        public static QuestManager Instance { get; private set; }

        /// <summary>Every quest started in this session (active and completed), in start order.</summary>
        public IReadOnlyList<Quest> Quests => _quests;

        public event Action<Quest> QuestStarted;
        /// <summary>Progress of objective <c>index</c> changed.</summary>
        public event Action<Quest, int> QuestProgressed;
        public event Action<Quest> QuestCompleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"{nameof(QuestManager)}: a second instance on '{name}' is ignored.", this);
                enabled = false;
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            foreach (QuestDefinition q in startingQuests)
                if (q != null) StartQuest(q);
        }

        private void OnDestroy()
        {
            foreach (Quest q in _quests) q.Unsubscribe();
            if (Instance == this) Instance = null;
        }

        public Quest GetQuest(QuestDefinition definition) =>
            definition != null && _byDefinition.TryGetValue(definition, out Quest q) ? q : null;

        public bool IsActive(QuestDefinition definition) => GetQuest(definition) is { State: QuestState.Active };
        public bool IsCompleted(QuestDefinition definition) => GetQuest(definition) is { State: QuestState.Completed };

        /// <summary>Starts a quest (once per session). Plays its start cutscene and raises its StartedEvent.</summary>
        public bool StartQuest(QuestDefinition definition)
        {
            if (definition == null || _byDefinition.ContainsKey(definition)) return false;

            var quest = new Quest(definition) { State = QuestState.Active };
            _quests.Add(quest);
            _byDefinition.Add(definition, quest);
            quest.Subscribe((index, amount) => AddProgress(quest, index, amount));

            Log($"started «{definition.Title}»");
            QuestStarted?.Invoke(quest);
            if (definition.StartedEvent != null) definition.StartedEvent.Raise();
            if (!string.IsNullOrEmpty(definition.StartCutsceneId)) Cutscene.TryPlay(definition.StartCutsceneId);
            return true;
        }

        /// <summary>Adds progress to an objective by hand (for objectives without an event, triggers, debug).</summary>
        public void AddProgress(QuestDefinition definition, int objectiveIndex, int amount = 1)
        {
            Quest q = GetQuest(definition);
            if (q != null) AddProgress(q, objectiveIndex, amount);
        }

        /// <summary>Completes an active quest regardless of its objectives.</summary>
        public void CompleteQuest(QuestDefinition definition)
        {
            Quest q = GetQuest(definition);
            if (q is { State: QuestState.Active }) Complete(q);
        }

        private void AddProgress(Quest quest, int index, int amount)
        {
            if (quest.State != QuestState.Active || index < 0 || index >= quest.ObjectiveCount) return;
            if (!quest.AddProgress(index, amount)) return;

            Log($"«{quest.Definition.Title}»: {quest.GetObjective(index).description} {quest.GetProgress(index)}/{quest.GetRequired(index)}");
            QuestProgressed?.Invoke(quest, index);
            if (quest.AllObjectivesDone) Complete(quest);
        }

        private void Complete(Quest quest)
        {
            quest.State = QuestState.Completed;
            quest.Unsubscribe();
            Log($"completed «{quest.Definition.Title}»");
            QuestCompleted?.Invoke(quest);
            StartCoroutine(CompletionSequence(quest.Definition));
        }

        private IEnumerator CompletionSequence(QuestDefinition definition)
        {
            if (definition.CompleteDelay > 0f) yield return new WaitForSeconds(definition.CompleteDelay);

            if (!string.IsNullOrEmpty(definition.CompleteCutsceneId))
            {
                bool done = false;
                Cutscene.TryPlay(definition.CompleteCutsceneId, () => done = true);
                while (!done) yield return null;
            }

            if (definition.CompletedEvent != null) definition.CompletedEvent.Raise();
            if (definition.NextQuest != null) StartQuest(definition.NextQuest);
        }

        private void Log(string message)
        {
            if (debugLog) Debug.Log($"[Quest] {message}", this);
        }
    }
}
