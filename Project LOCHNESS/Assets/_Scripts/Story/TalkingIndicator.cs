using Lochness.Dialogue;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Makes a placeholder character visibly talk: while a dialogue line by <see cref="speaker"/> is being typed,
    /// <see cref="head"/> bobs (and a little more while the line holds). Shows who speaks without animations.
    /// </summary>
    public class TalkingIndicator : MonoBehaviour
    {
        [Tooltip("Speaker name exactly as in the dialogue lines.")]
        [SerializeField] private string speaker;
        [Tooltip("What bobs (the head). Empty = this transform.")]
        [SerializeField] private Transform head;
        [Tooltip("Bob height (m).")]
        [SerializeField] private float amplitude = 0.04f;
        [Tooltip("Bob frequency (Hz).")]
        [SerializeField] private float frequency = 7f;

        private DialogueManager _manager;
        private Vector3 _rest;
        private float _weight;

        private void Start()
        {
            if (head == null) head = transform;
            _rest = head.localPosition;
            _manager = DialogueManager.Instance;
        }

        private void Update()
        {
            if (_manager == null) _manager = DialogueManager.Instance;
            bool talking = false;
            if (_manager != null && _manager.IsPlaying && _manager.IsTyping)
            {
                DialogueLine line = _manager.Current.Lines[_manager.LineIndex];
                talking = line.speaker == speaker;
            }
            _weight = Mathf.MoveTowards(_weight, talking ? 1f : 0f, Time.deltaTime * 6f);
            float bob = Mathf.Abs(Mathf.Sin(Time.time * frequency * Mathf.PI)) * amplitude * _weight;
            head.localPosition = _rest + Vector3.up * bob;
        }
    }
}
