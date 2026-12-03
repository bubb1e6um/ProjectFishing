using System;
using Lochness.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lochness.Story
{
    /// <summary>
    /// "The vibe slowly changes": on <see cref="triggerEvent"/> fog, sun, ambient light and sky exposure blend
    /// from <see cref="start"/> to <see cref="target"/> over <see cref="duration"/> seconds.
    /// <see cref="start"/> is applied when the scene starts. The skybox material is copied, so the asset is
    /// never changed. Update runs only while blending.
    /// </summary>
    public class AtmosphereShift : MonoBehaviour
    {
        [Serializable]
        public struct Settings
        {
            [Tooltip("Exponential-squared fog density.")]
            public float fogDensity;
            public Color fogColor;
            [Tooltip("Directional light intensity.")]
            public float sunIntensity;
            public Color sunColor;
            [Tooltip("Flat ambient light colour.")]
            public Color ambientColor;
            [Tooltip("Skybox _Exposure (if the skybox has it).")]
            public float skyExposure;
        }

        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        [Tooltip("The sun. Found automatically if empty.")]
        [SerializeField] private Light sun;
        [Tooltip("Start blending when this event is raised. Empty = only via Play().")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds of the blend.")]
        [SerializeField, Min(0.01f)] private float duration = 25f;
        [SerializeField] private Settings start = new()
        {
            fogDensity = 0.025f, fogColor = new Color(0.55f, 0.62f, 0.7f), sunIntensity = 1.1f,
            sunColor = new Color(1f, 0.96f, 0.88f), ambientColor = new Color(0.45f, 0.48f, 0.52f), skyExposure = 1f,
        };
        [SerializeField] private Settings target = new()
        {
            fogDensity = 0.065f, fogColor = new Color(0.2f, 0.25f, 0.25f), sunIntensity = 0.25f,
            sunColor = new Color(0.65f, 0.75f, 0.8f), ambientColor = new Color(0.13f, 0.15f, 0.16f), skyExposure = 0.25f,
        };

        private Material _sky;
        private float _t;

        private void Awake()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty(ExposureId))
            {
                _sky = new Material(RenderSettings.skybox) { name = RenderSettings.skybox.name + " (runtime)" };
                RenderSettings.skybox = _sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Apply(start);
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
            if (_sky != null) Destroy(_sky);
        }

        private void OnEvent(int _) => Play();

        public void Play()
        {
            if (enabled) return;
            _t = 0f;
            enabled = true;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / duration);
            u = u * u * (3f - 2f * u);
            Apply(Lerp(start, target, u));
            if (_t >= duration) enabled = false;
        }

        private static Settings Lerp(Settings a, Settings b, float u) => new()
        {
            fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, u),
            fogColor = Color.Lerp(a.fogColor, b.fogColor, u),
            sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, u),
            sunColor = Color.Lerp(a.sunColor, b.sunColor, u),
            ambientColor = Color.Lerp(a.ambientColor, b.ambientColor, u),
            skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, u),
        };

        private void Apply(Settings s)
        {
            RenderSettings.fogDensity = s.fogDensity;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.ambientLight = s.ambientColor;
            if (sun != null)
            {
                sun.intensity = s.sunIntensity;
                sun.color = s.sunColor;
            }
            if (_sky != null) _sky.SetFloat(ExposureId, s.skyExposure);
        }
    }
}
