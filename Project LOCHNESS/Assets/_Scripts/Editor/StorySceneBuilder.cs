using System.Collections.Generic;
using Lochness.Dialogue;
using Lochness.Encounter;
using Lochness.Events;
using Lochness.Fishing;
using Lochness.Player;
using Lochness.Quests;
using Lochness.Story;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Build Story Scenes: builds the four story scenes from the game script out of
    /// placeholders (coloured primitives), with their dialogues, quests and events:
    /// <list type="number">
    /// <item>Scene1_Camp — night campfire, the old man starts the story;</item>
    /// <item>Scene2_Shack — Arthur wakes up, cooks breakfast, watches the news, takes his gear, leaves through the front door;</item>
    /// <item>Scene3_Boat — a copy of RevolverTest with new dialogues: fish, fog, the boot, a shape in the water,
    ///   the monster, shots, the lunge;</item>
    /// <item>Scene4_CampEnding — back at the campfire, "he was my brother", thunder, THE END.</item>
    /// </list>
    /// Every scene starts as a copy of RevolverTest (player rig, cameras, HUD, quest and dialogue systems) and is
    /// stripped / filled in. Scenes are linked by fading to black (<see cref="SceneTransition"/>).
    /// Re-running regenerates the scenes and overwrites the story assets in _Data/Story (hand edits in the
    /// story scenes are lost).
    /// </summary>
    public static class StorySceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/RevolverTest.unity";
        private const string ScenesFolder = "Assets/Scenes/Story";
        private const string DataFolder = "Assets/_Data/Story";
        private const string EventsFolder = DataFolder + "/Events";
        private const string QuestsFolder = DataFolder + "/Quests";
        private const string DialoguesFolder = DataFolder + "/Dialogues";
        private const string MaterialsFolder = "Assets/_Assets/Materials/Story";
        private const string BootModelPath = "Assets/_Assets/3D Models/Fishing/Boot/boot.fbx";
        private const string RodModelPath = "Assets/_Assets/3D Models/Fishing/fishing_rod.fbx";
        private const string RodRigPrefabPath = "Assets/_Prefabs/FishingRodRig.prefab";
        private const string BootPrefabPath = "Assets/_Prefabs/BootCatch.prefab";

        public const string Scene1 = "Scene1_Camp";
        public const string Scene2 = "Scene2_Shack";
        public const string Scene3 = "Scene3_Boat";
        public const string Scene4 = "Scene4_CampEnding";

        // Speakers (TalkingIndicator matches these names).
        private const string OldMan = "Old Man";
        private const string Boy = "Boy in Cap";
        private const string Girl = "Girl";
        private const string Arthur = "Arthur";

        // Typing speeds (characters per second). DialogueManager default is 30.
        private const float Calm = 26f;
        private const float Tense = 50f;
        private const float Panic = 65f;

        private static readonly Dictionary<string, Material> Materials = new();

        [MenuItem("Tools/Lochness/Build Story Scenes")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(ScenesFolder);
            EnsureFolder(EventsFolder);
            EnsureFolder(QuestsFolder);
            EnsureFolder(DialoguesFolder);
            EnsureFolder(MaterialsFolder);
            Materials.Clear();

            GameObject boot = BuildBootPrefab();

            BuildCamp(ending: false);
            BuildShack();
            BuildBoat(boot);
            BuildCamp(ending: true);

            SetBuildScenes();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene($"{ScenesFolder}/{Scene1}.unity", OpenSceneMode.Single);
            Debug.Log("Build Story Scenes: done — 4 scenes in " + ScenesFolder + ", first in Build Settings: " + Scene1);
        }

        // ==================================================================== scene 1 / 4: camp

        private static void BuildCamp(bool ending)
        {
            Scene scene = CopySource(ending ? Scene4 : Scene1);
            StripToPlayerOnly();

            // ---- night
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.08f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.08f);
            Camera main = GameObject.Find("Main Camera").GetComponent<Camera>();
            main.clearFlags = CameraClearFlags.SolidColor;
            main.backgroundColor = new Color(0.03f, 0.04f, 0.08f);
            Light moon = GameObject.Find("Directional Light").GetComponent<Light>();
            moon.intensity = 0.12f;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.transform.rotation = Quaternion.Euler(40f, 160f, 0f);

            Transform world = new GameObject("Camp").transform;
            Prim(PrimitiveType.Cube, "Ground", world, new Vector3(0f, -0.45f, 8f), new Vector3(80f, 1f, 50f), Mat("Grass Night", new Color(0.12f, 0.2f, 0.1f)));
            BuildCampfire(world);
            BuildCampScenery(world);
            BuildCampCharacters(world);
            BuildCampCameras();

            // ---- player: a tourist sitting on a log, looking at the fire
            GameObject player = GameObject.Find("Player");
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 3.1f), Quaternion.Euler(0f, 180f, 0f));
            Set(player.AddComponent<StoryPlayerSetup>(), ("allowWalking", false), ("eyeHeight", 1.15f), ("yawLimit", 110f), ("startPitch", 8f));
            Prim(PrimitiveType.Cylinder, "PlayerLog", world, new Vector3(0f, 0.2f, 3.35f), new Vector3(0.45f, 0.75f, 0.45f), Mat("Wood", new Color(0.35f, 0.22f, 0.12f)), new Vector3(0f, 0f, 90f));

            GameObject story = new GameObject("Story");
            GameObject dialogueSystem = GameObject.Find("DialogueSystem");
            if (!ending)
            {
                GameEvent done = Ev("Story_CampIntroFinished", "Scene 1: the old man has started the story. Fades to the shack.");
                DialogueDefinition intro = CampIntroDialogue(done);
                Set(intro, ("keepCameraAtEnd", true)); // fade out on the old man's close-up
                Set(dialogueSystem.AddComponent<DialogueTrigger>(), ("dialogue", intro), ("playOnStart", true), ("delay", 2.5f));
                Set(story.AddComponent<SceneTransition>(), ("nextScene", Scene2), ("loadEvent", done), ("loadDelay", 0.8f),
                    ("fadeOutDuration", 2.5f), ("blackHold", 0.5f), ("fadeInDuration", 2.5f));
            }
            else
            {
                GameEvent done = Ev("Story_EndingDialogueFinished", "Scene 4: \"he was my brother\". Thunder, then THE END.");
                DialogueDefinition end = CampEndingDialogue(done);
                Set(end, ("keepCameraAtEnd", true)); // thunder and THE END on the old man's close-up
                Set(dialogueSystem.AddComponent<DialogueTrigger>(), ("dialogue", end), ("playOnStart", true), ("delay", 0.5f));
                // Comes in from the white flash of the last shot.
                Set(story.AddComponent<SceneTransition>(), ("nextScene", ""), ("blackHold", 0.15f), ("fadeInDuration", 1.2f));

                var lightningGo = new GameObject("Lightning");
                lightningGo.transform.rotation = Quaternion.Euler(55f, 200f, 0f);
                Light lightning = lightningGo.AddComponent<Light>();
                lightning.type = LightType.Directional;
                lightning.color = new Color(0.8f, 0.85f, 1f);
                lightning.intensity = 0f;
                lightning.shadows = LightShadows.None;
                lightning.enabled = false;
                Set(story.AddComponent<ThunderStrike>(), ("triggerEvent", done), ("delay", 0.15f), ("flashLight", lightning), ("flashIntensity", 3.5f));

                BuildEndTitle(done);
            }

            Save(scene);
        }

        private static void BuildCampfire(Transform world)
        {
            Transform fire = new GameObject("Campfire").transform;
            fire.SetParent(world, false);
            Material stone = Mat("Stone", new Color(0.4f, 0.4f, 0.42f));
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                Prim(PrimitiveType.Sphere, "Stone", fire, new Vector3(Mathf.Cos(a) * 0.62f, 0.07f, Mathf.Sin(a) * 0.62f), new Vector3(0.3f, 0.2f, 0.26f), stone);
            }
            Material wood = Mat("Wood Dark", new Color(0.22f, 0.13f, 0.07f));
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "FireLog", fire, new Vector3(0f, 0.12f, 0f), new Vector3(0.12f, 0.4f, 0.12f), wood, new Vector3(70f, i * 45f, 0f), collider: false);

            Transform flame = new GameObject("Flame").transform;
            flame.SetParent(fire, false);
            flame.localPosition = new Vector3(0f, 0.15f, 0f);
            Material orange = Mat("Flame Orange", default, emission: new Color(1f, 0.38f, 0.05f));
            Material yellow = Mat("Flame Yellow", default, emission: new Color(1f, 0.8f, 0.25f));
            Prim(PrimitiveType.Sphere, "Base", flame, new Vector3(0f, 0.2f, 0f), new Vector3(0.55f, 0.45f, 0.55f), orange, collider: false);
            Prim(PrimitiveType.Sphere, "Middle", flame, new Vector3(0f, 0.45f, 0f), new Vector3(0.38f, 0.5f, 0.38f), orange, collider: false);
            Prim(PrimitiveType.Sphere, "Tip", flame, new Vector3(0.03f, 0.72f, 0f), new Vector3(0.18f, 0.4f, 0.18f), yellow, collider: false);
            Prim(PrimitiveType.Sphere, "Core", flame, new Vector3(0f, 0.3f, 0.12f), new Vector3(0.3f, 0.35f, 0.3f), yellow, collider: false);

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(fire, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.55f, 0.2f);
            l.intensity = 6f;
            l.range = 16f;
            l.shadows = LightShadows.Soft;
            Set(lightGo.AddComponent<LightFlicker>(), ("amount", 0.25f), ("speed", 5f), ("flame", flame));
        }

        private static void BuildCampScenery(Transform world)
        {
            Material tentA = Mat("Tent Green", new Color(0.2f, 0.45f, 0.3f));
            Material tentB = Mat("Tent Orange", new Color(0.75f, 0.35f, 0.1f));
            Tent(world, new Vector3(-6f, 0f, -4.5f), 35f, tentA);
            Tent(world, new Vector3(6.5f, 0f, -3.5f), -25f, tentB);
            Tent(world, new Vector3(-6.5f, 0f, 5f), 80f, tentB);

            Material trunk = Mat("Bark", new Color(0.25f, 0.16f, 0.1f));
            Material crown = Mat("Pine", new Color(0.06f, 0.17f, 0.1f));
            var rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 10f + (float)rng.NextDouble() * 12f;
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r + 6f);
                if (p.z < -12f) continue; // keep the lake view open
                float h = 3f + (float)rng.NextDouble() * 3f;
                Tree(world, p, h, trunk, crown);
            }

            Material rock = Mat("Mountain", new Color(0.09f, 0.1f, 0.14f));
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(-40f, -8f, -110f), new Vector3(50f, 50f, 50f), rock, new Vector3(0f, 20f, 45f), collider: false);
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(15f, -12f, -120f), new Vector3(60f, 60f, 60f), rock, new Vector3(0f, -15f, 45f), collider: false);
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(65f, -10f, -100f), new Vector3(45f, 45f, 45f), rock, new Vector3(0f, 30f, 45f), collider: false);
            Prim(PrimitiveType.Sphere, "Moon", world, new Vector3(-35f, 55f, -120f), Vector3.one * 9f, Mat("Moon", new Color(0.9f, 0.9f, 0.8f), emission: new Color(4f, 4f, 3.6f)), collider: false);
        }

        private static void Tent(Transform world, Vector3 pos, float yaw, Material mat)
        {
            Transform t = new GameObject("Tent").transform;
            t.SetParent(world, false);
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            // A cube turned 45° around its length, half under the ground = a triangular prism.
            Prim(PrimitiveType.Cube, "Body", t, Vector3.zero, new Vector3(1.6f, 1.6f, 2.4f), mat, new Vector3(0f, 0f, 45f));
            Prim(PrimitiveType.Cube, "Door", t, new Vector3(0f, 0.35f, 1.2f), new Vector3(0.5f, 0.7f, 0.02f), Mat("Tent Door", new Color(0.05f, 0.05f, 0.05f)), collider: false);
        }

        private static void Tree(Transform world, Vector3 pos, float h, Material trunk, Material crown)
        {
            Transform t = new GameObject("Tree").transform;
            t.SetParent(world, false);
            t.position = pos;
            Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, h * 0.25f, 0f), new Vector3(0.3f, h * 0.25f, 0.3f), trunk);
            Prim(PrimitiveType.Sphere, "Crown", t, new Vector3(0f, h * 0.6f, 0f), new Vector3(1.8f, h * 0.55f, 1.8f), crown, collider: false);
            Prim(PrimitiveType.Sphere, "Top", t, new Vector3(0f, h * 0.9f, 0f), new Vector3(1.1f, h * 0.35f, 1.1f), crown, collider: false);
        }

        private static void BuildCampCharacters(Transform world)
        {
            Transform people = new GameObject("People").transform;
            people.SetParent(world, false);
            Color skin = new(0.93f, 0.76f, 0.62f);

            Transform old = Character(people, "OldMan", OldMan, new Vector3(0f, 0.05f, -2.7f), new Color(0.42f, 0.4f, 0.37f), skin);
            Transform head = old.Find("Head");
            Prim(PrimitiveType.Sphere, "Beard", head, new Vector3(0f, -0.38f, 0.28f), new Vector3(0.7f, 0.65f, 0.45f), Mat("Beard", new Color(0.92f, 0.92f, 0.9f)), collider: false);
            Prim(PrimitiveType.Cylinder, "HatBrim", head, new Vector3(0f, 0.42f, 0f), new Vector3(1.25f, 0.04f, 1.25f), Mat("Hat", new Color(0.25f, 0.18f, 0.1f)), collider: false);
            Prim(PrimitiveType.Cylinder, "HatCrown", head, new Vector3(0f, 0.6f, 0f), new Vector3(0.75f, 0.2f, 0.75f), Mat("Hat", default), collider: false);

            Transform boy = Character(people, "BoyInCap", Boy, new Vector3(2.35f, 0.05f, -1.45f), new Color(0.15f, 0.3f, 0.75f), skin);
            head = boy.Find("Head");
            Material cap = Mat("Cap Red", new Color(0.85f, 0.1f, 0.1f));
            Prim(PrimitiveType.Sphere, "Cap", head, new Vector3(0f, 0.16f, 0f), new Vector3(1.05f, 0.8f, 1.05f), cap, collider: false);
            Prim(PrimitiveType.Cube, "Visor", head, new Vector3(0f, 0.18f, 0.55f), new Vector3(0.75f, 0.06f, 0.5f), cap, collider: false);

            Transform girl = Character(people, "Girl", Girl, new Vector3(-2.35f, 0.05f, -1.45f), new Color(0.9f, 0.4f, 0.65f), skin, scale: 0.85f);
            head = girl.Find("Head");
            Material hair = Mat("Hair Blond", new Color(0.95f, 0.8f, 0.35f));
            Prim(PrimitiveType.Sphere, "Hair", head, new Vector3(0f, 0.08f, -0.08f), new Vector3(1.08f, 1.05f, 1.05f), hair, collider: false);
            Prim(PrimitiveType.Sphere, "Ponytail", head, new Vector3(0f, -0.1f, -0.6f), new Vector3(0.4f, 0.6f, 0.4f), hair, collider: false);

            Character(people, "Hiker", "Hiker", new Vector3(-2.7f, 0.05f, 1.35f), new Color(0.25f, 0.55f, 0.2f), skin);
            Character(people, "Camper", "Camper", new Vector3(2.75f, 0.05f, 1.2f), new Color(0.9f, 0.55f, 0.1f), new Color(0.55f, 0.38f, 0.25f));
            Character(people, "Student", "Student", new Vector3(-1.55f, 0.05f, 2.75f), new Color(0.5f, 0.25f, 0.7f), skin, scale: 0.92f);
        }

        /// <summary>A seated placeholder person on a log, facing the fire (origin). Head is child "Head".</summary>
        private static Transform Character(Transform parent, string name, string speaker, Vector3 pos, Color body, Color skin, float scale = 1f)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(parent, false);
            Vector3 dir = -pos;
            dir.y = 0f;
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized, Vector3.up));

            Material wood = Mat("Wood", new Color(0.35f, 0.22f, 0.12f));
            Prim(PrimitiveType.Cylinder, "Log", root, new Vector3(0f, 0.18f, -0.05f), new Vector3(0.4f, 0.6f, 0.4f), wood, new Vector3(0f, 0f, 90f));

            Material bodyMat = Mat("Clothes " + ColorUtility.ToHtmlStringRGB(body), body);
            Material legMat = Mat("Trousers", new Color(0.18f, 0.18f, 0.22f));
            Prim(PrimitiveType.Capsule, "Body", root, new Vector3(0f, 0.85f * scale, 0f), new Vector3(0.5f, 0.42f, 0.4f) * scale, bodyMat);
            Prim(PrimitiveType.Cube, "Legs", root, new Vector3(0f, 0.47f * scale, 0.28f), new Vector3(0.42f, 0.16f, 0.55f) * scale, legMat);
            Prim(PrimitiveType.Cube, "Shins", root, new Vector3(0f, 0.22f, 0.52f), new Vector3(0.38f * scale, 0.45f, 0.15f), legMat);

            Transform head = Prim(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 1.45f * scale, 0f), Vector3.one * 0.34f * scale, Mat("Skin " + ColorUtility.ToHtmlStringRGB(skin), skin)).transform;
            Material eye = Mat("Eye", new Color(0.05f, 0.05f, 0.05f));
            Prim(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.17f, 0.08f, 0.44f), Vector3.one * 0.12f, eye, collider: false);
            Prim(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.17f, 0.08f, 0.44f), Vector3.one * 0.12f, eye, collider: false);

            Set(root.gameObject.AddComponent<TalkingIndicator>(), ("speaker", speaker), ("head", head), ("amplitude", 0.035f));
            return root;
        }

        private static void BuildCampCameras()
        {
            var root = new GameObject("DialogueCameras").transform;
            CloseUp(root, "Cam_OldMan", new Vector3(0f, 1.5f, -2.7f), 1.6f, 0.25f);
            CloseUp(root, "Cam_Boy", new Vector3(2.35f, 1.5f, -1.45f), 1.5f, -0.2f);
            CloseUp(root, "Cam_Girl", new Vector3(-2.35f, 1.4f, -1.45f), 1.4f, 0.2f);
            DialogueCam(root, "Cam_Wide", new Vector3(0f, 2.4f, 6.2f), new Vector3(0f, 0.8f, -1f), 50f);
        }

        /// <summary>A close-up of a head, from the fire's side, slightly off-axis.</summary>
        private static void CloseUp(Transform root, string name, Vector3 head, float distance, float side)
        {
            Vector3 toFire = -head;
            toFire.y = 0f;
            toFire.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, toFire);
            Vector3 pos = head + toFire * distance + right * side + Vector3.down * 0.05f;
            DialogueCam(root, name, pos, head, 38f);
        }

        private static void DialogueCam(Transform root, string name, Vector3 pos, Vector3 lookAt, float fov)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
            var vcam = go.AddComponent<CinemachineCamera>();
            LensSettings lens = LensSettings.Default;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.05f;
            vcam.Lens = lens;
            go.AddComponent<DialogueCamera>();
        }

        private static void BuildEndTitle(GameEvent trigger)
        {
            var go = new GameObject("EndTitle");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1100; // above ScreenFader (1000)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var textGo = new GameObject("Title", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)textGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Text text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 110;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = new Color(0.85f, 0.85f, 0.85f, 0f);
            text.text = "THE END";
            text.raycastTarget = false;

            Set(go.AddComponent<EndTitle>(), ("triggerEvent", trigger), ("delay", 1.2f), ("fadeOut", 2.5f), ("titleFade", 2.5f), ("title", text));
        }

        private static DialogueDefinition CampIntroDialogue(GameEvent finished)
        {
            const string old = "Cam_OldMan";
            return Dlg("S1_Camp", 0f, finished,
                L("Hiker", "...and then he says: \"That's not a log, mate, that's my canoe!\""),
                L("Camper", "Hahaha! No way!"),
                L("Student", "Who took the last marshmallow? Come on..."),
                L(OldMan, "Zzz... hrrr... zzz...", 12f, 1.2f, old),
                L(OldMan, "*cough* *cough* Khm...", 20f, 0.8f, old),
                L(OldMan, "Who wants to hear a story about the monstrosity of Loch Ness lake?", 0f, -1f, old),
                L("Everybody", "...", 6f, 2f, "Cam_Wide"),
                L(OldMan, "Anyway... Once upon a time in these mountains lived a man. His name was Arthur Wayne, and he was a fisherman on this lake.", Calm, -1f, old),
                L(OldMan, "He wasn't a fisherman for long. He moved here from Dundee a few weeks before.", Calm, -1f, old),
                L(OldMan, "He came here to retire in peace, but fate treated him unfairly.", Calm, -1f, old),
                L(Boy, "Oh, come on! That is obviously another spooky tall tale to scare tourists like us, isn't it?", 0f, -1f, "Cam_Boy"),
                L(OldMan, "It is interesting... Because Arthur Wayne was saying exactly this when I tried to warn him.", Calm, -1f, old),
                L(Boy, "Haha, you must be joking...", 0f, -1f, "Cam_Boy"),
                L(OldMan, "OK. I will tell you a story, and then everybody can decide what was true for them.", Calm, -1f, old),
                L(OldMan, "Arthur Wayne heard a story about the guardian of the lake. But he never took it too seriously...", Calm, -1f, old),
                L(Girl, "Did it eat him?", 0f, -1f, "Cam_Girl"),
                L(OldMan, "Huh... What?", 0f, -1f, old),
                L(Girl, "The monster. Did it eat him?", 0f, -1f, "Cam_Girl"),
                L(OldMan, "What the f... is wrong with kids nowadays.", 0f, -1f, old),
                L(OldMan, "Listen, girl... One day he woke up in his old shack and...", 18f, 2.5f, old));
        }

        private static DialogueDefinition CampEndingDialogue(GameEvent finished)
        {
            const string old = "Cam_OldMan";
            return Dlg("S4_CampEnding", 0f, finished,
                L(OldMan, "AAAAAHHHHHH!!!", Panic, 1.2f, old),
                L(Boy, "Oh hell, this man is nuts!", Tense, -1f, "Cam_Boy"),
                L(Girl, "Shut up, sucker. Mr. Guide, what happened to Arthur?", 38f, -1f, "Cam_Girl"),
                L(OldMan, "Nobody has seen him ever again.", 22f, -1f, old),
                L(OldMan, "But I don't lose hope of finding him in these mountains.", 22f, -1f, old),
                L(Girl, "But why?", 0f, 1.5f, "Cam_Girl"),
                L(OldMan, "Because... he...", 12f, 1.2f, old),
                L(OldMan, "...he was my brother.", 12f, 2.5f, old));
        }

        // ==================================================================== scene 2: the shack

        private static void BuildShack()
        {
            Scene scene = CopySource(Scene2);
            StripToPlayerOnly();

            // ---- morning
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.62f, 0.68f, 0.74f);
            Light sun = GameObject.Find("Directional Light").GetComponent<Light>();
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.9f, 0.75f);
            sun.transform.rotation = Quaternion.Euler(28f, 150f, 0f);

            // ---- events
            GameEvent fridge = Ev("Story_FridgeOpened", "Scene 2: E on the fridge.");
            GameEvent stoveQuest = Ev("Story_StoveQuestStarted", "Scene 2: cooking quest started — the stove becomes usable.");
            GameEvent stove = Ev("Story_StoveUsed", "Scene 2: E on the stove — cooking.");
            GameEvent breakfastReady = Ev("Story_BreakfastReady", "Scene 2: fish and chips are on the table.");
            GameEvent eaten = Ev("Story_BreakfastEaten", "Scene 2: E on the breakfast — TV turns on.");
            GameEvent news = Ev("Story_NewsFinished", "Scene 2: the TV news and \"Fucking tourists...\" are over — gear quest.");
            GameEvent gearQuest = Ev("Story_GearQuestStarted", "Scene 2: gear quest started — gear can be taken.");
            GameEvent gear = Ev("Story_GearTaken", "Scene 2: one piece of gear taken.");
            GameEvent gearDone = Ev("Story_GearCollected", "Scene 2: all gear taken.");
            GameEvent leaveQuest = Ev("Story_LeaveQuestStarted", "Scene 2: all gear taken — the front door becomes usable.");
            GameEvent left = Ev("Story_ShackLeft", "Scene 2: E on the front door — fades to the boat scene.");

            // ---- quests (last first, for nextQuest)
            QuestDefinition qLeave = Quest("S2_Leave", "To the Loch", "Go out through the front door", left, 1, false, "", leaveQuest, 0f, null, null);
            QuestDefinition qGear = Quest("S2_Gear", "Gone Fishing", "Gather your fishing gear", gear, 5, true, "", gearQuest, 1.5f, gearDone, qLeave);
            QuestDefinition qEat = Quest("S2_Eat", "Breakfast", "Have breakfast at the table", eaten, 1, false, "", null, 0.5f, null, null);
            QuestDefinition qCook = Quest("S2_Cook", "Breakfast of Champions", "Cook fish and chips on the stove", stove, 1, false, "", stoveQuest, 4f, breakfastReady, qEat);
            QuestDefinition qFridge = Quest("S2_Fridge", "Rise and Shine", "Get some food from the fridge", fridge, 1, false, "Look at things and press [E] to use them", null, 0.5f, null, qCook);

            // ---- dialogues
            DialogueDefinition wake = Dlg("S2_WakeUp", 0f, null,
                L(Arthur, "Huuuuh...", 10f, 0.6f),
                L(Arthur, "Another day of well-earned rest and undeserved pancreatitis.", Calm));
            DialogueDefinition fridgeLine = Dlg("S2_Fridge", 0f, null, L("", "Fish and potatoes... Fish and chips it is."));
            DialogueDefinition cook = Dlg("S2_Cooking", 0f, null, L(Arthur, "*whistling* Fiu-fiu-fiuuu... fiu-fiu... fiuuuu...", 14f, 0.8f));
            DialogueDefinition newsLines = Dlg("S2_News", 0f, news,
                L("TV", "...and now to local news. A young couple of tourists has gone missing near Loch Ness."),
                L("TV", "Their tent was found on the northern shore. Police ask anyone who saw them to come forward."),
                L(Arthur, "Fucking tourists...", 16f, 1.5f));
            DialogueDefinition gearLine = Dlg("S2_GearDone", 0f, null, L(Arthur, "Wait for me, fishes. I'm gonna catch a few of you!"));

            // ---- world
            Transform world = new GameObject("Shack").transform;
            Prim(PrimitiveType.Cube, "Ground", world, new Vector3(0f, 0f, 10f), new Vector3(70f, 1f, 40f), Mat("Grass", new Color(0.3f, 0.45f, 0.2f)));
            Transform shack = new GameObject("House").transform;
            shack.SetParent(world, false);
            shack.position = new Vector3(0f, 0.55f, 5f);
            BuildShackShell(shack, leaveQuest, left);
            BuildShackFurniture(shack, fridge, stoveQuest, stove, breakfastReady, eaten, gearQuest, gear, out GameObject cooking, out GameObject breakfast, out GameObject leftovers, out GameObject[] tvOn);
            BuildShackOutside(world);

            // ---- logic
            GameObject story = new GameObject("Story");
            Set(story.AddComponent<SceneTransition>(), ("nextScene", Scene3), ("loadEvent", left), ("loadDelay", 0.3f),
                ("fadeOutDuration", 2f), ("blackHold", 1f), ("fadeInDuration", 3.5f));
            Set(story.AddComponent<ObjectActivator>(), ("triggerEvent", stove), ("activate", new Object[] { cooking }));
            Set(story.AddComponent<ObjectActivator>(), ("triggerEvent", breakfastReady), ("activate", new Object[] { breakfast }), ("deactivate", new Object[] { cooking }));
            Set(story.AddComponent<ObjectActivator>(), ("triggerEvent", eaten), ("activate", Append(tvOn, leftovers)));

            Set(GameObject.Find("QuestSystem").GetComponent<QuestManager>(), ("startingQuests", new Object[] { qFridge }));
            Set(GameObject.Find("QuestSystem").AddComponent<QuestGiver>(), ("quest", qGear), ("giveOnEvent", news), ("eventDelay", 0.5f));

            GameObject ds = GameObject.Find("DialogueSystem");
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", wake), ("playOnStart", true), ("delay", 3.5f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", fridgeLine), ("triggerEvent", fridge), ("delay", 0.2f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", cook), ("triggerEvent", stove), ("delay", 0.2f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", newsLines), ("triggerEvent", eaten), ("delay", 1.2f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", gearLine), ("triggerEvent", gearDone), ("delay", 0.3f));

            // ---- player: walks, starts by the bed looking up (just woke up)
            GameObject player = GameObject.Find("Player");
            player.transform.SetPositionAndRotation(shack.TransformPoint(new Vector3(-1.1f, 0.05f, 1.2f)), Quaternion.Euler(0f, 160f, 0f));
            Set(player.AddComponent<StoryPlayerSetup>(), ("allowWalking", true), ("startPitch", -55f));
            player.AddComponent<PlayerInteractor>();
            CreateHudText("InteractPrompt", -90f).AddComponent<InteractPromptUI>();
            CreateCenterDot();

            Save(scene);
        }

        private static void BuildShackShell(Transform s, GameEvent leaveQuest, GameEvent left)
        {
            Material wall = Mat("Planks", new Color(0.5f, 0.36f, 0.24f));
            Material floor = Mat("Floor", new Color(0.38f, 0.26f, 0.16f));
            Material roof = Mat("Roof", new Color(0.3f, 0.2f, 0.15f));
            const float h = 2.8f;
            Prim(PrimitiveType.Cube, "Floor", s, new Vector3(0f, -0.05f, 0f), new Vector3(6.3f, 0.1f, 5.3f), floor);
            Prim(PrimitiveType.Cube, "Wall_S", s, new Vector3(0f, h / 2f, 2.575f), new Vector3(6.3f, h, 0.15f), wall);
            Prim(PrimitiveType.Cube, "Wall_E", s, new Vector3(3.075f, h / 2f, 0f), new Vector3(0.15f, h, 5.3f), wall);
            Prim(PrimitiveType.Cube, "Wall_W", s, new Vector3(-3.075f, h / 2f, 0f), new Vector3(0.15f, h, 5.3f), wall);
            // North wall with the door (1.3 m wide, 2.1 m high).
            Prim(PrimitiveType.Cube, "Wall_N_L", s, new Vector3(-1.9f, h / 2f, -2.575f), new Vector3(2.5f, h, 0.15f), wall);
            Prim(PrimitiveType.Cube, "Wall_N_R", s, new Vector3(1.9f, h / 2f, -2.575f), new Vector3(2.5f, h, 0.15f), wall);
            Prim(PrimitiveType.Cube, "Wall_N_Top", s, new Vector3(0f, 2.45f, -2.575f), new Vector3(1.3f, 0.7f, 0.15f), wall);
            // Closed front door: usable once the gear is collected, leads to the boat scene.
            GameObject door = Prim(PrimitiveType.Cube, "Door", s, new Vector3(0f, 1.05f, -2.575f), new Vector3(1.28f, 2.08f, 0.08f), Mat("Door", new Color(0.3f, 0.18f, 0.1f)));
            Prim(PrimitiveType.Sphere, "DoorKnob", s, new Vector3(0.45f, 1.0f, -2.51f), Vector3.one * 0.07f, Mat("Metal", new Color(0.55f, 0.56f, 0.58f), smoothness: 0.7f), collider: false);
            Interact(door, "[E] Go fishing", false, leaveQuest, left, false);
            Prim(PrimitiveType.Cube, "Roof", s, new Vector3(0f, h + 0.075f, 0f), new Vector3(6.8f, 0.15f, 5.8f), roof);
            Prim(PrimitiveType.Cube, "Window", s, new Vector3(-2.99f, 1.6f, 0.2f), new Vector3(0.02f, 0.8f, 1.2f), Mat("Window", new Color(0.8f, 0.9f, 1f), emission: new Color(1.2f, 1.4f, 1.6f)), collider: false);
            Prim(PrimitiveType.Cube, "Rug", s, new Vector3(0.3f, 0.005f, 0.2f), new Vector3(2.2f, 0.01f, 1.6f), Mat("Rug", new Color(0.55f, 0.15f, 0.12f)), collider: false);

            var bulb = Prim(PrimitiveType.Sphere, "Bulb", s, new Vector3(0f, 2.55f, 0f), Vector3.one * 0.15f, Mat("Bulb", Color.white, emission: new Color(3f, 2.6f, 1.8f)), collider: false);
            var lightGo = new GameObject("RoomLight");
            lightGo.transform.SetParent(s, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.85f, 0.65f);
            l.intensity = 3f;
            l.range = 9f;
            l.shadows = LightShadows.Soft;
            _ = bulb;
        }

        private static void BuildShackFurniture(Transform s, GameEvent fridge, GameEvent stoveQuest, GameEvent stove,
            GameEvent breakfastReady, GameEvent eaten, GameEvent gearQuest, GameEvent gear,
            out GameObject cooking, out GameObject breakfast, out GameObject leftovers, out GameObject[] tvOn)
        {
            Material wood = Mat("Wood", new Color(0.35f, 0.22f, 0.12f));
            Material white = Mat("White", new Color(0.92f, 0.92f, 0.9f));
            Material metal = Mat("Metal", new Color(0.55f, 0.56f, 0.58f), smoothness: 0.7f);
            Material black = Mat("Black", new Color(0.06f, 0.06f, 0.06f));

            // Bed (back-left corner).
            Prim(PrimitiveType.Cube, "BedFrame", s, new Vector3(-2.2f, 0.22f, 1.45f), new Vector3(1.1f, 0.44f, 2.0f), wood);
            Prim(PrimitiveType.Cube, "Mattress", s, new Vector3(-2.2f, 0.5f, 1.45f), new Vector3(1f, 0.14f, 1.9f), white);
            Prim(PrimitiveType.Cube, "Blanket", s, new Vector3(-2.2f, 0.59f, 1.15f), new Vector3(1.03f, 0.06f, 1.3f), Mat("Blanket", new Color(0.2f, 0.3f, 0.55f)));
            Prim(PrimitiveType.Cube, "Pillow", s, new Vector3(-2.2f, 0.63f, 2.15f), new Vector3(0.7f, 0.12f, 0.4f), white);

            // Fridge.
            GameObject fridgeGo = Prim(PrimitiveType.Cube, "Fridge", s, new Vector3(2.55f, 0.9f, 1.95f), new Vector3(0.8f, 1.8f, 0.7f), Mat("Fridge", new Color(0.85f, 0.9f, 0.92f)));
            Prim(PrimitiveType.Cube, "Handle", fridgeGo.transform, new Vector3(-0.52f, 0.05f, -0.35f), new Vector3(0.05f, 0.3f, 0.08f), metal, collider: false);
            Interact(fridgeGo, "[E] Open the fridge", true, null, fridge, false);

            // Stove with a pan.
            GameObject stoveGo = Prim(PrimitiveType.Cube, "Stove", s, new Vector3(2.6f, 0.45f, 0.75f), new Vector3(0.7f, 0.9f, 0.75f), Mat("Stove", new Color(0.3f, 0.3f, 0.32f)));
            Prim(PrimitiveType.Cylinder, "Burner", s, new Vector3(2.6f, 0.905f, 0.95f), new Vector3(0.22f, 0.005f, 0.22f), black, collider: false);
            Prim(PrimitiveType.Cylinder, "Pan", s, new Vector3(2.6f, 0.93f, 0.55f), new Vector3(0.34f, 0.025f, 0.34f), black, collider: false);
            Prim(PrimitiveType.Cube, "PanHandle", s, new Vector3(2.3f, 0.94f, 0.55f), new Vector3(0.3f, 0.025f, 0.04f), black, collider: false);
            Interact(stoveGo, "[E] Cook fish and chips", false, stoveQuest, stove, false);
            cooking = new GameObject("Cooking");
            cooking.transform.SetParent(s, false);
            Material fishMat = Mat("Fried Fish", new Color(0.8f, 0.5f, 0.2f));
            Material chipsMat = Mat("Chips", new Color(0.98f, 0.82f, 0.35f));
            Prim(PrimitiveType.Capsule, "Fish", cooking.transform, new Vector3(2.6f, 0.97f, 0.55f), new Vector3(0.08f, 0.1f, 0.08f), fishMat, new Vector3(0f, 0f, 90f), collider: false);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, "Chip", cooking.transform, new Vector3(2.52f + i * 0.05f, 0.96f, 0.47f), new Vector3(0.025f, 0.025f, 0.1f), chipsMat, new Vector3(0f, i * 25f, 0f), collider: false);
            cooking.SetActive(false);
            Prim(PrimitiveType.Cube, "Counter", s, new Vector3(2.6f, 0.45f, -0.35f), new Vector3(0.7f, 0.9f, 1.3f), wood);

            // Table, chair.
            Prim(PrimitiveType.Cube, "TableTop", s, new Vector3(-1.4f, 0.75f, -1.0f), new Vector3(1.3f, 0.06f, 0.85f), wood);
            foreach (var p in new[] { new Vector2(-0.58f, -0.36f), new Vector2(0.58f, -0.36f), new Vector2(-0.58f, 0.36f), new Vector2(0.58f, 0.36f) })
                Prim(PrimitiveType.Cube, "TableLeg", s, new Vector3(-1.4f + p.x, 0.36f, -1.0f + p.y), new Vector3(0.06f, 0.72f, 0.06f), wood);
            Prim(PrimitiveType.Cube, "ChairSeat", s, new Vector3(-1.4f, 0.45f, -0.25f), new Vector3(0.5f, 0.05f, 0.5f), wood);
            Prim(PrimitiveType.Cube, "ChairBase", s, new Vector3(-1.4f, 0.21f, -0.25f), new Vector3(0.42f, 0.42f, 0.42f), Mat("Wood Dark", new Color(0.22f, 0.13f, 0.07f)));
            Prim(PrimitiveType.Cube, "ChairBack", s, new Vector3(-1.4f, 0.78f, -0.02f), new Vector3(0.5f, 0.6f, 0.05f), wood);

            // Breakfast on the table (appears when cooked).
            breakfast = new GameObject("Breakfast");
            breakfast.transform.SetParent(s, false);
            breakfast.transform.localPosition = new Vector3(-1.4f, 0.78f, -0.85f);
            var trigger = breakfast.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0.05f, 0.06f, 0f);
            trigger.size = new Vector3(0.8f, 0.16f, 0.45f);
            Prim(PrimitiveType.Cylinder, "Plate", breakfast.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.32f, 0.01f, 0.32f), white, collider: false);
            Prim(PrimitiveType.Capsule, "Fish", breakfast.transform, new Vector3(-0.04f, 0.05f, 0f), new Vector3(0.08f, 0.11f, 0.08f), fishMat, new Vector3(0f, 0f, 90f), collider: false);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cube, "Chip", breakfast.transform, new Vector3(0.08f, 0.035f, -0.08f + i * 0.04f), new Vector3(0.025f, 0.025f, 0.1f), chipsMat, new Vector3(0f, i * 20f - 40f, 0f), collider: false);
            Prim(PrimitiveType.Cylinder, "Coffee", breakfast.transform, new Vector3(0.35f, 0.06f, -0.05f), new Vector3(0.08f, 0.06f, 0.08f), white, collider: false);
            Prim(PrimitiveType.Cylinder, "CoffeeTop", breakfast.transform, new Vector3(0.35f, 0.115f, -0.05f), new Vector3(0.07f, 0.003f, 0.07f), Mat("Coffee", new Color(0.2f, 0.1f, 0.05f)), collider: false);
            Prim(PrimitiveType.Cylinder, "Cigarette", breakfast.transform, new Vector3(-0.3f, 0.02f, -0.12f), new Vector3(0.012f, 0.04f, 0.012f), white, new Vector3(0f, 30f, 90f), collider: false);
            Interact(breakfast, "[E] Have breakfast", true, null, eaten, true);
            breakfast.SetActive(false);

            leftovers = new GameObject("Leftovers");
            leftovers.transform.SetParent(s, false);
            leftovers.transform.localPosition = breakfast.transform.localPosition;
            Prim(PrimitiveType.Cylinder, "Plate", leftovers.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.32f, 0.01f, 0.32f), white, collider: false);
            Prim(PrimitiveType.Cylinder, "Mug", leftovers.transform, new Vector3(0.35f, 0.06f, -0.05f), new Vector3(0.08f, 0.06f, 0.08f), white, collider: false);
            Prim(PrimitiveType.Cylinder, "Ashtray", leftovers.transform, new Vector3(-0.3f, 0.01f, -0.12f), new Vector3(0.12f, 0.01f, 0.12f), metal, collider: false);
            leftovers.SetActive(false);

            // TV facing the table.
            Prim(PrimitiveType.Cube, "TVStand", s, new Vector3(-1.4f, 0.3f, -2.2f), new Vector3(0.9f, 0.6f, 0.4f), Mat("Wood Dark", default));
            Prim(PrimitiveType.Cube, "TV", s, new Vector3(-1.4f, 0.92f, -2.2f), new Vector3(0.85f, 0.62f, 0.32f), Mat("TV Body", new Color(0.18f, 0.17f, 0.16f)));
            Prim(PrimitiveType.Cube, "ScreenOff", s, new Vector3(-1.4f, 0.94f, -2.035f), new Vector3(0.68f, 0.46f, 0.01f), Mat("Screen Off", new Color(0.08f, 0.1f, 0.1f), smoothness: 0.9f), collider: false);
            Prim(PrimitiveType.Cylinder, "Antenna", s, new Vector3(-1.5f, 1.38f, -2.2f), new Vector3(0.015f, 0.25f, 0.015f), metal, new Vector3(0f, 0f, 25f), collider: false);
            Prim(PrimitiveType.Cylinder, "Antenna", s, new Vector3(-1.3f, 1.38f, -2.2f), new Vector3(0.015f, 0.25f, 0.015f), metal, new Vector3(0f, 0f, -25f), collider: false);
            GameObject screenOn = Prim(PrimitiveType.Cube, "ScreenOn", s, new Vector3(-1.4f, 0.94f, -2.03f), new Vector3(0.68f, 0.46f, 0.01f), Mat("Screen On", new Color(0.6f, 0.75f, 0.9f), emission: new Color(1.4f, 1.7f, 2.2f)), collider: false);
            var tvLightGo = new GameObject("TVLight");
            tvLightGo.transform.SetParent(s, false);
            tvLightGo.transform.localPosition = new Vector3(-1.4f, 1f, -1.7f);
            Light tvLight = tvLightGo.AddComponent<Light>();
            tvLight.type = LightType.Point;
            tvLight.color = new Color(0.6f, 0.75f, 1f);
            tvLight.intensity = 1.5f;
            tvLight.range = 3.5f;
            Set(tvLightGo.AddComponent<LightFlicker>(), ("amount", 0.35f), ("speed", 9f));
            screenOn.SetActive(false);
            tvLightGo.SetActive(false);
            tvOn = new[] { screenOn, tvLightGo };

            // Gear: usable once the gear quest starts, disappears when taken.
            GameObject rod = RodModel(s, new Vector3(2.8f, 0.02f, -2.2f));
            Interact(rod, "[E] Take the fishing rod", false, gearQuest, gear, true);

            GameObject zippo = Prim(PrimitiveType.Cube, "Zippo", s, new Vector3(-0.92f, 0.835f, -1.25f), new Vector3(0.06f, 0.09f, 0.035f), Mat("Chrome", new Color(0.8f, 0.8f, 0.82f), smoothness: 0.9f));
            Interact(zippo, "[E] Take the Zippo lighter", false, gearQuest, gear, true);

            Prim(PrimitiveType.Cube, "Nightstand", s, new Vector3(-1.4f, 0.3f, 2.2f), new Vector3(0.5f, 0.6f, 0.4f), wood);
            GameObject lamp = Prim(PrimitiveType.Cylinder, "Lamp", s, new Vector3(-1.4f, 0.75f, 2.2f), new Vector3(0.14f, 0.13f, 0.14f), Mat("Lamp Glass", new Color(1f, 0.85f, 0.4f), emission: new Color(1.5f, 1.1f, 0.4f)));
            Prim(PrimitiveType.Cylinder, "LampTop", lamp.transform, new Vector3(0f, 1.1f, 0f), new Vector3(1.1f, 0.15f, 1.1f), black, collider: false);
            Prim(PrimitiveType.Cylinder, "LampBase", lamp.transform, new Vector3(0f, -1.05f, 0f), new Vector3(1.15f, 0.12f, 1.15f), black, collider: false);
            Interact(lamp, "[E] Take the lamp", false, gearQuest, gear, true);

            GameObject coat = Prim(PrimitiveType.Cube, "Raincoat", s, new Vector3(1.75f, 1.4f, -2.42f), new Vector3(0.6f, 1f, 0.12f), Mat("Raincoat", new Color(0.95f, 0.8f, 0.1f)));
            Prim(PrimitiveType.Cube, "Hood", coat.transform, new Vector3(0f, 0.58f, 0f), new Vector3(0.5f, 0.2f, 1f), Mat("Raincoat", default), collider: false);
            Interact(coat, "[E] Take the raincoat", false, gearQuest, gear, true);

            GameObject bag = Prim(PrimitiveType.Cube, "TackleBag", s, new Vector3(0.95f, 0.18f, -1.95f), new Vector3(0.6f, 0.36f, 0.35f), Mat("Tackle Bag", new Color(0.2f, 0.32f, 0.18f)));
            Prim(PrimitiveType.Cube, "Strap", bag.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.8f, 0.5f, 0.1f), black, collider: false);
            Interact(bag, "[E] Take the tackle bag", false, gearQuest, gear, true);
        }

        /// <summary>
        /// The fishing rod model of the boat scene (fishing_rod.fbx at the rig's size, with the rig's materials),
        /// standing in the corner of the shack. Its length runs along local −Z from the handle at the origin.
        /// </summary>
        private static GameObject RodModel(Transform parent, Vector3 localBase)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RodModelPath);
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(RodRigPrefabPath);
            if (model == null)
            {
                Debug.LogError("Build Story Scenes: rod model not found at " + RodModelPath);
                return Prim(PrimitiveType.Cylinder, "FishingRod", parent, localBase + new Vector3(0f, 0.7f, 0f), new Vector3(0.04f, 0.7f, 0.04f), Mat("Wood Dark", default));
            }
            var rod = (GameObject)PrefabUtility.InstantiatePrefab(model);
            rod.name = "FishingRod";
            rod.transform.SetParent(parent, false);
            rod.transform.localPosition = localBase;
            // Handle on the floor, tip leaning into the corner; the reel faces the room.
            Vector3 up = new Vector3(0.12f, 1f, -0.1f).normalized;
            rod.transform.localRotation = Quaternion.LookRotation(-up, Vector3.left);

            float scale = 0.413f; // FishingRodRig (0.59) × its fishing_rod child (0.7)
            if (rig != null)
            {
                Transform rigModel = FindDeep(rig.transform, model.name);
                if (rigModel != null) scale = rigModel.lossyScale.x;
                foreach (Renderer r in rod.GetComponentsInChildren<Renderer>())
                {
                    Transform src = FindDeep(rig.transform, r.name);
                    Renderer srcR = src != null ? src.GetComponent<Renderer>() : null;
                    if (srcR != null) r.sharedMaterials = srcR.sharedMaterials;
                }
            }
            rod.transform.localScale = Vector3.one * scale;
            foreach (Collider c in rod.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var capsule = rod.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.center = new Vector3(0f, 0.1f, -1.62f);
            capsule.height = 3.3f;
            capsule.radius = 0.2f;
            return rod;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void BuildShackOutside(Transform world)
        {
            Material dirt = Mat("Path", new Color(0.42f, 0.33f, 0.22f));
            Prim(PrimitiveType.Cube, "Path", world, new Vector3(0f, 0.505f, -3.5f), new Vector3(1.4f, 0.01f, 13f), dirt, collider: false);

            Material trunk = Mat("Bark", new Color(0.25f, 0.16f, 0.1f));
            Material crown = Mat("Pine Day", new Color(0.12f, 0.3f, 0.15f));
            var rng = new System.Random(3);
            for (int i = 0; i < 30; i++)
            {
                var p = new Vector3(-30f + (float)rng.NextDouble() * 60f, 0.5f, -6f + (float)rng.NextDouble() * 30f);
                if (Mathf.Abs(p.x) < 6f && p.z < 12f) continue; // keep the house and path clear
                Tree(world, p, 3.5f + (float)rng.NextDouble() * 3f, trunk, crown);
            }
            Material rock = Mat("Mountain Day", new Color(0.35f, 0.38f, 0.42f));
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(-50f, -10f, -130f), new Vector3(60f, 60f, 60f), rock, new Vector3(0f, 20f, 45f), collider: false);
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(20f, -14f, -140f), new Vector3(75f, 75f, 75f), rock, new Vector3(0f, -10f, 45f), collider: false);
            Prim(PrimitiveType.Cube, "Mountain", world, new Vector3(80f, -10f, -120f), new Vector3(55f, 55f, 55f), rock, new Vector3(0f, 35f, 45f), collider: false);
        }

        // ==================================================================== scene 3: the boat

        private static void BuildBoat(GameObject bootPrefab)
        {
            Scene scene = CopySource(Scene3);
            var oldFlash = GameObject.Find("HUD/EndingFlash");
            if (oldFlash != null) Object.DestroyImmediate(oldFlash);

            // ---- events (shared revolver / monster events are reused from _Data/Events)
            GameEvent fishCaught = Load<GameEvent>("Assets/_Data/Events/FishCaught.asset");
            GameEvent unlocked = Load<GameEvent>("Assets/_Data/Events/RevolverUnlocked.asset");
            GameEvent drawn = Load<GameEvent>("Assets/_Data/Events/RevolverDrawn.asset");
            GameEvent dryFired = Load<GameEvent>("Assets/_Data/Events/RevolverDryFired.asset");
            GameEvent appeared = Load<GameEvent>("Assets/_Data/Events/MonsterAppeared.asset");
            GameEvent hit = Load<GameEvent>("Assets/_Data/Events/MonsterHit.asset");
            GameEvent killed = Load<GameEvent>("Assets/_Data/Events/MonsterKilled.asset");

            GameEvent hooked = Ev("Story_CatchHooked", "Scene 3: something was hooked (successful strike) — fish remarks.");
            GameEvent fishDone = Ev("Story_FishQuestDone", "Scene 3: three fish caught — the fog rolls in.");
            GameEvent fogLines = Ev("Story_FogLinesDone", "Scene 3: \"where did this fog come from\" is over — the boot quest.");
            GameEvent bootArmed = Ev("Story_BootArmed", "Scene 3: the next bite brings the boot.");
            GameEvent bootHooked = Ev("Story_BootHooked", "Scene 3: the boot is on the hook.");
            GameEvent bootStored = Ev("Story_BootStored", "Scene 3: the boot is in the bag — a shape passes in the water.");
            GameEvent shadowLines = Ev("Story_ShadowLinesDone", "Scene 3: \"I have a gun\" is over — the draw quest.");
            GameEvent revolverReady = Ev("Story_RevolverReady", "Scene 3: the revolver is drawn — the monster approaches.");
            GameEvent surfacing = Ev("Story_MonsterSurfacing", "Scene 3: the approaching hump dived — the monster jumps out of the water.");

            // ---- quests
            QuestDefinition qShoot = Quest("S3_Shoot", "Defend Yourself", "Shoot the creature", hit, 3, false, "", null, 0f, null, null);
            QuestDefinition qDraw = Quest("S3_Draw", "Something in the Water", "Draw the revolver", drawn, 1, false, "Press [1] to draw your weapon", unlocked, 0.3f, revolverReady, null);
            QuestDefinition qBoot = Quest("S3_Boot", "Something Heavy", "Keep fishing", bootStored, 1, false, "", bootArmed, 1f, null, null);
            QuestDefinition qFish = Quest("S3_Fish", "Another Day, Another Slay", "Catch fish and put them in the bag", fishCaught, 3, false, "", null, 1f, fishDone, null);
            HideProgress(qFish); // the player isn't told how many fish or hits it takes
            HideProgress(qShoot);

            // ---- dialogues
            DialogueDefinition arrive = Dlg("S3_Arrive", 0f, null, L(Arthur, "Right then. Let's see who's hungry today."));
            var fishBarks = new Object[]
            {
                Dlg("S3_Fish_1", 0f, null, L(Arthur, "Another day, another slay!")),
                Dlg("S3_Fish_2", 0f, null, L(Arthur, "No pain, no gain, fishy.")),
                Dlg("S3_Fish_3", 0f, null, L(Arthur, "No no no, Mr. Fish, you won't go to your family. You go to this fucking bucket.")),
                Dlg("S3_Fish_4", 0f, null, L(Arthur, "Haha, another poor beggar!")),
            };
            DialogueDefinition fog = Dlg("S3_Fog", 22f, fogLines,
                L("", "Huh... Where did this fog come from?"),
                L("", "And why is it so quiet all of a sudden?"));
            DialogueDefinition boot = Dlg("S3_Boot", 0f, null,
                L(Arthur, "Hmm, interesting..."),
                L(Arthur, "Fishes are strange nowadays."),
                L(Arthur, "Oh yeah, one more pair of free Timberlands."),
                L(Arthur, "My size, bitch."));
            DialogueDefinition shadow = Dlg("S3_Shadow", Tense, shadowLines,
                L(Arthur, "Hey... Mr. Fish..?", 0f, 1.2f),
                L(Arthur, "Is anyone here?", 0f, 1.2f),
                L(Arthur, "I got a gun! Don't you mess with me, ya slimy varmint!", Panic, 1.2f));
            DialogueDefinition empty = Dlg("S3_RevolverEmpty", Panic, null,
                L(Arthur, "Damn it! It's empty!", 0f, 0.9f),
                L("", "The bullets... they're in my backpack!", 0f, 1.2f));
            var hitBarks = new Object[]
            {
                Dlg("S3_Hit_1", Panic, null, L(Arthur, "Try this, motherfucker!", 0f, 0.9f)),
                Dlg("S3_Hit_2", Panic, null, L(Arthur, "I warned ya, ya ugly sumbitch!", 0f, 0.9f)),
            };

            // ---- quests & dialogues wiring
            GameObject qs = GameObject.Find("QuestSystem");
            foreach (QuestGiver g in qs.GetComponents<QuestGiver>()) Object.DestroyImmediate(g);
            Set(qs.GetComponent<QuestManager>(), ("startingQuests", new Object[] { qFish }));
            Set(qs.AddComponent<QuestGiver>(), ("quest", qBoot), ("giveOnEvent", fogLines), ("eventDelay", 0.5f));
            Set(qs.AddComponent<QuestGiver>(), ("quest", qDraw), ("giveOnEvent", shadowLines), ("eventDelay", 0.2f));
            Set(qs.AddComponent<QuestGiver>(), ("quest", qShoot), ("giveOnEvent", appeared), ("eventDelay", 0.2f));

            GameObject ds = GameObject.Find("DialogueSystem");
            foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>()) Object.DestroyImmediate(t);
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", arrive), ("playOnStart", true), ("delay", 3f));
            Set(ds.AddComponent<DialogueBarkTrigger>(), ("barks", fishBarks), ("triggerEvent", hooked), ("delay", 0.3f), ("random", true), ("disableEvent", fishDone));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", fog), ("triggerEvent", fishDone), ("delay", 3f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", boot), ("triggerEvent", bootHooked), ("delay", 0.4f), ("interrupt", true));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", shadow), ("triggerEvent", bootStored), ("delay", 5f), ("interrupt", true));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", empty), ("triggerEvent", dryFired), ("interrupt", true));
            Set(ds.AddComponent<DialogueBarkTrigger>(), ("barks", hitBarks), ("triggerEvent", hit), ("random", false), ("interrupt", true));

            // ---- rod: raise "hooked" for remarks
            var bite = Object.FindAnyObjectByType<FishingBiteController>(FindObjectsInactive.Include);
            Set(bite, ("hookedEvent", hooked));

            // ---- monster: rises (jumps out) right where the approaching hump dived
            GameObject monsterGo = GameObject.Find("Monster");
            Set(monsterGo.GetComponent<Monster>(), ("appearEvent", surfacing), ("appearDelay", 0.1f), ("distance", 26f), ("riseDuration", 0.8f), ("sinkDepth", 7f));

            // ---- story objects
            GameObject story = new GameObject("Story");
            Set(story.AddComponent<AtmosphereShift>(), ("triggerEvent", fishDone), ("duration", 30f));
            Set(story.AddComponent<SpecialCatch>(), ("bite", bite), ("catchPrefab", bootPrefab), ("armEvent", bootArmed), ("biteDelay", 5f),
                ("hookedEvent", bootHooked), ("storedEvent", bootStored));
            // The last shot: an instant white screen and a cut to the camp.
            Set(story.AddComponent<SceneTransition>(), ("nextScene", Scene4), ("loadEvent", killed), ("loadDelay", 0f),
                ("instantFlash", true), ("flashColor", Color.white), ("flashHold", 0.1f), ("blackHold", 1f), ("fadeInDuration", 3f));

            Material hump = Mat("Hump", new Color(0.06f, 0.08f, 0.07f), smoothness: 0.6f);
            // A long shape passing the boat on the left, glimpsed from the corner of the eye.
            GameObject pass = Hump(story.transform, "ShadowPass", hump);
            // Appears 26 m away in the left part of the screen and swims off past its left edge.
            Set(pass.AddComponent<SubmergedShape>(), ("triggerEvent", bootStored), ("delay", 2.5f),
                ("startDistance", 26f), ("startScreenX", 0.3f), ("endDistance", 26f), ("endScreenX", -0.3f),
                ("preferSide", -1), ("duration", 10f),
                ("surfaceHeight", -0.15f), ("depth", 2.5f), ("riseFraction", 0.15f), ("sinkAtEnd", true));
            // Coming straight at the boat from the fog, then diving — and the monster jumps out.
            GameObject approach = Hump(story.transform, "Approach", hump);
            // 26 m away where the player looks, straight at them.
            Set(approach.AddComponent<SubmergedShape>(), ("triggerEvent", revolverReady), ("delay", 1f),
                ("startDistance", 26f), ("startScreenX", 0.5f), ("endDistance", 14f), ("endScreenX", 0.5f),
                ("preferSide", 0), ("duration", 8f),
                ("surfaceHeight", 0f), ("depth", 2.5f), ("riseFraction", 0.12f), ("sinkAtEnd", true), ("finishedEvent", surfacing));

            Save(scene);
        }

        private static GameObject Hump(Transform parent, string name, Material mat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            Prim(PrimitiveType.Sphere, "Back", body, Vector3.zero, new Vector3(1.8f, 1f, 5f), mat, collider: false);
            Prim(PrimitiveType.Sphere, "Hump2", body, new Vector3(0f, -0.1f, -3.8f), new Vector3(1.2f, 0.8f, 2.6f), mat, collider: false);
            Prim(PrimitiveType.Sphere, "Hump3", body, new Vector3(0f, -0.2f, -6.2f), new Vector3(0.8f, 0.55f, 1.8f), mat, collider: false);
            return root;
        }

        // ==================================================================== boot prefab

        private static GameObject BuildBootPrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BootModelPath);
            if (model == null)
            {
                Debug.LogError("Build Story Scenes: boot model not found at " + BootModelPath);
                return null;
            }
            const float scale = 2.2f; // matches the exaggerated scale of the fish

            var root = new GameObject("BootCatch");
            var hang = new GameObject("Hang").transform;
            hang.SetParent(root.transform, false);
            var boot = (GameObject)PrefabUtility.InstantiatePrefab(model);
            boot.transform.SetParent(hang, false);
            boot.transform.localScale = Vector3.one * scale;

            // The model already has the leg sticking out of it. Find the top ring of vertices (the stump's cut).
            Mesh mesh = boot.GetComponentInChildren<MeshFilter>().sharedMesh;
            Bounds mb = mesh.bounds;
            float topY = mb.max.y;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector3 v in mesh.vertices)
            {
                if (v.y < topY - mb.size.y * 0.08f) continue;
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z);
            }
            var collar = new Vector3((minX + maxX) * 0.5f, topY, (minZ + maxZ) * 0.5f);

            float toe = collar.z > mb.center.z ? -1f : 1f; // the toe is at the other end from the shaft
            // Hooked at the back of the top; the toe sags down.
            var hookPoint = new Vector3(collar.x, topY - 0.01f, toe < 0f ? maxZ - 0.012f : minZ + 0.012f);
            boot.transform.localPosition = -hookPoint * scale;
            // Side towards the camera, like the fish (their side normal ends up along the hook's Z).
            hang.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(toe < 0f ? -18f : 18f, 0f, 0f);

            foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BootPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ==================================================================== scene helpers

        private static Scene CopySource(string name)
        {
            string path = $"{ScenesFolder}/{name}.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) AssetDatabase.DeleteAsset(path);
            if (!AssetDatabase.CopyAsset(SourceScene, path)) throw new System.Exception("Could not copy " + SourceScene + " to " + path);
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        /// <summary>Removes the boat, monster, rod, revolver and their HUD / quest / dialogue hooks.</summary>
        private static void StripToPlayerOnly()
        {
            foreach (string path in new[]
                     {
                         "RowBoat", "Monster", "Player/CameraTarget/FishingRodRig", "Player/CameraTarget/RevolverRig",
                         "HUD/BiteIndicator", "HUD/BagPrompt", "HUD/Crosshair", "HUD/AmmoPrompt", "HUD/EndingFlash",
                     })
            {
                GameObject go = GameObject.Find(path);
                if (go != null) Object.DestroyImmediate(go);
            }
            GameObject qs = GameObject.Find("QuestSystem");
            foreach (QuestGiver g in qs.GetComponents<QuestGiver>()) Object.DestroyImmediate(g);
            Set(qs.GetComponent<QuestManager>(), ("startingQuests", new Object[0]));
            GameObject ds = GameObject.Find("DialogueSystem");
            foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>()) Object.DestroyImmediate(t);
        }

        private static GameObject CreateHudText(string name, float y)
        {
            GameObject hud = GameObject.Find("HUD");
            var go = new GameObject(name, typeof(RectTransform)) { layer = hud.layer };
            go.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(900f, 50f);
            Text text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 30;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.color = Color.white;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return go;
        }

        /// <summary>A small always-on dot in the screen centre, so the player knows what E will use.</summary>
        private static void CreateCenterDot()
        {
            GameObject hud = GameObject.Find("HUD");
            var go = new GameObject("CenterDot", typeof(RectTransform)) { layer = hud.layer };
            go.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(5f, 5f);
            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.6f);
            img.raycastTarget = false;
        }

        private static void Interact(GameObject go, string prompt, bool startActive, GameEvent activate, GameEvent use, bool hideOnUse)
        {
            Set(go.AddComponent<Interactable>(), ("prompt", prompt), ("startActive", startActive), ("activateEvent", activate),
                ("useEvent", use), ("singleUse", true), ("hideOnUse", hideOnUse));
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale,
            Material mat, Vector3 euler = default, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = localScale;
            if (mat != null)
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                // Glowing things (unlit) don't block their own light.
                if (mat.shader.name.EndsWith("/Unlit")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void SetBuildScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (string n in new[] { Scene1, Scene2, Scene3, Scene4 })
                list.Add(new EditorBuildSettingsScene($"{ScenesFolder}/{n}.unity", true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (!s.path.StartsWith(ScenesFolder + "/")) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static GameObject[] Append(GameObject[] a, GameObject b)
        {
            var r = new GameObject[a.Length + 1];
            a.CopyTo(r, 0);
            r[a.Length] = b;
            return r;
        }

        // ==================================================================== asset helpers

        /// <summary>
        /// Material, one per name (created or updated). Default colour = grey. With <paramref name="emission"/>
        /// it is URP Unlit in that colour (glowing things: flames, screens, bulbs), otherwise URP Lit.
        /// </summary>
        private static Material Mat(string name, Color color, Color? emission = null, float smoothness = 0.2f)
        {
            if (Materials.TryGetValue(name, out Material cached)) return cached;
            string path = $"{MaterialsFolder}/M_{name.Replace(' ', '_')}.mat";
            Shader shader = Shader.Find(emission.HasValue ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;
            if (color == default) color = new Color(0.5f, 0.5f, 0.5f);
            if (emission.HasValue)
            {
                Color e = emission.Value;
                float max = Mathf.Max(1f, Mathf.Max(e.r, Mathf.Max(e.g, e.b)));
                mat.SetColor("_BaseColor", new Color(e.r / max, e.g / max, e.b / max, 1f));
            }
            else
            {
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", smoothness);
            }
            EditorUtility.SetDirty(mat);
            Materials[name] = mat;
            return mat;
        }

        private static GameEvent Ev(string name, string description)
        {
            GameEvent e = LoadOrCreate<GameEvent>($"{EventsFolder}/{name}.asset");
            Set(e, ("description", description));
            return e;
        }

        private struct Line
        {
            public string Speaker, Text, Camera;
            public float Cps, Hold;
        }

        private static Line L(string speaker, string text, float cps = 0f, float hold = -1f, string camera = "") =>
            new() { Speaker = speaker, Text = text, Cps = cps, Hold = hold, Camera = camera };

        private static DialogueDefinition Dlg(string name, float cps, GameEvent finished, params Line[] lines)
        {
            DialogueDefinition d = LoadOrCreate<DialogueDefinition>($"{DialoguesFolder}/Dialogue_{name}.asset");
            var so = new SerializedObject(d);
            so.FindProperty("charactersPerSecond").floatValue = cps;
            so.FindProperty("blockPlayerInput").boolValue = false;
            so.FindProperty("keepCameraAtEnd").boolValue = false;
            so.FindProperty("startedEvent").objectReferenceValue = null;
            so.FindProperty("finishedEvent").objectReferenceValue = finished;
            SerializedProperty arr = so.FindProperty("lines");
            arr.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                SerializedProperty p = arr.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("speaker").stringValue = lines[i].Speaker ?? "";
                p.FindPropertyRelative("text").stringValue = lines[i].Text;
                p.FindPropertyRelative("charactersPerSecond").floatValue = lines[i].Cps;
                p.FindPropertyRelative("holdTime").floatValue = lines[i].Hold;
                p.FindPropertyRelative("lineEvent").objectReferenceValue = null;
                p.FindPropertyRelative("cameraId").stringValue = lines[i].Camera ?? "";
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            return d;
        }

        private static void HideProgress(QuestDefinition q)
        {
            var so = new SerializedObject(q);
            so.FindProperty("objectives").GetArrayElementAtIndex(0).FindPropertyRelative("hideProgress").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(q);
        }

        private static QuestDefinition Quest(string name, string title, string objective, GameEvent progress, int required,
            bool showProgress, string hint, GameEvent started, float completeDelay, GameEvent completed, QuestDefinition next)
        {
            QuestDefinition q = LoadOrCreate<QuestDefinition>($"{QuestsFolder}/Quest_{name}.asset");
            var so = new SerializedObject(q);
            so.FindProperty("id").stringValue = "Story_" + name;
            so.FindProperty("title").stringValue = title;
            so.FindProperty("description").stringValue = objective;
            SerializedProperty list = so.FindProperty("objectives");
            list.arraySize = 1;
            SerializedProperty o = list.GetArrayElementAtIndex(0);
            o.FindPropertyRelative("description").stringValue = objective;
            o.FindPropertyRelative("progressEvent").objectReferenceValue = progress;
            o.FindPropertyRelative("required").intValue = required;
            o.FindPropertyRelative("alwaysShowProgress").boolValue = showProgress;
            o.FindPropertyRelative("hideProgress").boolValue = false;
            so.FindProperty("screenHint").stringValue = hint;
            so.FindProperty("startCutsceneId").stringValue = "";
            so.FindProperty("startedEvent").objectReferenceValue = started;
            so.FindProperty("completeDelay").floatValue = completeDelay;
            so.FindProperty("completeCutsceneId").stringValue = "";
            so.FindProperty("completedEvent").objectReferenceValue = completed;
            so.FindProperty("nextQuest").objectReferenceValue = next;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(q);
            return q;
        }

        private static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("Build Story Scenes: missing " + path);
            return a;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Sets serialized fields by name (private [SerializeField]s included).</summary>
        private static void Set(Object target, params (string name, object value)[] props)
        {
            var so = new SerializedObject(target);
            foreach ((string name, object value) in props)
            {
                SerializedProperty p = so.FindProperty(name);
                if (p == null)
                {
                    Debug.LogError($"Build Story Scenes: no field '{name}' on {target.GetType().Name}", target);
                    continue;
                }
                switch (value)
                {
                    case null: p.objectReferenceValue = null; break;
                    case Object[] arr:
                        p.arraySize = arr.Length;
                        for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                    case float f: p.floatValue = f; break;
                    case int i: if (p.propertyType == SerializedPropertyType.Float) p.floatValue = i; else p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case string s: p.stringValue = s; break;
                    case Vector3 v3: p.vector3Value = v3; break;
                    case Vector2 v2: p.vector2Value = v2; break;
                    case Color c: p.colorValue = c; break;
                    default: Debug.LogError($"Build Story Scenes: unsupported value type for '{name}'"); break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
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
    }
}
