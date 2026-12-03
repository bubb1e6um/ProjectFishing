using System.Collections;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Lightning and thunder (placeholder): on <see cref="triggerEvent"/> <see cref="flashLight"/> flashes twice,
    /// and a rumble generated in code (filtered noise, no audio asset needed) plays shortly after.
    /// Raises <see cref="finishedEvent"/> when the rumble has faded.
    /// </summary>
    public class ThunderStrike : MonoBehaviour
    {
        [Tooltip("Start when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the flash.")]
        [SerializeField, Min(0f)] private float delay = 0.3f;
        [Tooltip("Light that flashes (a directional light, off or dim the rest of the time).")]
        [SerializeField] private Light flashLight;
        [Tooltip("Flash intensity.")]
        [SerializeField] private float flashIntensity = 4f;
        [Tooltip("Seconds between the flash and the thunder.")]
        [SerializeField, Min(0f)] private float thunderDelay = 0.35f;
        [Tooltip("Length of the rumble (s).")]
        [SerializeField, Min(0.5f)] private float rumbleLength = 4f;
        [Tooltip("Rumble volume.")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.9f;
        [Tooltip("Raised when the thunder is over.")]
        [SerializeField] private GameEvent finishedEvent;

        private AudioSource _source;
        private float _baseIntensity;
        private bool _played;

        private void Awake()
        {
            if (flashLight != null) _baseIntensity = flashLight.intensity;
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
            if (_source != null && _source.clip != null) Destroy(_source.clip);
        }

        private void OnEvent(int _) => Play();

        public void Play()
        {
            if (_played) return;
            _played = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            yield return Flash(0.08f);
            yield return new WaitForSeconds(0.12f);
            yield return Flash(0.18f);

            yield return new WaitForSeconds(thunderDelay);
            _source = gameObject.AddComponent<AudioSource>();
            _source.spatialBlend = 0f;
            _source.volume = volume;
            _source.clip = MakeRumble(rumbleLength);
            _source.Play();
            yield return new WaitForSeconds(rumbleLength);
            if (finishedEvent != null) finishedEvent.Raise();
        }

        private IEnumerator Flash(float length)
        {
            if (flashLight == null) yield break;
            flashLight.enabled = true;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                flashLight.intensity = Mathf.Lerp(flashIntensity, _baseIntensity, t / length);
                yield return null;
            }
            flashLight.intensity = _baseIntensity;
        }

        // Brown noise through a slowly opening/closing low-pass, with a sharp crack at the start.
        private static AudioClip MakeRumble(float seconds)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(1234);
            float brown = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                float cutoff = Mathf.Lerp(0.02f, 0.004f, t / seconds) * (1f + 0.5f * Mathf.Sin(t * 5.3f));
                lp += (brown - lp) * cutoff * 8f;
                lp2 += (lp - lp2) * 0.05f;
                float crack = t < 0.25f ? white * (1f - t / 0.25f) * 0.35f : 0f;
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 3.2f / seconds * 2f)
                            * (0.75f + 0.25f * Mathf.Sin(t * 9.7f) * Mathf.Sin(t * 2.3f));
                data[i] = Mathf.Clamp((lp2 * 6f + crack) * env, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("Thunder", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
