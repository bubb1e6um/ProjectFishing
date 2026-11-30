using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Dialogue
{
    /// <summary>
    /// Dialogue box at the bottom of the screen, centred (legacy uGUI Text, default Unity font):
    /// speaker name above (hidden for the inner voice), the line below, typed by <see cref="TextReveal"/>.
    /// Inner voice is italic and tinted. The box fades in / out with a CanvasGroup.
    /// Driven by <see cref="DialogueManager"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class DialogueUI : MonoBehaviour
    {
        [SerializeField] private Text speakerText;
        [SerializeField] private Text lineText;
        [SerializeField] private TextReveal reveal;

        [Header("Layout")]
        [Tooltip("Distance from the bottom screen edge, in canvas reference pixels.")]
        [SerializeField] private float bottomMargin = 70f;
        [Tooltip("Size of the dialogue box, in canvas reference pixels.")]
        [SerializeField] private Vector2 size = new(1300f, 190f);

        [Header("Look")]
        [SerializeField] private Color speakerColor = new(1f, 0.85f, 0.45f, 1f);
        [SerializeField] private Color lineColor = Color.white;
        [Tooltip("Text colour of the inner voice (no speaker).")]
        [SerializeField] private Color innerVoiceColor = new(0.82f, 0.88f, 1f, 1f);
        [Tooltip("Inner voice is written in italics.")]
        [SerializeField] private bool innerVoiceItalic = true;
        [Tooltip("Seconds to fade the box in / out.")]
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.25f;

        private CanvasGroup _group;
        private float _targetAlpha;

        public bool IsShown => _targetAlpha > 0f;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _group.alpha = _targetAlpha = 0f;
            if (lineText != null && reveal == null) reveal = lineText.GetComponent<TextReveal>();
            ApplyLayout();
            Clear();
            enabled = false; // Update only while fading
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // RectTransform can't be changed inside OnValidate (SendMessage warning) — do it right after.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null) ApplyLayout();
            };
        }
#endif

        /// <summary>Shows a new line with nothing typed yet. <paramref name="speaker"/> null/empty = inner voice.</summary>
        public void ShowLine(string speaker, string text)
        {
            bool inner = string.IsNullOrWhiteSpace(speaker);
            if (speakerText != null)
            {
                speakerText.text = inner ? string.Empty : speaker;
                speakerText.color = speakerColor;
                speakerText.enabled = !inner;
            }
            if (lineText != null)
            {
                lineText.text = text;
                lineText.color = inner ? innerVoiceColor : lineColor;
                lineText.fontStyle = inner && innerVoiceItalic ? FontStyle.Italic : FontStyle.Normal;
                lineText.enabled = true;
            }
            SetVisibleCharacters(0);
            FadeTo(1f);
        }

        public void SetVisibleCharacters(int count)
        {
            if (reveal != null) reveal.VisibleCharacters = count;
        }

        /// <summary>Empties the box between lines but keeps it on screen.</summary>
        public void HideLine() => Clear();

        /// <summary>Fades the whole box out.</summary>
        public void Hide() => FadeTo(0f);

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, Time.deltaTime / fadeDuration);
            if (!Mathf.Approximately(_group.alpha, _targetAlpha)) return;
            _group.alpha = _targetAlpha;
            if (_targetAlpha <= 0f) Clear();
            enabled = false;
        }

        private void FadeTo(float alpha)
        {
            _targetAlpha = alpha;
            enabled = !Mathf.Approximately(_group.alpha, alpha);
        }

        private void Clear()
        {
            if (speakerText != null) speakerText.enabled = false;
            if (lineText != null) lineText.enabled = false;
        }

        private void ApplyLayout()
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, bottomMargin);
            rect.sizeDelta = size;
        }
    }
}
