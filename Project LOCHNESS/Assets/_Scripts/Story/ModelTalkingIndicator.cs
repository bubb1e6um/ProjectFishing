using Lochness.Dialogue;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// For an animated character model: while a line by <see cref="speaker"/> is being typed, the head bone nods
    /// a little on top of the animation, so it's clear who is talking.
    /// </summary>
    public class ModelTalkingIndicator : MonoBehaviour
    {
        [Tooltip("Speaker name exactly as in the dialogue lines.")]
        [SerializeField] private string speaker;
        [Tooltip("Head (or neck) bone.")]
        [SerializeField] private Transform headBone;
        [Tooltip("Nod angle (degrees).")]
        [SerializeField] private float angle = 7f;
        [Tooltip("Nod frequency (Hz).")]
        [SerializeField] private float frequency = 3.5f;

        private DialogueManager _manager;
        private float _weight;
        private bool _hasLast;
        private Quaternion _lastBase;
        private Quaternion _lastWritten;

        public string Speaker => speaker;
        public Transform HeadBone => headBone;

        private void LateUpdate()
        {
            if (headBone == null) return;
            if (_manager == null) _manager = DialogueManager.Instance;
            bool talking = false;
            if (_manager != null && _manager.IsPlaying && _manager.IsTyping)
                talking = _manager.Current.Lines[_manager.LineIndex].speaker == speaker;
            _weight = Mathf.MoveTowards(_weight, talking ? 1f : 0f, Time.deltaTime * 5f);

            // The animator rewrites the bone each frame; if it didn't (no curve on this bone), undo our last offset.
            Quaternion current = headBone.localRotation;
            Quaternion baseRot = _hasLast && Quaternion.Angle(current, _lastWritten) < 0.01f ? _lastBase : current;
            float nod = Mathf.Sin(Time.time * frequency * 2f * Mathf.PI) * angle * _weight;
            float tilt = Mathf.Sin(Time.time * frequency * 0.7f * Mathf.PI) * angle * 0.4f * _weight;
            _lastBase = baseRot;
            _lastWritten = baseRot * Quaternion.Euler(nod, 0f, tilt);
            _hasLast = true;
            headBone.localRotation = _lastWritten;
        }
    }
}
