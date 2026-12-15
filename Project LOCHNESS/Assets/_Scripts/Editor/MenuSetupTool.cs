using System.Collections.Generic;
using System.IO;
using Lochness.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools → Lochness → Setup Menus. Builds the main menu UI in <c>Scenes/MainMenu</c> (object <c>MainMenuUI</c>,
    /// rebuilt on every run — the rest of the scene is left alone), the pause menu prefab
    /// <c>Resources/UI/PauseMenu</c> (spawned in game scenes by <see cref="PauseMenu"/>), and puts MainMenu first in
    /// Build Settings. All text uses Geist Pixel; the menus sit on the right side of the screen.
    /// </summary>
    public static class MenuSetupTool
    {
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string PausePrefabPath = "Assets/Resources/UI/PauseMenu.prefab";
        private const string GradientPath = "Assets/_Assets/UI/MenuShade.png";
        private const string FontPath = "Assets/_Assets/Fonts/GeistPixel/GeistPixel-Regular.ttf";
        private const string RootName = "MainMenuUI";

        private static readonly Color TextColor = new(0.85f, 0.88f, 0.9f, 1f);
        private static readonly Color DimText = new(0.6f, 0.65f, 0.7f, 1f);
        private static readonly Color Accent = new(1f, 0.82f, 0.45f, 1f);
        private static readonly Color TrackColor = new(1f, 1f, 1f, 0.18f);

        // Everything is laid out from the right edge of a 1920×1080 reference screen.
        private const float RightMargin = 160f;
        private const float RowWidth = 900f;

        private static Font _font;

        [MenuItem("Tools/Lochness/Setup Menus")]
        public static void SetupMenus()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Run();
        }

        /// <summary>The work itself, without the save prompt (for scripted runs with no modified scenes).</summary>
        public static void Run()
        {
            _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (_font == null) Debug.LogWarning($"Setup Menus: font not found at {FontPath}.");
            Sprite shade = EnsureGradient();
            BuildPausePrefab(shade);
            BuildMainMenu(shade);
            AddToBuildSettings();
            Debug.Log("Setup Menus: main menu, pause menu prefab and Build Settings are ready.");
        }

        // ---------------------------------------------------------------- main menu

        private static void BuildMainMenu(Sprite shade)
        {
            var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == RootName) Object.DestroyImmediate(r);

            GameObject root = NewCanvas(RootName, 10);
            var group = root.AddComponent<CanvasGroup>();
            AddShade(root.transform, shade);
            AddTitle(root.transform, 330f);

            // Main buttons.
            GameObject main = NewPanel(root.transform, "Main");
            Button start = AddButton(main.transform, "Start", "START", 30f);
            Button settings = AddButton(main.transform, "Settings", "SETTINGS", -70f);
            Button exit = AddButton(main.transform, "Exit", "EXIT", -170f);

            // Settings.
            GameObject settingsGo = NewPanel(root.transform, "Settings");
            AddText(settingsGo.transform, "Header", "SETTINGS", 40, DimText, TextAnchor.MiddleRight, 150f, RowWidth);
            BuildSettingsRows(settingsGo, 60f);
            Button back = AddButton(settingsGo.transform, "Back", "BACK", -260f);
            settingsGo.SetActive(false);

            var menu = root.AddComponent<MainMenu>();
            Set(menu, "mainPanel", main);
            Set(menu, "settingsPanel", settingsGo);
            Set(menu, "startButton", start);
            Set(menu, "settingsButton", settings);
            Set(menu, "exitButton", exit);
            Set(menu, "backButton", back);
            Set(menu, "group", group);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------------------------------------------------------------- pause menu

        private static void BuildPausePrefab(Sprite shade)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PausePrefabPath)!);
            var go = new GameObject("PauseMenu");
            try
            {
                var pause = go.AddComponent<PauseMenu>();

                GameObject canvas = NewCanvas("Canvas", 1100); // above the ScreenFader (1000) and the credits
                canvas.transform.SetParent(go.transform, false);

                GameObject dim = NewRect(canvas.transform, "Dim");
                Stretch((RectTransform)dim.transform);
                dim.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f); // also eats clicks
                AddShade(canvas.transform, shade);

                AddText(canvas.transform, "Title", "PAUSED", 96, TextColor, TextAnchor.MiddleRight, 360f, RowWidth);

                GameObject settingsGo = NewPanel(canvas.transform, "Settings");
                AddText(settingsGo.transform, "Header", "SETTINGS", 40, DimText, TextAnchor.MiddleRight, 250f, RowWidth);
                BuildSettingsRows(settingsGo, 160f);

                GameObject buttons = NewPanel(canvas.transform, "Buttons");
                Button resume = AddButton(buttons.transform, "Resume", "RESUME", -150f);
                Button mainMenu = AddButton(buttons.transform, "MainMenu", "MAIN MENU", -240f);
                Button quit = AddButton(buttons.transform, "Quit", "QUIT GAME", -330f);

                Set(pause, "root", canvas);
                Set(pause, "resumeButton", resume);
                Set(pause, "mainMenuButton", mainMenu);
                Set(pause, "quitButton", quit);
                canvas.SetActive(false);

                PrefabUtility.SaveAsPrefabAsset(go, PausePrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------- shared pieces

        /// <summary>Volume, mouse sensitivity and display rows plus the <see cref="SettingsPanel"/> on <paramref name="panel"/>.</summary>
        private static void BuildSettingsRows(GameObject panel, float topY)
        {
            const float step = 90f;
            (Slider volume, Text volumeValue) = AddSliderRow(panel.transform, "Volume", "VOLUME", topY);
            (Slider sens, Text sensValue) = AddSliderRow(panel.transform, "Sensitivity", "SENSITIVITY", topY - step);
            (Button display, Text displayValue) = AddDisplayRow(panel.transform, topY - 2f * step);

            var sp = panel.AddComponent<SettingsPanel>();
            Set(sp, "volumeSlider", volume);
            Set(sp, "volumeValue", volumeValue);
            Set(sp, "sensitivitySlider", sens);
            Set(sp, "sensitivityValue", sensValue);
            Set(sp, "displayButton", display);
            Set(sp, "displayValue", displayValue);
        }

        private static (Slider, Text) AddSliderRow(Transform parent, string name, string label, float y)
        {
            RectTransform row = NewRow(parent, name, y);
            AddText(row, "Label", label, 40, TextColor, TextAnchor.MiddleLeft, 0f, 320f, anchorLeft: true);
            Text value = AddText(row, "Value", "100%", 40, Accent, TextAnchor.MiddleRight, 0f, 150f, x: 0f);

            // Slider between the label and the value.
            GameObject sliderGo = NewRect(row, "Slider");
            var sr = (RectTransform)sliderGo.transform;
            sr.anchorMin = new Vector2(0f, 0.5f);
            sr.anchorMax = new Vector2(1f, 0.5f);
            sr.offsetMin = new Vector2(340f, -18f);
            sr.offsetMax = new Vector2(-180f, 18f);

            GameObject bg = NewRect(sr, "Track");
            var bgr = (RectTransform)bg.transform;
            bgr.anchorMin = new Vector2(0f, 0.5f);
            bgr.anchorMax = new Vector2(1f, 0.5f);
            bgr.sizeDelta = new Vector2(0f, 6f);
            bg.AddComponent<Image>().color = TrackColor;

            GameObject fillArea = NewRect(sr, "Fill Area");
            var far = (RectTransform)fillArea.transform;
            far.anchorMin = new Vector2(0f, 0.5f);
            far.anchorMax = new Vector2(1f, 0.5f);
            far.sizeDelta = new Vector2(0f, 6f);
            GameObject fill = NewRect(far, "Fill");
            Stretch((RectTransform)fill.transform);
            fill.AddComponent<Image>().color = Accent;

            GameObject handleArea = NewRect(sr, "Handle Area");
            var har = (RectTransform)handleArea.transform;
            Stretch(har);
            har.offsetMin = new Vector2(8f, 0f);
            har.offsetMax = new Vector2(-8f, 0f);
            GameObject handle = NewRect(har, "Handle");
            var hr = (RectTransform)handle.transform;
            hr.anchorMin = new Vector2(0f, 0f);
            hr.anchorMax = new Vector2(0f, 1f);
            hr.sizeDelta = new Vector2(16f, 0f);
            Image handleImage = handle.AddComponent<Image>();
            handleImage.color = Color.white;

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = hr;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.colors = Tint(TextColor);
            return (slider, value);
        }

        private static (Button, Text) AddDisplayRow(Transform parent, float y)
        {
            RectTransform row = NewRow(parent, "Display", y);
            AddText(row, "Label", "DISPLAY", 40, TextColor, TextAnchor.MiddleLeft, 0f, 320f, anchorLeft: true);

            GameObject buttonGo = NewRect(row, "Mode");
            var br = (RectTransform)buttonGo.transform;
            br.anchorMin = new Vector2(0f, 0f);
            br.anchorMax = new Vector2(1f, 1f);
            br.offsetMin = new Vector2(340f, 0f);
            br.offsetMax = Vector2.zero;
            buttonGo.AddComponent<Image>().color = Color.clear; // click area

            Text value = AddText(br, "Value", "< FULLSCREEN >", 40, Color.white, TextAnchor.MiddleRight, 0f, 0f);
            Stretch(value.rectTransform);
            var button = buttonGo.AddComponent<Button>();
            button.targetGraphic = value;
            button.colors = Tint(TextColor);
            return (button, value);
        }

        private static ColorBlock Tint(Color normal)
        {
            ColorBlock c = ColorBlock.defaultColorBlock;
            c.normalColor = normal;
            c.highlightedColor = Accent;
            c.selectedColor = Accent;
            c.pressedColor = Color.Lerp(Accent, Color.white, 0.4f);
            c.fadeDuration = 0.08f;
            return c;
        }

        private static Button AddButton(Transform parent, string name, string label, float y)
        {
            GameObject go = NewRect(parent, name);
            var r = (RectTransform)go.transform;
            AnchorRight(r, y, 640f, 80f);
            go.AddComponent<Image>().color = Color.clear; // click area

            Text text = AddText(r, "Label", label, 64, TextColor, TextAnchor.MiddleRight, 0f, 0f);
            Stretch(text.rectTransform);

            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // MenuButton does the look
            var fx = go.AddComponent<MenuButton>();
            Set(fx, "label", text);
            SetValue(fx, "normalColor", TextColor);
            SetValue(fx, "highlightColor", Accent);
            return button;
        }

        private static void AddTitle(Transform parent, float y)
        {
            AddText(parent, "Title", "LOCH NESS", 120, TextColor, TextAnchor.MiddleRight, y, 1200f);
            AddText(parent, "Subtitle", "FISHING", 64, Accent, TextAnchor.MiddleRight, y - 95f, 1200f);
        }

        /// <summary>Dark gradient behind the menu: clear on the left, dark at the right edge.</summary>
        private static void AddShade(Transform parent, Sprite shade)
        {
            GameObject go = NewRect(parent, "Shade");
            var r = (RectTransform)go.transform;
            r.anchorMin = new Vector2(0.35f, 0f);
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.sprite = shade;
            img.color = Color.white;
            img.raycastTarget = false;
        }

        private static Text AddText(Transform parent, string name, string value, int size, Color color, TextAnchor align,
                                    float y, float width, bool anchorLeft = false, float x = -RightMargin)
        {
            GameObject go = NewRect(parent, name);
            var r = (RectTransform)go.transform;
            if (anchorLeft)
            {
                r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
                r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(0f, y);
                r.sizeDelta = new Vector2(width, size * 1.5f);
            }
            else
            {
                AnchorRight(r, y, width, size * 1.5f, x);
            }
            Text t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = value;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A settings row: <see cref="RowWidth"/> wide, its right edge on the menu's right margin.</summary>
        private static RectTransform NewRow(Transform parent, string name, float y)
        {
            var r = (RectTransform)NewRect(parent, name).transform;
            AnchorRight(r, y, RowWidth, 70f);
            return r;
        }

        /// <summary>Full-screen container (so children anchor to the screen's right edge).</summary>
        private static GameObject NewPanel(Transform parent, string name)
        {
            GameObject go = NewRect(parent, name);
            Stretch((RectTransform)go.transform);
            return go;
        }

        private static GameObject NewCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return go;
        }

        private static GameObject NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Right edge <paramref name="x"/> px from the parent's right edge (default: the menu's right margin).</summary>
        private static void AnchorRight(RectTransform r, float y, float width, float height, float x = -RightMargin)
        {
            r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static Sprite EnsureGradient()
        {
            if (!File.Exists(GradientPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GradientPath)!);
                const int w = 256;
                var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f);
                    tex.SetPixel(x, 0, new Color(0.02f, 0.03f, 0.05f, 0.8f * u * u * (3f - 2f * u)));
                }
                tex.Apply();
                File.WriteAllBytes(GradientPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(GradientPath, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(GradientPath);
            if (importer.textureType != TextureImporterType.Sprite || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(GradientPath);
        }

        /// <summary>MainMenu enabled and first, so the built game starts there.</summary>
        public static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene> { new(MainMenuScenePath, true) };
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.path != MainMenuScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"Setup Menus: no field '{field}' on {target.GetType().Name}."); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetValue(Object target, string field, Color value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"Setup Menus: no field '{field}' on {target.GetType().Name}."); return; }
            p.colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
