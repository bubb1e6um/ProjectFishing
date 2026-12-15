using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lochness.UI
{
    /// <summary>
    /// Look of a text-only menu button: on hover or selection the label turns <see cref="highlightColor"/>,
    /// gets a "&gt; " marker and slides left a little. Works on unscaled time (the pause menu runs at timeScale 0).
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Text label;
        [SerializeField] private Color normalColor = new(0.85f, 0.88f, 0.9f, 1f);
        [SerializeField] private Color highlightColor = new(1f, 0.82f, 0.45f, 1f);
        [SerializeField] private string marker = "> ";
        [Tooltip("Pixels the label slides left when highlighted.")]
        [SerializeField] private float slide = 18f;
        [SerializeField, Min(0.01f)] private float speed = 14f;

        private string _text;
        private Vector2 _basePos;
        private bool _hover;
        private bool _selected;
        private float _t;

        private void Awake()
        {
            if (label == null) label = GetComponentInChildren<Text>();
            _text = label != null ? label.text : "";
            if (label != null) _basePos = label.rectTransform.anchoredPosition;
        }

        private void OnEnable()
        {
            _hover = _selected = false;
            _t = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e) => _hover = true;
        public void OnPointerExit(PointerEventData e) => _hover = false;
        public void OnSelect(BaseEventData e) => _selected = true;
        public void OnDeselect(BaseEventData e) => _selected = false;

        private void Update()
        {
            float target = _hover || _selected ? 1f : 0f;
            if (Mathf.Approximately(_t, target)) return;
            _t = Mathf.MoveTowards(_t, target, speed * Time.unscaledDeltaTime);
            Apply();
        }

        private void Apply()
        {
            if (label == null) return;
            label.color = Color.Lerp(normalColor, highlightColor, _t);
            label.text = _t > 0.5f ? marker + _text : _text;
            label.rectTransform.anchoredPosition = _basePos + Vector2.left * (slide * _t);
        }
    }
}
