using System;
using System.Collections.Generic;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Quests
{
    /// <summary>One step of a quest: "Catch fish 0/3". Progress comes from a <see cref="GameEvent"/>.</summary>
    [Serializable]
    public class QuestObjective
    {
        [Tooltip("Objective text on the HUD, e.g. \"Catch fish\". Progress \"x/y\" is appended when Required > 1 (or always, see Show Progress).")]
        public string description = "Catch fish";

        [Tooltip("Each raise of this event adds its amount to the progress. Empty = progress only from code / UnityEvents (QuestManager.AddProgress).")]
        public GameEvent progressEvent;

        [Tooltip("How much progress completes the objective.")]
        [Min(1)] public int required = 1;

        [Tooltip("Show \"x/y\" after the text even when Required is 1.")]
        public bool alwaysShowProgress;

        [Tooltip("Never show \"x/y\": the player doesn't know how many are needed. Overrides Always Show Progress.")]
        public bool hideProgress;
    }

    /// <summary>
    /// A quest as an asset: title, objectives with progress, cutscenes and events on start / completion,
    /// and the quest that follows. Runtime state lives in <see cref="Quest"/>, not here.
    /// </summary>
    [CreateAssetMenu(menuName = "Lochness/Quest", fileName = "Quest")]
    public class QuestDefinition : ScriptableObject
    {
        [Tooltip("Unique id (for saves and lookups). Defaults to the asset name.")]
        [SerializeField] private string id;
        [Tooltip("Quest title on the HUD.")]
        [SerializeField] private string title = "New quest";
        [Tooltip("Longer description (journal, optional).")]
        [SerializeField, TextArea] private string description;

        [Tooltip("All objectives must be done to complete the quest. No objectives = completed only by QuestManager.CompleteQuest.")]
        [SerializeField] private List<QuestObjective> objectives = new();
        [Tooltip("Hint shown just below the screen centre while the quest is active (ScreenHintUI), e.g. \"Press [1] to draw your weapon\". Empty = none.")]
        [SerializeField] private string screenHint;

        [Header("On start")]
        [Tooltip("Cutscene id (Cutscene component in the scene) played when the quest starts. Empty = none.")]
        [SerializeField] private string startCutsceneId;
        [Tooltip("Raised when the quest starts.")]
        [SerializeField] private GameEvent startedEvent;

        [Header("On completion")]
        [Tooltip("Seconds between the last objective and the completion cutscene / next quest.")]
        [SerializeField, Min(0f)] private float completeDelay = 1f;
        [Tooltip("Cutscene id played when the quest is completed. The next quest starts after it ends. Empty = none.")]
        [SerializeField] private string completeCutsceneId;
        [Tooltip("Raised after the completion cutscene.")]
        [SerializeField] private GameEvent completedEvent;
        [Tooltip("Quest started automatically after this one (after the completion cutscene).")]
        [SerializeField] private QuestDefinition nextQuest;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string Title => title;
        public string Description => description;
        public IReadOnlyList<QuestObjective> Objectives => objectives;
        public string ScreenHint => screenHint;
        public string StartCutsceneId => startCutsceneId;
        public GameEvent StartedEvent => startedEvent;
        public float CompleteDelay => completeDelay;
        public string CompleteCutsceneId => completeCutsceneId;
        public GameEvent CompletedEvent => completedEvent;
        public QuestDefinition NextQuest => nextQuest;
    }
}
