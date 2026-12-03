using System;
using System.Collections.Generic;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Dialogue
{
    /// <summary>One line of a dialogue. Empty speaker = the player's inner voice (no name shown, italic).</summary>
    [Serializable]
    public class DialogueLine
    {
        [Tooltip("Who speaks. Leave empty for the inner voice: no name is shown and the text is italic.")]
        public string speaker;

        [Tooltip("What is said.")]
        [TextArea(2, 5)] public string text;

        [Tooltip("Typing speed for this line, characters per second. 0 = the dialogue's speed.")]
        [Min(0f)] public float charactersPerSecond;

        [Tooltip("Seconds the fully typed line stays before the next one. Negative = automatic (by length).")]
        public float holdTime = -1f;

        [Tooltip("Raised when this line starts (start a cutscene, a quest, an animation mid-dialogue). Optional.")]
        public GameEvent lineEvent;

        [Tooltip("Id of a DialogueCamera in the scene to show during this line. Empty = the player camera.")]
        public string cameraId;

        public bool IsInnerVoice => string.IsNullOrWhiteSpace(speaker);
    }

    /// <summary>
    /// A dialogue as an asset: lines with speakers, typing speed and events on start / end.
    /// Played by <see cref="DialogueManager"/>, usually from a <see cref="DialogueTrigger"/> listening to a GameEvent.
    /// </summary>
    [CreateAssetMenu(menuName = "Lochness/Dialogue", fileName = "Dialogue")]
    public class DialogueDefinition : ScriptableObject
    {
        [Tooltip("Typing speed, characters per second. 0 = DialogueManager's default.")]
        [SerializeField, Min(0f)] private float charactersPerSecond;
        [Tooltip("Disable the player's controls while the dialogue plays.")]
        [SerializeField] private bool blockPlayerInput;
        [Tooltip("Stay on the last line's dialogue camera when the dialogue ends (e.g. the scene fades out on that shot). " +
                 "Off = go back to the player camera.")]
        [SerializeField] private bool keepCameraAtEnd;

        [SerializeField] private List<DialogueLine> lines = new();

        [Header("Events")]
        [Tooltip("Raised when the dialogue starts.")]
        [SerializeField] private GameEvent startedEvent;
        [Tooltip("Raised when the last line has been shown (can drive quest objectives).")]
        [SerializeField] private GameEvent finishedEvent;

        public float CharactersPerSecond => charactersPerSecond;
        public bool BlockPlayerInput => blockPlayerInput;
        public bool KeepCameraAtEnd => keepCameraAtEnd;
        public IReadOnlyList<DialogueLine> Lines => lines;
        public GameEvent StartedEvent => startedEvent;
        public GameEvent FinishedEvent => finishedEvent;
    }
}
