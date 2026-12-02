using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Weapons
{
    /// <summary>
    /// "[E] Load the revolver" under the screen centre while the revolver is drawn, not full and aimed at an
    /// <see cref="AmmoSource"/>. Legacy uGUI Text. Text is set only when the aimed source changes.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class AmmoPromptUI : MonoBehaviour
    {
        [Tooltip("Found automatically if empty.")]
        [SerializeField] private RevolverController revolver;
        [Tooltip("Offset from the screen centre, in canvas reference pixels.")]
        [SerializeField] private Vector2 offsetFromCenter = new(0f, -90f);

        private Text _text;
        private AmmoSource _shown;

        private void Awake()
        {
            _text = GetComponent<Text>();
            if (revolver == null) revolver = FindAnyObjectByType<RevolverController>(FindObjectsInactive.Include);
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offsetFromCenter;
            _text.enabled = false;
        }

        private void LateUpdate()
        {
            AmmoSource source = revolver != null && revolver.isActiveAndEnabled ? revolver.AimedAmmo : null;
            if (source == _shown) return;
            _shown = source;
            if (source != null) _text.text = source.Prompt;
            _text.enabled = source != null;
        }
    }
}
