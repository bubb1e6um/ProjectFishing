using System;
using System.Collections.Generic;
using Lochness.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lochness.Dialogue
{
    /// <summary>
    /// Plays dialogues line by line: types the line at the set speed, holds it, goes to the next one.
    /// Once a line is fully typed, LMB skips the rest of its hold (no waiting).
    /// Dialogues requested while one is playing wait in a queue. Display is done by <see cref="DialogueUI"/>.
    /// One per scene, reachable as <see cref="Instance"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class DialogueManager : MonoBehaviour
    {
        [Tooltip("Default typing speed, characters per second (a dialogue or a line can override it).")]
        [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
        [Tooltip("Automatic hold after a line is typed: base seconds...")]
        [SerializeField, Min(0f)] private float holdBase = 1.2f;
        [Tooltip("...plus this many seconds per character, so long lines stay longer.")]
        [SerializeField, Min(0f)] private float holdPerCharacter = 0.03f;
        [Tooltip("Pause between lines with the box empty. 0 = the next line replaces the old one at once.")]
        [SerializeField, Min(0f)] private float gapBetweenLines = 0.15f;
        [Tooltip("Found automatically if empty.")]
        [SerializeField] private DialogueUI ui;
        [Tooltip("LMB goes to the next line as soon as the current one is fully typed.")]
        [SerializeField] private bool clickToContinue = true;
        [Tooltip("Log dialogue start / end.")]
        [SerializeField] private bool debugLog = true;

        private enum Step { Idle, Typing, Holding, Gap }

        private readonly Queue<DialogueDefinition> _queue = new();
        private DialogueDefinition _current;
        private int _lineIndex;
        private Step _step;
        private float _timer;     // Typing: elapsed; Holding / Gap: time left
        private float _cps;
        private int _length;
        private int _visible;
        private PlayerInputReader _blockedInput;

        public static DialogueManager Instance { get; private set; }

        public bool IsPlaying => _current != null;
        public DialogueDefinition Current => _current;
        public int LineIndex => _lineIndex;
        /// <summary>The current line is still being typed.</summary>
        public bool IsTyping => _step == Step.Typing;
        public float DefaultCharactersPerSecond => charactersPerSecond;

        public event Action<DialogueDefinition> DialogueStarted;
        /// <summary>A line started (dialogue, line index).</summary>
        public event Action<DialogueDefinition, int> LineStarted;
        public event Action<DialogueDefinition> DialogueFinished;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"{nameof(DialogueManager)}: a second instance on '{name}' is ignored.", this);
                enabled = false;
                return;
            }
            Instance = this;
            if (ui == null) ui = FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
            if (ui == null) Debug.LogWarning($"{nameof(DialogueManager)}: no DialogueUI in the scene, dialogues won't be visible.", this);
        }

        private void OnDestroy()
        {
            ReleaseInput();
            if (Instance == this) Instance = null;
        }

        /// <summary>Plays the dialogue now, or after the current one (queued).</summary>
        public void Play(DialogueDefinition dialogue)
        {
            if (dialogue == null || dialogue.Lines.Count == 0) return;
            if (IsPlaying) _queue.Enqueue(dialogue);
            else Begin(dialogue);
        }

        /// <summary>Stops the current dialogue (it still counts as finished) and starts this one.</summary>
        public void PlayNow(DialogueDefinition dialogue)
        {
            if (dialogue == null || dialogue.Lines.Count == 0) return;
            if (IsPlaying) Finish(startNext: false);
            Begin(dialogue);
        }

        /// <summary>Stops the current dialogue and clears the queue.</summary>
        public void StopAll()
        {
            _queue.Clear();
            if (IsPlaying) Finish(startNext: false);
        }

        /// <summary>Finish typing the current line at once, or, if it is already typed, go to the next line.</summary>
        public void Advance()
        {
            if (_step == Step.Typing) SetVisible(_length, endTyping: true);
            else if (_step == Step.Holding) NextLine();
        }

        private void Begin(DialogueDefinition dialogue)
        {
            _current = dialogue;
            if (dialogue.BlockPlayerInput)
            {
                _blockedInput = FindAnyObjectByType<PlayerInputReader>();
                if (_blockedInput != null) _blockedInput.AddInputBlocker();
            }
            if (debugLog) Debug.Log($"[Dialogue] start {dialogue.name}", this);
            DialogueStarted?.Invoke(dialogue);
            if (dialogue.StartedEvent != null) dialogue.StartedEvent.Raise();
            StartLine(0);
        }

        private void StartLine(int index)
        {
            _lineIndex = index;
            DialogueLine line = _current.Lines[index];
            string text = line.text ?? string.Empty;
            _length = text.Length;
            _cps = line.charactersPerSecond > 0f ? line.charactersPerSecond
                 : _current.CharactersPerSecond > 0f ? _current.CharactersPerSecond
                 : charactersPerSecond;
            _timer = 0f;
            _step = Step.Typing;
            _visible = 0;

            DialogueCamera.Show(line.cameraId);
            if (ui != null) ui.ShowLine(line.IsInnerVoice ? null : line.speaker, text);
            LineStarted?.Invoke(_current, index);
            if (line.lineEvent != null) line.lineEvent.Raise();
            SetVisible(0, endTyping: _length == 0);
        }

        private void Update()
        {
            if (_current == null) return;
            float dt = Time.deltaTime;

            switch (_step)
            {
                case Step.Typing:
                    _timer += dt;
                    SetVisible(Mathf.Min(_length, Mathf.FloorToInt(_timer * _cps)), endTyping: false);
                    break;
                case Step.Holding:
                    _timer -= dt;
                    if (_timer <= 0f || (clickToContinue && ClickPressed())) NextLine();
                    break;
                case Step.Gap:
                    _timer -= dt;
                    if (_timer <= 0f) StartLine(_lineIndex + 1);
                    break;
            }
        }

        private static bool ClickPressed() =>
            !Lochness.UI.PauseMenu.SwallowsClicks && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        private void SetVisible(int count, bool endTyping)
        {
            if (count != _visible || count == 0)
            {
                _visible = count;
                if (ui != null) ui.SetVisibleCharacters(count);
            }
            if (!endTyping && _visible < _length) return;

            // Fully typed → hold.
            DialogueLine line = _current.Lines[_lineIndex];
            _step = Step.Holding;
            _timer = line.holdTime >= 0f ? line.holdTime : holdBase + holdPerCharacter * _length;
        }

        private void NextLine()
        {
            if (_lineIndex + 1 >= _current.Lines.Count)
            {
                Finish(startNext: true);
                return;
            }
            if (gapBetweenLines > 0f)
            {
                if (ui != null) ui.HideLine();
                _step = Step.Gap;
                _timer = gapBetweenLines;
            }
            else StartLine(_lineIndex + 1);
        }

        private void Finish(bool startNext)
        {
            DialogueDefinition finished = _current;
            _current = null;
            _step = Step.Idle;
            ReleaseInput();
            if (!finished.KeepCameraAtEnd) DialogueCamera.Show(null);
            if (ui != null) ui.Hide();

            if (debugLog) Debug.Log($"[Dialogue] end {finished.name}", this);
            DialogueFinished?.Invoke(finished);
            if (finished.FinishedEvent != null) finished.FinishedEvent.Raise();

            if (startNext && _current == null && _queue.Count > 0) Begin(_queue.Dequeue());
        }

        private void ReleaseInput()
        {
            if (_blockedInput == null) return;
            _blockedInput.RemoveInputBlocker();
            _blockedInput = null;
        }
    }
}
