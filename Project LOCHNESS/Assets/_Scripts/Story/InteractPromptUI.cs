using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Story
{
    /// <summary>
    /// "[E] ..." under the screen centre while the player looks at a usable <see cref="Interactable"/>.
    /// Legacy uGUI Text; the text is set only when the aimed object changes.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class InteractPromptUI : MonoBehaviour
    {
        [Tooltip("Found automatically if empty.")]
        [SerializeField] private PlayerInteractor interactor;
        [Tooltip("Offset from the screen centre, in canvas reference pixels.")]
        [SerializeField] private Vector2 offsetFromCenter = new(0f, -90f);

        private Text _text;
        private Interactable _shown;

        private void Awake()
        {
            _text = GetComponent<Text>();
            if (interactor == null) interactor = FindAnyObjectByType<PlayerInteractor>(FindObjectsInactive.Include);
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offsetFromCenter;
            _text.enabled = false;
        }

        private void LateUpdate()
        {
            Interactable aimed = interactor != null && interactor.isActiveAndEnabled ? interactor.Aimed : null;
            if (aimed == _shown) return;
            _shown = aimed;
            if (aimed != null) _text.text = aimed.Prompt;
            _text.enabled = aimed != null;
        }
    }
}
