using Lochness.Cutscenes;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Quests
{
    /// <summary>
    /// Shows the <see cref="QuestDefinition.ScreenHint"/> of the most recently started active quest just below
    /// the screen centre ("Press [1] to draw your weapon"). Hidden when no active quest has a hint, and while
    /// a cutscene hides the HUD. Legacy uGUI Text; the text is rebuilt only on quest events.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class ScreenHintUI : MonoBehaviour
    {
        [Tooltip("Offset from the screen centre, in canvas reference pixels.")]
        [SerializeField] private Vector2 offsetFromCenter = new(0f, -150f);

        private Text _text;
        private QuestManager _manager;
        private string _hint;

        private void Awake()
        {
            _text = GetComponent<Text>();
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offsetFromCenter;
            _text.enabled = false;
        }

        private void Start()
        {
            _manager = QuestManager.Instance;
            if (_manager == null) return;
            _manager.QuestStarted += OnQuestChanged;
            _manager.QuestCompleted += OnQuestChanged;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_manager == null) return;
            _manager.QuestStarted -= OnQuestChanged;
            _manager.QuestCompleted -= OnQuestChanged;
        }

        private void OnQuestChanged(Quest _) => Refresh();

        private void Refresh()
        {
            _hint = null;
            var quests = _manager.Quests;
            for (int i = quests.Count - 1; i >= 0; i--)
            {
                Quest q = quests[i];
                if (q.State != QuestState.Active || string.IsNullOrEmpty(q.Definition.ScreenHint)) continue;
                _hint = q.Definition.ScreenHint;
                break;
            }
            if (_hint != null) _text.text = _hint;
            _text.enabled = _hint != null && !Cutscene.IsHudHidden;
        }

        private void LateUpdate()
        {
            bool show = _hint != null && !Cutscene.IsHudHidden;
            if (_text.enabled != show) _text.enabled = show;
        }
    }
}
