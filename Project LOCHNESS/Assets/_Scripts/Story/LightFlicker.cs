using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Flickering light (campfire, TV screen): intensity follows smooth noise around its base value;
    /// an optional <see cref="flame"/> transform is scaled with it.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [Tooltip("Relative intensity change (0.3 = ±30%).")]
        [SerializeField, Range(0f, 1f)] private float amount = 0.3f;
        [Tooltip("Noise speed.")]
        [SerializeField, Min(0f)] private float speed = 6f;
        [Tooltip("Optional: scaled up and down with the light (the flame).")]
        [SerializeField] private Transform flame;

        private Light _light;
        private float _base;
        private Vector3 _flameScale;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _base = _light.intensity;
            if (flame != null) _flameScale = flame.localScale;
            _seed = Random.value * 100f;
        }

        private void Update()
        {
            float t = Time.time * speed + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 2f - 1f;          // slow wander
            n = 0.75f * n + 0.25f * (Mathf.PerlinNoise(t * 3.1f, 7f) * 2f - 1f); // fast crackle
            _light.intensity = _base * (1f + amount * n);
            if (flame != null)
                flame.localScale = new Vector3(_flameScale.x * (1f + 0.3f * amount * n),
                    _flameScale.y * (1f + amount * n), _flameScale.z * (1f + 0.3f * amount * n));
        }
    }
}
