using Lochness.Dialogue;
using Lochness.Encounter;
using Lochness.Events;
using Lochness.Quests;
using Lochness.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Revolver Encounter (after Setup Quests, Setup Dialogues, Setup Fish Bag):
    /// first-catch monologue ends → the monster (red capsule) rises ahead of the boat → quest "Draw the revolver"
    /// with the "Press [1]…" hint → empty click → inner voice "the bullets are in my backpack" → E on the
    /// backpack (RowBoat/Bag) loads it → 3 hits → white screen.
    /// Creates the event / quest / dialogue assets, the revolver rig under the camera target, the monster,
    /// the AmmoSource on the bag, the quest giver, the dialogue trigger and the HUD elements.
    /// Safe to re-run: existing assets and objects are reused, values tuned by hand are not overwritten.
    /// </summary>
    public static class RevolverEncounterSetupTool
    {
        private const string EventsFolder = "Assets/_Data/Events";
        private const string QuestsFolder = "Assets/_Data/Quests";
        private const string DialoguesFolder = "Assets/_Data/Dialogues";
        private const string MaterialsFolder = "Assets/_Assets/Materials";

        private const string MonologuePath = DialoguesFolder + "/Dialogue_FirstCatchMonologue.asset";
        private const string EmptyDialoguePath = DialoguesFolder + "/Dialogue_RevolverEmpty.asset";
        private const string DrawQuestPath = QuestsFolder + "/Quest_DrawRevolver.asset";
        private const string ShootQuestPath = QuestsFolder + "/Quest_ShootMonster.asset";
        private const string MonsterMaterialPath = MaterialsFolder + "/MonsterPlaceholder.mat";
        private const string RevolverModelPath = "Assets/_Assets/3D Models/Fishing/Revolver/CobaltPeacemaker.fbx";

        private const string CameraTargetPath = "Player/CameraTarget";
        private const string BagPath = "RowBoat/Bag";
        private const string BoatName = "RowBoat";
        private const string HudName = "HUD";

        [MenuItem("Tools/Lochness/Setup Revolver Encounter")]
        public static void Setup()
        {
            EnsureFolder(EventsFolder);
            EnsureFolder(QuestsFolder);
            EnsureFolder(DialoguesFolder);
            EnsureFolder(MaterialsFolder);

            // ---------------------------------------------------------------- events
            GameEvent monologueFinished = Event("DialogueFinished_FirstCatchMonologue", "The inner monologue after \"First Catch\" has finished. The monster appears.");
            GameEvent monsterAppeared = Event("MonsterAppeared", "The monster has risen out of the water. Starts the \"draw the revolver\" quest.");
            GameEvent revolverUnlocked = Event("RevolverUnlocked", "The revolver becomes available (1 draws it). Raised when Quest_DrawRevolver starts.");
            GameEvent revolverDrawn = Event("RevolverDrawn", "The player drew the revolver (1).");
            GameEvent revolverFired = Event("RevolverFired", "A live round was fired.");
            GameEvent revolverDryFired = Event("RevolverDryFired", "The trigger was pulled on an empty cylinder.");
            GameEvent revolverLoaded = Event("RevolverLoaded", "The revolver was loaded from the backpack (amount = rounds).");
            GameEvent monsterHit = Event("MonsterHit", "A shot hit the monster.");
            GameEvent monsterKilled = Event("MonsterKilled", "The monster took its last hit. The ending (white flash).");

            // ---------------------------------------------------------------- dialogues
            var monologue = AssetDatabase.LoadAssetAtPath<DialogueDefinition>(MonologuePath);
            if (monologue != null) SetRefIfEmpty(monologue, "finishedEvent", monologueFinished);
            else Debug.LogWarning("Setup Revolver Encounter: Dialogue_FirstCatchMonologue not found — run Setup Dialogues first.");

            DialogueDefinition empty = LoadOrCreate<DialogueDefinition>(EmptyDialoguePath, d =>
            {
                var so = new SerializedObject(d);
                SetLines(so.FindProperty("lines"), "Damn it! It's empty!", "The bullets... they're in my backpack.");
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // ---------------------------------------------------------------- quests
            QuestDefinition shoot = LoadOrCreate<QuestDefinition>(ShootQuestPath, q =>
            {
                var so = new SerializedObject(q);
                so.FindProperty("title").stringValue = "Defend Yourself";
                so.FindProperty("description").stringValue = "Shoot the creature before it reaches the boat.";
                SetObjective(so, "Shoot the creature", monsterHit, 3, true);
                so.FindProperty("completeDelay").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
            QuestDefinition draw = LoadOrCreate<QuestDefinition>(DrawQuestPath, q =>
            {
                var so = new SerializedObject(q);
                so.FindProperty("title").stringValue = "Something in the Water";
                so.FindProperty("description").stringValue = "Something huge has risen from the lake. Get the revolver out.";
                SetObjective(so, "Draw the revolver", revolverDrawn, 1, false);
                so.FindProperty("screenHint").stringValue = "Press [1] to draw your weapon";
                so.FindProperty("startedEvent").objectReferenceValue = revolverUnlocked;
                so.FindProperty("completeDelay").floatValue = 0.3f;
                so.FindProperty("nextQuest").objectReferenceValue = shoot;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            Material monsterMat = LoadOrCreateMaterial();
            AssetDatabase.SaveAssets();

            // ---------------------------------------------------------------- scene
            GameObject hud = GameObject.Find(HudName);
            if (hud == null || hud.GetComponent<Canvas>() == null)
            {
                Debug.LogError($"Setup Revolver Encounter: canvas '{HudName}' not found in the active scene.");
                return;
            }

            Image crosshair = SetupCrosshair(hud);
            SetupRevolver(crosshair, revolverUnlocked, revolverDrawn, revolverFired, revolverDryFired, revolverLoaded);
            SetupBag();
            SetupMonster(monsterMat, monologueFinished, monsterAppeared, monsterHit, monsterKilled);
            SetupQuestGiver(draw, monsterAppeared);
            SetupDialogueTrigger(empty, revolverDryFired);
            SetupHudText(hud, "ScreenHint", -150f, 30).GetOrAdd<ScreenHintUI>();
            SetupHudText(hud, "AmmoPrompt", -90f, 28).GetOrAdd<AmmoPromptUI>();
            SetupEndingFlash(hud, monsterKilled);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Setup Revolver Encounter: done. Save the scene.");
        }

        // ==================================================================== scene parts

        private static void SetupRevolver(Image crosshair, GameEvent unlock, GameEvent drawn, GameEvent fired,
            GameEvent dry, GameEvent loaded)
        {
            GameObject camTarget = GameObject.Find(CameraTargetPath);
            if (camTarget == null)
            {
                Debug.LogError($"Setup Revolver Encounter: '{CameraTargetPath}' not found.");
                return;
            }
            // Keep the held model on the ViewModel layer once Setup View Model has run.
            int viewModel = LayerMask.NameToLayer(ViewModelSetupTool.ViewModelLayer);
            int layer = viewModel >= 0 ? viewModel : camTarget.layer;
            bool created = camTarget.transform.Find("RevolverRig") == null;
            GameObject rig = GetOrCreateChild(camTarget.transform, "RevolverRig", layer);
            if (created)
            {
                // The hand: right of and below the eyes; the barrel converges slightly towards the centre.
                rig.transform.SetLocalPositionAndRotation(new Vector3(0.16f, -0.27f, 0.22f), Quaternion.Euler(0f, -2f, 0f));
            }

            GameObject pivot = GetOrCreateChild(rig.transform, "Pivot", layer);
            Transform model = pivot.transform.Find("CobaltPeacemaker");
            if (model == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RevolverModelPath);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot.transform);
                Undo.RegisterCreatedObjectUndo(go, "Create revolver model");
                model = go.transform;
                // Grip (≈ y −0.11, z −0.12 in the model) at the pivot = the hand; barrel along +Z.
                model.SetLocalPositionAndRotation(new Vector3(0f, 0.11f, 0.12f), Quaternion.identity);
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            bool newMuzzle = model.Find("Muzzle") == null;
            GameObject muzzle = GetOrCreateChild(model, "Muzzle", layer);
            if (newMuzzle) muzzle.transform.localPosition = new Vector3(0f, 0.043f, 0.25f);

            bool newLight = muzzle.transform.Find("MuzzleFlash") == null;
            GameObject flash = GetOrCreateChild(muzzle.transform, "MuzzleFlash", layer);
            Light light = flash.GetComponent<Light>();
            if (light == null) light = Undo.AddComponent<Light>(flash);
            if (newLight)
            {
                flash.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                light.type = LightType.Point;
                light.range = 6f;
                light.intensity = 6f;
                light.color = new Color(1f, 0.78f, 0.45f);
                light.shadows = LightShadows.None;
                light.enabled = false;
            }

            RevolverController rc = rig.GetOrAdd<RevolverController>();
            var so = new SerializedObject(rc);
            SetIfNull(so, "pivot", pivot.transform);
            SetIfNull(so, "muzzle", muzzle.transform);
            SetIfNull(so, "muzzleLight", light);
            SetIfNull(so, "crosshair", crosshair);
            SetIfNull(so, "unlockEvent", unlock);
            SetIfNull(so, "drawnEvent", drawn);
            SetIfNull(so, "firedEvent", fired);
            SetIfNull(so, "dryFireEvent", dry);
            SetIfNull(so, "loadedEvent", loaded);
            so.ApplyModifiedProperties();
            pivot.SetActive(false); // shown by the controller when drawn
        }

        private static void SetupBag()
        {
            GameObject bag = GameObject.Find(BagPath);
            if (bag == null)
            {
                Debug.LogWarning($"Setup Revolver Encounter: '{BagPath}' not found — no ammo source.");
                return;
            }
            if (bag.GetComponentInChildren<Collider>() == null) Undo.AddComponent<BoxCollider>(bag);
            bag.GetOrAdd<AmmoSource>();
        }

        private static void SetupMonster(Material mat, GameEvent appear, GameEvent appeared, GameEvent hit, GameEvent killed)
        {
            Monster monster = Object.FindAnyObjectByType<Monster>(FindObjectsInactive.Include);
            GameObject root;
            if (monster == null)
            {
                root = new GameObject("Monster");
                Undo.RegisterCreatedObjectUndo(root, "Create Monster");
                root.transform.position = new Vector3(0f, 0f, -25f);
                monster = root.AddComponent<Monster>();
            }
            else root = monster.gameObject;

            Transform body = root.transform.Find("Body");
            if (body == null)
            {
                GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule); // CapsuleCollider included
                Undo.RegisterCreatedObjectUndo(capsule, "Create Monster body");
                capsule.name = "Body";
                capsule.transform.SetParent(root.transform, false);
                // 5 m tall, 1.5 m wide; 1 m of it stays under the water.
                capsule.transform.localScale = new Vector3(1.5f, 2.5f, 1.5f);
                capsule.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                body = capsule.transform;
            }
            var renderer = body.GetComponent<Renderer>();
            // The primitive comes with the pipeline's default material ("Lit" in URP): replace it, keep a hand-picked one.
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            Material defaultMat = pipeline != null ? pipeline.defaultMaterial : null;
            if (renderer != null && (renderer.sharedMaterial == null || renderer.sharedMaterial == defaultMat
                                     || renderer.sharedMaterial.name is "Lit" or "Default-Material"))
                renderer.sharedMaterial = mat;
            body.gameObject.SetActive(false);

            var so = new SerializedObject(monster);
            SetIfNull(so, "body", body);
            SetIfNull(so, "appearEvent", appear);
            SetIfNull(so, "anchor", GameObject.Find(BoatName) != null ? GameObject.Find(BoatName).transform : null);
            SetIfNull(so, "appearedEvent", appeared);
            SetIfNull(so, "hitEvent", hit);
            SetIfNull(so, "killedEvent", killed);
            so.ApplyModifiedProperties();
        }

        private static void SetupQuestGiver(QuestDefinition quest, GameEvent trigger)
        {
            QuestManager manager = Object.FindAnyObjectByType<QuestManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("Setup Revolver Encounter: no QuestManager — run Setup Quests first.");
                return;
            }
            foreach (QuestGiver g in manager.GetComponents<QuestGiver>())
                if (new SerializedObject(g).FindProperty("quest").objectReferenceValue == quest) return;

            var giver = Undo.AddComponent<QuestGiver>(manager.gameObject);
            var so = new SerializedObject(giver);
            so.FindProperty("quest").objectReferenceValue = quest;
            so.FindProperty("giveOnEvent").objectReferenceValue = trigger;
            so.FindProperty("eventDelay").floatValue = 0.3f;
            so.ApplyModifiedProperties();
        }

        private static void SetupDialogueTrigger(DialogueDefinition dialogue, GameEvent trigger)
        {
            DialogueManager manager = Object.FindAnyObjectByType<DialogueManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("Setup Revolver Encounter: no DialogueManager — run Setup Dialogues first.");
                return;
            }
            foreach (DialogueTrigger t in manager.GetComponents<DialogueTrigger>())
                if (new SerializedObject(t).FindProperty("dialogue").objectReferenceValue == dialogue) return;

            var trig = Undo.AddComponent<DialogueTrigger>(manager.gameObject);
            var so = new SerializedObject(trig);
            so.FindProperty("dialogue").objectReferenceValue = dialogue;
            so.FindProperty("triggerEvent").objectReferenceValue = trigger;
            so.FindProperty("delay").floatValue = 0.1f;
            so.FindProperty("playOnce").boolValue = true;
            so.FindProperty("interrupt").boolValue = true;
            so.ApplyModifiedProperties();
        }

        // ==================================================================== HUD

        private static Image SetupCrosshair(GameObject hud)
        {
            bool created = hud.transform.Find("Crosshair") == null;
            GameObject go = GetOrCreateChild(hud.transform, "Crosshair", hud.layer, typeof(RectTransform));
            Image img = go.GetOrAdd<Image>();
            if (created)
            {
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(6f, 6f);
                img.color = new Color(1f, 1f, 1f, 0.85f);
                img.raycastTarget = false;
                var outline = Undo.AddComponent<Outline>(go);
                outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
                outline.effectDistance = new Vector2(1f, -1f);
            }
            img.enabled = false;
            return img;
        }

        private static GameObject SetupHudText(GameObject hud, string name, float y, int size)
        {
            bool created = hud.transform.Find(name) == null;
            GameObject go = GetOrCreateChild(hud.transform, name, hud.layer, typeof(RectTransform));
            if (created)
            {
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, y);
                rect.sizeDelta = new Vector2(900f, 50f);
            }
            Text text = go.GetComponent<Text>();
            if (text == null)
            {
                text = Undo.AddComponent<Text>(go);
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = size;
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
            return go;
        }

        private static void SetupEndingFlash(GameObject hud, GameEvent trigger)
        {
            GameObject go = GetOrCreateChild(hud.transform, "EndingFlash", hud.layer, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image img = go.GetOrAdd<Image>();
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            EndingFlash flash = go.GetOrAdd<EndingFlash>();
            var so = new SerializedObject(flash);
            SetIfNull(so, "triggerEvent", trigger);
            so.ApplyModifiedProperties();
            go.transform.SetAsLastSibling();
        }

        // ==================================================================== helpers

        private static GameEvent Event(string name, string description) =>
            LoadOrCreate<GameEvent>($"{EventsFolder}/{name}.asset", e =>
            {
                var so = new SerializedObject(e);
                so.FindProperty("description").stringValue = description;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

        private static void SetObjective(SerializedObject so, string text, GameEvent progress, int required, bool showProgress)
        {
            SerializedProperty list = so.FindProperty("objectives");
            list.arraySize = 1;
            SerializedProperty o = list.GetArrayElementAtIndex(0);
            o.FindPropertyRelative("description").stringValue = text;
            o.FindPropertyRelative("progressEvent").objectReferenceValue = progress;
            o.FindPropertyRelative("required").intValue = required;
            o.FindPropertyRelative("alwaysShowProgress").boolValue = showProgress;
        }

        private static void SetLines(SerializedProperty lines, params string[] texts)
        {
            lines.arraySize = texts.Length;
            for (int i = 0; i < texts.Length; i++)
            {
                SerializedProperty l = lines.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("speaker").stringValue = string.Empty; // inner voice
                l.FindPropertyRelative("text").stringValue = texts[i];
                l.FindPropertyRelative("charactersPerSecond").floatValue = 0f;
                l.FindPropertyRelative("holdTime").floatValue = -1f;
            }
        }

        private static void SetRefIfEmpty(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p.objectReferenceValue != null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetIfNull(SerializedObject so, string property, Object value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p != null && p.objectReferenceValue == null) p.objectReferenceValue = value;
        }

        private static Material LoadOrCreateMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MonsterMaterialPath);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "MonsterPlaceholder" };
            mat.SetColor("_BaseColor", new Color(0.8f, 0.05f, 0.05f));
            mat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(mat, MonsterMaterialPath);
            return mat;
        }

        private static GameObject GetOrCreateChild(Transform parent, string name, int layer, params System.Type[] components)
        {
            Transform t = parent.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name, components) { layer = layer };
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            init?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static T GetOrAdd<T>(this GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }
    }
}
