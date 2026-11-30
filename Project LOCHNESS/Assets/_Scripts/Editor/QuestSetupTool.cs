using System.Collections.Generic;
using Lochness.Events;
using Lochness.Player;
using Lochness.Quests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Quests: the test quest "catch 3 fish" with everything it needs —
    /// the FishCaught event (hooked to PlayerFishCounter), the quest asset, QuestManager, the quest text
    /// in the top-right corner of the HUD.
    /// Safe to re-run: existing assets and objects are reused, values tuned by hand are not overwritten.
    /// </summary>
    public static class QuestSetupTool
    {
        private const string EventsFolder = "Assets/_Data/Events";
        private const string QuestsFolder = "Assets/_Data/Quests";

        private const string FishCaughtEventPath = EventsFolder + "/FishCaught.asset";
        private const string QuestPath = QuestsFolder + "/Quest_CatchThreeFish.asset";

        private const string ManagerName = "QuestSystem";
        private const string HudName = "HUD";
        private const string QuestTextName = "QuestText";

        [MenuItem("Tools/Lochness/Setup Quests")]
        public static void SetupQuests()
        {
            EnsureFolder(EventsFolder);
            EnsureFolder(QuestsFolder);

            GameEvent fishCaught = LoadOrCreate<GameEvent>(FishCaughtEventPath, e =>
            {
                var so = new SerializedObject(e);
                so.FindProperty("description").stringValue = "PlayerFishCounter: a fish was taken off the hook and put in the bag (amount = number of fish).";
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            QuestDefinition quest = LoadOrCreate<QuestDefinition>(QuestPath, q =>
            {
                var so = new SerializedObject(q);
                so.FindProperty("id").stringValue = "catch_three_fish";
                so.FindProperty("title").stringValue = "First Catch";
                so.FindProperty("description").stringValue = "Catch three fish and put them in the bag on the boat.";
                SerializedProperty objectives = so.FindProperty("objectives");
                objectives.arraySize = 1;
                SerializedProperty o = objectives.GetArrayElementAtIndex(0);
                o.FindPropertyRelative("description").stringValue = "Catch fish and put them in the bag";
                o.FindPropertyRelative("progressEvent").objectReferenceValue = fishCaught;
                o.FindPropertyRelative("required").intValue = 3;
                o.FindPropertyRelative("alwaysShowProgress").boolValue = true;
                so.FindProperty("completeDelay").floatValue = 1.5f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            AssetDatabase.SaveAssets();

            HookFishCounter(fishCaught);
            SetupManager(quest);
            SetupHud();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Setup Quests: done. Save the scene.");
        }

        private static void HookFishCounter(GameEvent fishCaught)
        {
            PlayerFishCounter counter = Object.FindAnyObjectByType<PlayerFishCounter>(FindObjectsInactive.Include);
            if (counter == null)
            {
                Debug.LogWarning("Setup Quests: no PlayerFishCounter in the scene, FishCaught is not raised by anything.");
                return;
            }
            var so = new SerializedObject(counter);
            SerializedProperty p = so.FindProperty("fishCaughtEvent");
            if (p.objectReferenceValue == null)
            {
                p.objectReferenceValue = fishCaught;
                so.ApplyModifiedProperties();
            }
        }

        private static void SetupManager(QuestDefinition quest)
        {
            QuestManager manager = Object.FindAnyObjectByType<QuestManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                var go = new GameObject(ManagerName);
                Undo.RegisterCreatedObjectUndo(go, "Create QuestSystem");
                manager = go.AddComponent<QuestManager>();
            }
            var so = new SerializedObject(manager);
            SerializedProperty list = so.FindProperty("startingQuests");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == quest) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = quest;
            so.ApplyModifiedProperties();
        }

        private static void SetupHud()
        {
            GameObject hud = GameObject.Find(HudName);
            if (hud == null || hud.GetComponent<Canvas>() == null)
            {
                Debug.LogError($"Setup Quests: canvas '{HudName}' not found in the active scene.");
                return;
            }

            Transform t = hud.transform.Find(QuestTextName);
            GameObject go;
            if (t == null)
            {
                go = new GameObject(QuestTextName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create QuestText");
                go.transform.SetParent(hud.transform, false);
                go.layer = hud.layer;
            }
            else go = t.gameObject;

            Text text = go.GetComponent<Text>();
            if (text == null)
            {
                text = Undo.AddComponent<Text>(go);
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 30;
                text.lineSpacing = 1.1f;
                text.color = Color.white;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.text = string.Empty;
            }
            if (go.GetComponent<Shadow>() == null)
            {
                var shadow = Undo.AddComponent<Shadow>(go);
                shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            if (go.GetComponent<QuestHUD>() == null) Undo.AddComponent<QuestHUD>(go);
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
