using System.Collections.Generic;
using Lochness.Dialogue;
using Lochness.Events;
using Lochness.Quests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Dialogues: DialogueManager, the dialogue box at the bottom of the HUD,
    /// and the test inner monologue played when the "catch 3 fish" quest is completed
    /// (quest CompletedEvent → DialogueTrigger). Run Setup Quests first.
    /// Safe to re-run: existing assets and objects are reused, values tuned by hand are not overwritten.
    /// </summary>
    public static class DialogueSetupTool
    {
        private const string EventsFolder = "Assets/_Data/Events";
        private const string DialoguesFolder = "Assets/_Data/Dialogues";
        private const string QuestPath = "Assets/_Data/Quests/Quest_CatchThreeFish.asset";
        private const string QuestCompletedEventPath = EventsFolder + "/QuestCompleted_CatchThreeFish.asset";
        private const string MonologuePath = DialoguesFolder + "/Dialogue_FirstCatchMonologue.asset";

        private const string ManagerName = "DialogueSystem";
        private const string HudName = "HUD";
        private const string BoxName = "DialogueBox";
        private const string SpeakerName = "Speaker";
        private const string LineName = "Line";
        private const float SpeakerHeight = 42f;

        [MenuItem("Tools/Lochness/Setup Dialogues")]
        public static void SetupDialogues()
        {
            EnsureFolder(EventsFolder);
            EnsureFolder(DialoguesFolder);

            GameEvent questCompleted = LoadOrCreate<GameEvent>(QuestCompletedEventPath, e =>
            {
                var so = new SerializedObject(e);
                so.FindProperty("description").stringValue = "Quest \"First Catch\" (catch 3 fish and put them in the bag) completed.";
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(QuestPath);
            if (quest != null)
            {
                var so = new SerializedObject(quest);
                SerializedProperty p = so.FindProperty("completedEvent");
                if (p.objectReferenceValue == null)
                {
                    p.objectReferenceValue = questCompleted;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(quest);
                }
            }
            else Debug.LogWarning("Setup Dialogues: quest asset not found — run Setup Quests first.");

            DialogueDefinition monologue = LoadOrCreate<DialogueDefinition>(MonologuePath, d =>
            {
                var so = new SerializedObject(d);
                SerializedProperty lines = so.FindProperty("lines");
                string[] texts =
                {
                    "Three fish... Not bad for the first morning.",
                    "But the water is far too quiet today.",
                    "As if the lake is holding its breath, waiting for something.",
                };
                lines.arraySize = texts.Length;
                for (int i = 0; i < texts.Length; i++)
                {
                    SerializedProperty l = lines.GetArrayElementAtIndex(i);
                    l.FindPropertyRelative("speaker").stringValue = string.Empty; // inner voice
                    l.FindPropertyRelative("text").stringValue = texts[i];
                    l.FindPropertyRelative("charactersPerSecond").floatValue = 0f;
                    l.FindPropertyRelative("holdTime").floatValue = -1f;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            AssetDatabase.SaveAssets();

            DialogueUI ui = SetupBox();
            SetupManager(ui, monologue, questCompleted);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Setup Dialogues: done. Save the scene.");
        }

        private static void SetupManager(DialogueUI ui, DialogueDefinition monologue, GameEvent trigger)
        {
            DialogueManager manager = Object.FindAnyObjectByType<DialogueManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                var go = new GameObject(ManagerName);
                Undo.RegisterCreatedObjectUndo(go, "Create DialogueSystem");
                manager = go.AddComponent<DialogueManager>();
            }
            var mso = new SerializedObject(manager);
            if (mso.FindProperty("ui").objectReferenceValue == null)
            {
                mso.FindProperty("ui").objectReferenceValue = ui;
                mso.ApplyModifiedProperties();
            }

            // The test trigger: quest completed → inner monologue.
            GameObject host = manager.gameObject;
            foreach (DialogueTrigger t in host.GetComponents<DialogueTrigger>())
                if (new SerializedObject(t).FindProperty("dialogue").objectReferenceValue == monologue) return;

            var trig = Undo.AddComponent<DialogueTrigger>(host);
            var tso = new SerializedObject(trig);
            tso.FindProperty("dialogue").objectReferenceValue = monologue;
            tso.FindProperty("triggerEvent").objectReferenceValue = trigger;
            tso.FindProperty("delay").floatValue = 0.3f;
            tso.FindProperty("playOnce").boolValue = true;
            tso.ApplyModifiedProperties();
        }

        private static DialogueUI SetupBox()
        {
            GameObject hud = GameObject.Find(HudName);
            if (hud == null || hud.GetComponent<Canvas>() == null)
            {
                Debug.LogError($"Setup Dialogues: canvas '{HudName}' not found in the active scene.");
                return null;
            }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject box = GetOrCreateChild(hud.transform, BoxName, hud.layer);
            if (box.GetComponent<CanvasGroup>() == null) Undo.AddComponent<CanvasGroup>(box);
            var boxRect = (RectTransform)box.transform;
            boxRect.anchorMin = boxRect.anchorMax = boxRect.pivot = new Vector2(0.5f, 0f);
            boxRect.anchoredPosition = new Vector2(0f, 70f);
            boxRect.sizeDelta = new Vector2(1300f, 190f);

            // Speaker: a strip along the top of the box.
            GameObject speakerGo = GetOrCreateChild(box.transform, SpeakerName, hud.layer);
            var sr = (RectTransform)speakerGo.transform;
            sr.anchorMin = new Vector2(0f, 1f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(0.5f, 1f);
            sr.anchoredPosition = Vector2.zero;
            sr.sizeDelta = new Vector2(0f, SpeakerHeight);
            Text speaker = speakerGo.GetComponent<Text>();
            if (speaker == null)
            {
                speaker = Undo.AddComponent<Text>(speakerGo);
                ConfigureText(speaker, font, 30, FontStyle.Bold);
            }
            if (speakerGo.GetComponent<Shadow>() == null) AddShadow(speakerGo);

            // Line: the rest of the box under the speaker strip. TextReveal must come before Shadow.
            GameObject lineGo = GetOrCreateChild(box.transform, LineName, hud.layer);
            var lr = (RectTransform)lineGo.transform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.pivot = new Vector2(0.5f, 1f);
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = new Vector2(0f, -(SpeakerHeight + 4f));
            Text line = lineGo.GetComponent<Text>();
            if (line == null)
            {
                line = Undo.AddComponent<Text>(lineGo);
                ConfigureText(line, font, 32, FontStyle.Normal);
                line.lineSpacing = 1.1f;
            }
            TextReveal reveal = lineGo.GetComponent<TextReveal>();
            if (reveal == null) reveal = Undo.AddComponent<TextReveal>(lineGo);
            if (lineGo.GetComponent<Shadow>() == null) AddShadow(lineGo);

            DialogueUI ui = box.GetComponent<DialogueUI>();
            if (ui == null) ui = Undo.AddComponent<DialogueUI>(box);
            var so = new SerializedObject(ui);
            if (so.FindProperty("speakerText").objectReferenceValue == null) so.FindProperty("speakerText").objectReferenceValue = speaker;
            if (so.FindProperty("lineText").objectReferenceValue == null) so.FindProperty("lineText").objectReferenceValue = line;
            if (so.FindProperty("reveal").objectReferenceValue == null) so.FindProperty("reveal").objectReferenceValue = reveal;
            so.ApplyModifiedProperties();
            return ui;
        }

        private static void ConfigureText(Text t, Font font, int size, FontStyle style)
        {
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = TextAnchor.UpperCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.color = Color.white;
            t.text = string.Empty;
        }

        private static void AddShadow(GameObject go)
        {
            var shadow = Undo.AddComponent<Shadow>(go);
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static GameObject GetOrCreateChild(Transform parent, string name, int layer)
        {
            Transform t = parent.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            return go;
        }

        private static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            init(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = new List<string>(path.Split('/'));
            string current = parts[0];
            for (int i = 1; i < parts.Count; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
