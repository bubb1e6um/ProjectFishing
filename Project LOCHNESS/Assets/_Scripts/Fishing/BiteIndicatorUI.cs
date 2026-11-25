using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Fishing
{
    /// <summary>
    /// The "!" bite mark on the HUD: pops in (alpha 0→1 with a small scale overshoot) and fades out.
    /// Lives on a RectTransform under a Screen Space Overlay canvas, anchored to the screen centre.
    /// Switches itself off (no Update) while fully hidden.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class BiteIndicatorUI : MonoBehaviour
    {
        [SerializeField] private Image image;

        [Tooltip("Offset of the mark from the screen centre, in canvas reference pixels (negative x = left, positive y = up).")]
        [SerializeField] private Vector2 offsetFromCenter = new(-90f, 70f);
        [Tooltip("Default seconds for the mark to fade in (alpha 0 → 1) when Show() is called without a duration.")]
        [SerializeField, Min(0.01f)] private float fadeInDuration = 0.12f;
        [Tooltip("Seconds for the mark to fade out when hidden.")]
        [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.25f;
        [Tooltip("Scale at the start of the pop-in; settles to 1 as the mark becomes opaque.")]
        [SerializeField, Min(0f)] private float popStartScale = 1.8f;

        private RectTransform _rect;
        private float _alpha;
        private float _target;
        private float _currentFadeIn;

        public bool IsShown => _target > 0f;
        /// <summary>Current opacity 0..1.</summary>
        public float Alpha => _alpha;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            if (image == null) image = GetComponent<Image>();
            ApplyLayout();
            _alpha = _target = 0f;
            Apply();
            enabled = false;
        }

        private void OnValidate()
        {
            if (image == null) image = GetComponent<Image>();
            _rect = (RectTransform)transform;
            ApplyLayout();
        }

        /// <summary>Pop the mark in from fully transparent over the default fade-in time.</summary>
        public void Show() => Show(fadeInDuration);

        /// <summary>Pop the mark in from fully transparent; it becomes fully opaque after <paramref name="fadeIn"/> seconds.</summary>
        public void Show(float fadeIn)
        {
            _currentFadeIn = Mathf.Max(0.01f, fadeIn);
            _alpha = 0f;
            _target = 1f;
            Apply();
            enabled = true;
        }

        /// <summary>Fade the mark out (or remove it at once with <paramref name="instant"/>).</summary>
        public void Hide(bool instant = false)
        {
            _target = 0f;
            if (instant) _alpha = 0f;
            Apply();
            enabled = _alpha > 0f;
        }

        private void Update()
        {
            float duration = _target > _alpha ? _currentFadeIn : fadeOutDuration;
            _alpha = Mathf.MoveTowards(_alpha, _target, Time.deltaTime / duration);
            Apply();
            if (Mathf.Approximately(_alpha, _target)) enabled = false;
        }

        private void ApplyLayout()
        {
            if (_rect == null) return;
            _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.anchoredPosition = offsetFromCenter;
        }

        private void Apply()
        {
            if (image == null) return;
            Color c = image.color;
            c.a = _alpha;
            image.color = c;
            image.enabled = _alpha > 0f;

            // Pop only while appearing; a fading-out mark keeps its size.
            float k = 1f - (1f - _alpha) * (1f - _alpha); // ease-out
            float scale = _target > 0f ? Mathf.LerpUnclamped(popStartScale, 1f, k) : 1f;
            _rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
