using System.Collections.Generic;
using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>
    /// Small helpers for positional sound: every world sound in the game is 3D with a logarithmic rolloff,
    /// so the closer the player is to its source, the louder it is.
    /// </summary>
    public static class SoundUtil
    {
        private static readonly Dictionary<AudioClip, AudioClip> Trimmed = new();

        /// <summary>Makes the source positional (3D) with a logarithmic rolloff between the two distances.</summary>
        public static void Make3D(AudioSource source, float minDistance, float maxDistance)
        {
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = Mathf.Max(0.01f, minDistance);
            source.maxDistance = Mathf.Max(source.minDistance + 0.01f, maxDistance);
            source.dopplerLevel = 0f;
            source.spread = 0f;
        }

        /// <summary>Makes the source non-positional (UI, music, the player's own body).</summary>
        public static void Make2D(AudioSource source)
        {
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
        }

        /// <summary>Plays a one-shot at a point in the world (3D). Returns the temporary source.</summary>
        public static AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float minDistance = 1.5f,
            float maxDistance = 30f, float pitch = 1f)
        {
            if (clip == null) return null;
            var go = new GameObject("OneShot_" + clip.name);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            Make3D(source, minDistance, maxDistance);
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.05f, Mathf.Abs(pitch)) + 0.2f);
            return source;
        }

        /// <summary>Plays a one-shot without position (2D).</summary>
        public static AudioSource Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return null;
            var go = new GameObject("OneShot2D_" + clip.name);
            var source = go.AddComponent<AudioSource>();
            Make2D(source);
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.05f, Mathf.Abs(pitch)) + 0.2f);
            return source;
        }

        /// <summary>
        /// The clip without its silent tail (for seamless loops of speech babble). Cached per clip.
        /// Needs the clip to be readable (Decompress On Load); otherwise returns the clip as is.
        /// </summary>
        public static AudioClip WithoutSilentTail(AudioClip clip, float threshold = 0.02f)
        {
            if (clip == null) return null;
            if (Trimmed.TryGetValue(clip, out AudioClip cached) && cached != null) return cached;
            AudioClip result = clip;
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.LoadAudioData())
            {
                int channels = clip.channels;
                var data = new float[clip.samples * channels];
                if (clip.GetData(data, 0))
                {
                    int last = data.Length - 1;
                    while (last > 0 && Mathf.Abs(data[last]) < threshold) last--;
                    int frames = Mathf.Min(clip.samples, last / channels + clip.frequency / 20); // + 50 ms
                    if (frames > clip.frequency / 10 && frames < clip.samples)
                    {
                        var cut = new float[frames * channels];
                        System.Array.Copy(data, cut, cut.Length);
                        result = AudioClip.Create(clip.name + "_loop", frames, channels, clip.frequency, false);
                        result.SetData(cut, 0);
                    }
                }
            }
            Trimmed[clip] = result;
            return result;
        }
    }
}
