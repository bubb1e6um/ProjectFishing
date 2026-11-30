using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Fishing
{
    /// <summary>
    /// "[E] Put the fish in the bag" under the screen centre while the player holds a fish and looks at a
    /// <see cref="FishBag"/>. Legacy uGUI Text, default Unity font. Text is set only when the aimed bag changes.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class FishBagPromptUI : MonoBehaviour
    {
        [Tooltip("Found automatically if empty.")]
        [SerializeField] private FishingBiteController bite;
        [Tooltip("Offset from the screen centre, in canvas reference pixels.")]
        [SerializeField] private Vector2 offsetFromCenter = new(0f, -90f);

        private Text _text;
        private FishBag _shown;

        private void Awake()
        {
            _text = GetComponent<Text>();
            if (bite == null) bite = FindAnyObjectByType<FishingBiteController>(FindObjectsInactive.Include);
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offsetFromCenter;
            _text.enabled = false;
        }

        private void LateUpdate()
        {
            FishBag bag = bite != null && bite.isActiveAndEnabled ? bite.AimedBag : null;
            if (bag == _shown) return;
            _shown = bag;
            if (bag != null) _text.text = bag.Prompt;
            _text.enabled = bag != null;
        }
    }
}
