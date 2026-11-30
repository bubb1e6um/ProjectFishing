using Lochness.Fishing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Fish Bag: FishBag on RowBoat/Bag (adds a BoxCollider if it has none)
    /// and the "[E] Put the fish in the bag" prompt on the HUD. Safe to re-run.
    /// </summary>
    public static class FishBagSetupTool
    {
        private const string BagPath = "RowBoat/Bag";
        private const string HudName = "HUD";
        private const string PromptName = "BagPrompt";

        [MenuItem("Tools/Lochness/Setup Fish Bag")]
        public static void SetupFishBag()
        {
            GameObject bag = GameObject.Find(BagPath);
            if (bag == null)
            {
                Debug.LogError($"Setup Fish Bag: '{BagPath}' not found in the active scene.");
                return;
            }
            if (bag.GetComponentInChildren<Collider>() == null) Undo.AddComponent<BoxCollider>(bag);
            if (bag.GetComponent<FishBag>() == null) Undo.AddComponent<FishBag>(bag);

            GameObject hud = GameObject.Find(HudName);
            if (hud == null || hud.GetComponent<Canvas>() == null)
            {
                Debug.LogError($"Setup Fish Bag: canvas '{HudName}' not found in the active scene.");
                return;
            }
            Transform t = hud.transform.Find(PromptName);
            GameObject go;
            if (t == null)
            {
                go = new GameObject(PromptName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create BagPrompt");
                go.transform.SetParent(hud.transform, false);
                go.layer = hud.layer;
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, -90f);
                rect.sizeDelta = new Vector2(800f, 50f);
            }
            else go = t.gameObject;

            Text text = go.GetComponent<Text>();
            if (text == null)
            {
                text = Undo.AddComponent<Text>(go);
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 28;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.supportRichText = false;
                text.raycastTarget = false;
                text.color = Color.white;
                text.text = string.Empty;
            }
            if (go.GetComponent<Shadow>() == null)
            {
                var shadow = Undo.AddComponent<Shadow>(go);
                shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            if (go.GetComponent<FishBagPromptUI>() == null) Undo.AddComponent<FishBagPromptUI>(go);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Setup Fish Bag: done. Save the scene.");
        }
    }
}
