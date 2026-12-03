using System.Collections.Generic;
using System.Text;
using Lochness.Cutscenes;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Quests
{
    /// <summary>
    /// Quest list in the top-right corner of the HUD (legacy uGUI Text, default Unity font):
    ///   Title
    ///   Objective  1/3
    /// A completed quest stays on screen for a few seconds marked as done, then disappears.
    /// Hidden while a cutscene that hides the HUD plays. Text is rebuilt only when a quest changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class QuestHUD : MonoBehaviour
    {
        [SerializeField] private Text text;
        [Tooltip("Found automatically if empty.")]
        [SerializeField] private QuestManager manager;

        [Header("Layout")]
        [Tooltip("Distance from the top-right screen corner, in canvas reference pixels.")]
        [SerializeField] private Vector2 margin = new(40f, 40f);
        [Tooltip("Size of the text box, in canvas reference pixels.")]
        [SerializeField] private Vector2 size = new(700f, 400f);

        [Header("Look")]
        [SerializeField] private Color titleColor = new(1f, 0.85f, 0.45f, 1f);
        [SerializeField] private Color objectiveColor = Color.white;
        [SerializeField] private Color doneColor = new(0.6f, 0.9f, 0.6f, 1f);
        [Tooltip("Appended to the title of a completed quest.")]
        [SerializeField] private string completedSuffix = " — done";
        [Tooltip("Seconds a completed quest stays on the HUD.")]
        [SerializeField, Min(0f)] private float completedShowTime = 4f;

        private readonly List<Quest> _shown = new();
        private readonly List<float> _hideAt = new(); // per shown quest, in _visibleTime; +inf while active
        private readonly StringBuilder _sb = new(256);
        private string _titleHex, _objectiveHex, _doneHex;
        private bool _hudHidden;
        private float _visibleTime; // seconds the HUD has been on screen: completed quests don't time out during cutscenes

        private void Awake()
        {
            if (text == null) text = GetComponent<Text>();
            ApplyLayout();
            CacheColors();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (text == null) text = GetComponent<Text>();
            CacheColors();
            // RectTransform can't be changed inside OnValidate (SendMessage warning) — do it right after.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null) ApplyLayout();
            };
        }
#endif

        private void OnEnable()
        {
            if (manager == null) manager = QuestManager.Instance;
            if (manager == null) manager = FindAnyObjectByType<QuestManager>();
            if (manager != null)
            {
                manager.QuestStarted += OnQuestStarted;
                manager.QuestProgressed += OnQuestProgressed;
                manager.QuestCompleted += OnQuestCompleted;
                foreach (Quest q in manager.Quests)
                    if (q.State == QuestState.Active) Add(q);
            }
            Cutscene.AnyStarted += OnCutsceneChanged;
            Cutscene.AnyFinished += OnCutsceneChanged;
            _hudHidden = Cutscene.IsHudHidden;
            Rebuild();
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.QuestStarted -= OnQuestStarted;
                manager.QuestProgressed -= OnQuestProgressed;
                manager.QuestCompleted -= OnQuestCompleted;
            }
            Cutscene.AnyStarted -= OnCutsceneChanged;
            Cutscene.AnyFinished -= OnCutsceneChanged;
            _shown.Clear();
            _hideAt.Clear();
        }

        private void Update()
        {
            // Only completed quests time out; nothing else changes per frame.
            if (_hudHidden) return;
            _visibleTime += Time.deltaTime;
            bool removed = false;
            for (int i = _shown.Count - 1; i >= 0; i--)
            {
                if (_visibleTime < _hideAt[i]) continue;
                _shown.RemoveAt(i);
                _hideAt.RemoveAt(i);
                removed = true;
            }
            if (removed) Rebuild();
        }

        private void OnQuestStarted(Quest q)
        {
            Add(q);
            Rebuild();
        }

        private void OnQuestProgressed(Quest q, int _) => Rebuild();

        private void OnQuestCompleted(Quest q)
        {
            int i = _shown.IndexOf(q);
            if (i >= 0) _hideAt[i] = _visibleTime + completedShowTime;
            Rebuild();
        }

        private void OnCutsceneChanged(Cutscene _)
        {
            _hudHidden = Cutscene.IsHudHidden;
            Rebuild();
        }

        private void Add(Quest q)
        {
            if (_shown.Contains(q)) return;
            _shown.Add(q);
            _hideAt.Add(float.PositiveInfinity);
        }

        private void Rebuild()
        {
            if (text == null) return;
            _sb.Clear();
            for (int i = 0; i < _shown.Count; i++)
            {
                Quest q = _shown[i];
                if (_sb.Length > 0) _sb.Append('\n');

                _sb.Append("<b><color=#").Append(q.IsCompleted ? _doneHex : _titleHex).Append('>')
                   .Append(q.Definition.Title);
                if (q.IsCompleted) _sb.Append(completedSuffix);
                _sb.Append("</color></b>");

                for (int o = 0; o < q.ObjectiveCount; o++)
                {
                    QuestObjective obj = q.GetObjective(o);
                    bool done = q.IsCompleted || q.IsObjectiveDone(o);
                    _sb.Append("\n<color=#").Append(done ? _doneHex : _objectiveHex).Append('>')
                       .Append(obj.description);
                    if (!obj.hideProgress && (obj.required > 1 || obj.alwaysShowProgress))
                        _sb.Append("  ").Append(q.GetProgress(o)).Append('/').Append(obj.required);
                    _sb.Append("</color>");
                }
            }
            text.text = _sb.ToString();
            text.enabled = !_hudHidden && _sb.Length > 0;
        }

        private void ApplyLayout()
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-margin.x, -margin.y);
            rect.sizeDelta = size;
            if (text != null)
            {
                text.alignment = TextAnchor.UpperRight;
                text.supportRichText = true;
                text.raycastTarget = false;
            }
        }

        private void CacheColors()
        {
            _titleHex = ColorUtility.ToHtmlStringRGBA(titleColor);
            _objectiveHex = ColorUtility.ToHtmlStringRGBA(objectiveColor);
            _doneHex = ColorUtility.ToHtmlStringRGBA(doneColor);
        }
    }
}
