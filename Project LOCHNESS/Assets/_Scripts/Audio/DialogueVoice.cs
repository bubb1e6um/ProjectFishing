using System;
using System.Collections.Generic;
using Lochness.Dialogue;
using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>
    /// Speech "babble" while a dialogue line is being typed: a looped voice clip per speaker, from the speaker's
    /// position (3D, louder the closer the player is) or without position for speakers with no source.
    /// Children and adults use different clips (set per speaker). The inner voice (empty speaker) is silent.
    /// Put next to the <see cref="DialogueManager"/>.
    /// </summary>
    public class DialogueVoice : MonoBehaviour
    {
        [Serializable]
        public class Voice
        {
            [Tooltip("Speaker name exactly as in the dialogue lines.")]
            public string speaker;
            [Tooltip("Babble clip (looped while the line is typed). Empty = the default clip.")]
            public AudioClip clip;
            [Tooltip("Pitch: lower for old / big voices, higher for kids.")]
            public float pitch = 1f;
            [Tooltip("Where the voice comes from (a head bone, the TV). Empty = no position (2D, e.g. the player).")]
            public Transform source;
            [Tooltip("Volume of this voice.")]
            [Range(0f, 1f)] public float volume = 0.7f;
        }

        [Tooltip("Voices per speaker.")]
        [SerializeField] private List<Voice> voices = new();
        [Tooltip("Clip for speakers not in the list (silent if empty). The inner voice is always silent.")]
        [SerializeField] private AudioClip defaultClip;
        [Tooltip("Pitch for speakers not in the list.")]
        [SerializeField] private float defaultPitch = 1f;
        [Tooltip("Positional voices: full volume up to this distance (m)...")]
        [SerializeField, Min(0.1f)] private float minDistance = 2f;
        [Tooltip("...fading out to this distance (m).")]
        [SerializeField, Min(0.2f)] private float maxDistance = 25f;
        [Tooltip("Seconds to fade a voice out when its line is typed.")]
        [SerializeField, Min(0f)] private float fadeOut = 0.08f;

        private DialogueManager _manager;
        private AudioSource _source;
        private Voice _current;
        private float _fade;

        private void Awake()
        {
            var go = new GameObject("VoiceSource");
            go.transform.SetParent(transform, false);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
        }

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            if (_manager != null) _manager.LineStarted -= OnLineStarted;
            _manager = null;
            if (_source != null) _source.Stop();
        }

        private void Subscribe()
        {
            if (_manager != null) return;
            _manager = DialogueManager.Instance != null ? DialogueManager.Instance : GetComponent<DialogueManager>();
            if (_manager != null) _manager.LineStarted += OnLineStarted;
        }

        private void OnLineStarted(DialogueDefinition dialogue, int index)
        {
            DialogueLine line = dialogue.Lines[index];
            _current = null;
            _source.Stop();
            if (line.IsInnerVoice) return;

            Voice voice = Find(line.speaker);
            AudioClip clip = voice != null && voice.clip != null ? voice.clip : defaultClip;
            if (clip == null) return;
            _current = voice ?? new Voice { speaker = line.speaker, clip = clip, pitch = defaultPitch };

            if (_current.source != null) SoundUtil.Make3D(_source, minDistance, maxDistance);
            else SoundUtil.Make2D(_source);
            _source.transform.position = _current.source != null ? _current.source.position : transform.position;
            _source.clip = SoundUtil.WithoutSilentTail(clip);
            _source.pitch = _current.pitch * UnityEngine.Random.Range(0.97f, 1.03f);
            _source.volume = _current.volume;
            _fade = 1f;
            // Start somewhere in the clip so repeated lines don't all begin with the same syllable.
            _source.time = UnityEngine.Random.Range(0f, _source.clip.length * 0.6f);
            _source.Play();
        }

        private Voice Find(string speaker)
        {
            foreach (Voice v in voices)
                if (v.speaker == speaker) return v;
            return null;
        }

        private void Update()
        {
            if (_manager == null) Subscribe();
            if (_current == null || !_source.isPlaying) return;
            if (_current.source != null) _source.transform.position = _current.source.position;

            bool typing = _manager != null && _manager.IsPlaying && _manager.IsTyping;
            if (typing) return;
            _fade = fadeOut > 0f ? _fade - Time.deltaTime / fadeOut : 0f;
            _source.volume = _current.volume * Mathf.Max(0f, _fade);
            if (_fade <= 0f)
            {
                _source.Stop();
                _current = null;
            }
        }
    }
}
