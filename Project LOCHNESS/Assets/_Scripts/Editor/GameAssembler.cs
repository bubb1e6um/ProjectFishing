using System.Collections.Generic;
using System.IO;
using Lochness.Audio;
using Lochness.Boat;
using Lochness.Dialogue;
using Lochness.Encounter;
using Lochness.Events;
using Lochness.Fishing;
using Lochness.Player;
using Lochness.Quests;
using Lochness.Story;
using Lochness.Weapons;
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
    /// Tools > Lochness > Assemble Game Scenes: builds the playable game from the designers' scenes.
    /// <list type="number">
    /// <item>Game1_Camp — Scene1_Camp_V3 (camp model, characters) + talking heads, dialogue close-ups, voices, sounds;</item>
    /// <item>Game2_Shack — Scene2_Shack_V3 (house interior, the door closed): colliders, the story wired to the real
    ///   furniture, the fridge → fade to black → at the table with breakfast and the TV, gear models, the front door →
    ///   the boat;</item>
    /// <item>Game3_Lake — Scene3_Boat on the real lake map, the monster model, the tackle box, longer fishing;</item>
    /// <item>Game4_CampEnding — Scene1_Camp_V3 with the ending and the credits.</item>
    /// </list>
    /// The designers' scenes are only read: the game scenes are copies in Scenes/Game and are regenerated on every
    /// run, so re-run it after changing the source scenes. Every world sound is 3D (louder the closer the player is).
    /// </summary>
    public static class GameAssembler
    {
        public const string Scene1 = "Game1_Camp";
        public const string Scene2 = "Game2_Shack";
        public const string Scene3 = "Game3_Lake";
        public const string Scene4 = "Game4_CampEnding";

        private const string GameFolder = "Assets/Scenes/Game";
        private const string DataFolder = "Assets/_Data/Game";
        private const string CampSource = "Assets/Scenes/Story/Scene1_Camp_V3.unity";
        private const string ShackSource = "Assets/Scenes/Story/Scene2_Shack_V3.unity";
        private const string BoatSource = "Assets/Scenes/Story/Scene3_Boat.unity";
        private const string LakeModel = "Assets/_Assets/3D Models/Environments/Lake/lake.fbx";
        private const string LakeSky = "Assets/_Assets/3D Models/Environments/Lake/sky.mat";
        private const string MonsterModel = "Assets/_Assets/3D Models/Monster/monster.fbx";
        private const string StoryData = "Assets/_Data/Story";
        private const string StoryMaterials = "Assets/_Assets/Materials/Story";
        private const string SoundsFolder = "Assets/_Assets/Sounds";
        private const string FontPath = "Assets/_Assets/Fonts/GeistPixel/GeistPixel-Regular.ttf";
        private const string ItemsFolder = "Assets/_Assets/3D Models/Items";
        private const string FishFolder = "Assets/_Assets/3D Models/Fishing/Fishes";
        private const string PrefabsFolder = "Assets/_Prefabs";

        // Where the lake map sits (as in LakeMap.unity).
        private static readonly Vector3 LakePosition = new(11.36f, -8.05f, 1.82f);
        // The pier, roughly: from the shore end along the lake.
        private static readonly Vector3 PierShoreEnd = new(-43.67f, 0f, 38.54f);
        private static readonly Vector3 PierDirection = new Vector3(4.22f, 0f, -5.78f).normalized;

        // Speakers.
        private const string OldMan = "Old Man";
        private const string Boy = "Boy in Cap";
        private const string Girl = "Girl";
        private const string Arthur = "Arthur";

        [MenuItem("Tools/Lochness/Assemble Game Scenes")]
        public static void AssembleAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(GameFolder);
            EnsureFolder(DataFolder + "/Events");
            EnsureFolder(DataFolder + "/Quests");
            EnsureFolder(DataFolder + "/Dialogues");

            BuildCamp(ending: false);
            BuildShack();
            BuildLake();
            BuildCamp(ending: true);

            SetBuildScenes();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene($"{GameFolder}/{Scene1}.unity", OpenSceneMode.Single);
            Debug.Log("Assemble Game Scenes: done — " + GameFolder);
        }

        // ================================================================== 1 / 4: camp

        private static void BuildCamp(bool ending)
        {
            Scene scene = CopyScene(CampSource, ending ? Scene4 : Scene1);
            DestroyRoot(scene, "Camp"); // the old placeholder camp, switched off by the designers

            Transform fire = FindDeep(Root(scene, "camp").transform, "campfire");
            Vector3 firePos = fire != null ? fire.position : Vector3.zero;

            // ---- characters: talking heads and close-ups
            var people = new (string obj, string speaker, string cam, float side)[]
            {
                ("old_man", OldMan, "Cam_OldMan", 0.22f),
                ("guy", Boy, "Cam_Boy", -0.2f),
                ("girl", Girl, "Cam_Girl", 0.2f),
            };
            var heads = new Dictionary<string, Transform>();
            foreach ((string obj, string speaker, string cam, float side) in people)
            {
                GameObject go = Root(scene, obj);
                Transform head = HeadBone(go.transform);
                heads[speaker] = head;
                Set(go.AddComponent<ModelTalkingIndicator>(), ("speaker", speaker), ("headBone", head));
                PlaceCloseUp(GameObject.Find(cam), head.position + Vector3.up * 0.1f, firePos, side);
            }

            // ---- voices: kids — dialogueSound1, adults — dialogueSound2 (dialogueSound3 if there is no 2)
            AudioClip kid = Clip("dialogueSound1");
            AudioClip adult = AdultVoice();
            GameObject ds = GameObject.Find("DialogueSystem");
            Voices(ds, adult,
                Voice(OldMan, adult, 0.82f, heads[OldMan], 0.8f),
                Voice(Boy, kid, 1.0f, heads[Boy], 0.7f),
                Voice(Girl, kid, 1.15f, heads[Girl], 0.7f),
                Voice("Hiker", adult, 1.05f, null, 0.45f),
                Voice("Student", adult, 1.12f, null, 0.45f),
                Voice("Everybody", adult, 1.0f, null, 0.0f));

            // ---- sounds
            var sounds = new GameObject("Sounds").transform;
            Sound(sounds, "Campfire", firePos + Vector3.up * 0.4f, Clip("campfireAmbience"), 0.9f, loop: true, onStart: true, min: 1.5f, max: 22f);
            Sound(sounds, "ForestAmbience", firePos, Clip("horrorForestAmbience"), ending ? 0.35f : 0.22f, loop: true, onStart: true, positional: false, fadeIn: 3f);

            GameObject story = Root(scene, "Story");
            if (!ending)
            {
                // The campers chatting before the old man wakes up.
                EventSound crowd = Sound(sounds, "CrowdChatter", firePos + new Vector3(0f, 1f, 2f), Clip("crowdAmbience"), 0.35f, loop: true, onStart: true, min: 3f, max: 25f, fadeIn: 1f);
                Set(crowd, ("stopAfter", 11f), ("fadeOut", 4f));
                Set(story.GetComponent<SceneTransition>(), ("nextScene", Scene2));
                FaceAtStart(Root(scene, "Player"), heads[OldMan].position + Vector3.up * 0.1f);
                // The Camper's lines are the Girl's (with her close-up). From the very first line the camera is on the
                // old man (asleep while the others chat).
                DialogueDefinition camp = CopyDialogue("S1_Camp", "G1_Camp");
                var so = new SerializedObject(camp);
                SerializedProperty lines = so.FindProperty("lines");
                bool oldManSpoke = false;
                for (int i = 0; i < lines.arraySize; i++)
                {
                    SerializedProperty speaker = lines.GetArrayElementAtIndex(i).FindPropertyRelative("speaker");
                    SerializedProperty cam = lines.GetArrayElementAtIndex(i).FindPropertyRelative("cameraId");
                    if (speaker.stringValue == "Camper")
                    {
                        speaker.stringValue = Girl;
                        cam.stringValue = "Cam_Girl";
                    }
                    oldManSpoke |= speaker.stringValue == OldMan;
                    if (!oldManSpoke && string.IsNullOrEmpty(cam.stringValue)) cam.stringValue = "Cam_OldMan";
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(camp);
                foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>())
                    if (new SerializedObject(t).FindProperty("dialogue").objectReferenceValue?.name == "Dialogue_S1_Camp") Set(t, ("dialogue", camp));
            }
            else
            {
                foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>()) Object.DestroyImmediate(t);
                var endDialogue = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_S4_CampEnding.asset");
                GameEvent done = Load<GameEvent>($"{StoryData}/Events/Story_EndingDialogueFinished.asset");
                Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", endDialogue), ("playOnStart", true), ("delay", 0.5f));
                // Comes in from the white flash of the last shot.
                Set(story.GetComponent<SceneTransition>(), ("nextScene", ""), ("loadEvent", null), ("blackHold", 0.15f), ("fadeInDuration", 1.2f));
                Sound(sounds, "Scream", firePos, Clip("horrorSound"), 0.6f, onStart: true, positional: false);

                var lightningGo = new GameObject("Lightning");
                lightningGo.transform.rotation = Quaternion.Euler(55f, 200f, 0f);
                Light lightning = lightningGo.AddComponent<Light>();
                lightning.type = LightType.Directional;
                lightning.color = new Color(0.8f, 0.85f, 1f);
                lightning.intensity = 0f;
                lightning.shadows = LightShadows.None;
                lightning.enabled = false;
                Set(story.AddComponent<ThunderStrike>(), ("triggerEvent", done), ("delay", 0.15f), ("flashLight", lightning), ("flashIntensity", 3.5f));
                BuildCredits(done);
            }
            Save(scene);
        }

        /// <summary>Turns the player (yaw) and sets the start pitch so the first thing in view is <paramref name="target"/>.</summary>
        private static void FaceAtStart(GameObject player, Vector3 target)
        {
            var setup = player.GetComponent<StoryPlayerSetup>();
            var look = player.GetComponent<PlayerLook>();
            float eyeHeight = new SerializedObject(setup).FindProperty("eyeHeight").floatValue;
            if (eyeHeight <= 0f) eyeHeight = look.CameraTarget.localPosition.y;
            Vector3 eye = player.transform.position + Vector3.up * eyeHeight;
            Vector3 flat = target - eye;
            flat.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            float pitch = Mathf.Atan2(eye.y - target.y, flat.magnitude) * Mathf.Rad2Deg; // + = down
            Set(setup, ("startPitch", pitch));
        }

        private static Transform HeadBone(Transform model)
        {
            Transform best = FindDeep(model, "spine.005") ?? FindDeep(model, "spine.004") ?? FindDeep(model, "spine.003");
            return best != null ? best : model;
        }

        /// <summary>A close-up of a head, from the fire's side, slightly off-axis.</summary>
        private static void PlaceCloseUp(GameObject cam, Vector3 head, Vector3 fire, float side)
        {
            if (cam == null) return;
            Vector3 toFire = fire - head;
            toFire.y = 0f;
            toFire.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, toFire);
            Vector3 pos = head + toFire * 1.3f + right * side - Vector3.up * 0.03f;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(head - pos, Vector3.up));
            var vcam = cam.GetComponent<CinemachineCamera>();
            LensSettings lens = vcam.Lens;
            lens.FieldOfView = 40f;
            lens.NearClipPlane = 0.05f;
            vcam.Lens = lens;
        }

        /// <summary>The game's title, then the team (from the project document), frame by frame over black.</summary>
        private static void BuildCredits(GameEvent trigger)
        {
            var go = new GameObject("Credits");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1100; // above ScreenFader (1000)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var frames = new List<(CanvasGroup group, float hold)>
            {
                (CreditsFrame(go.transform, "Title", ("Loch Ness Fishing", 120, 0f, true)), 3f),
                (Person(go.transform, "Toktogulov \"bubb1e\" Arsen", "Coder, game design", 0f), 2f),
                (Person(go.transform, "Djairbekov \"chedsaw\" Chyngyz", "3D artist, game design", 0f), 2f),
                (Person(go.transform, "Iskenderov Arsen", "Scriptwriter", 0f), 2f),
            };
            CanvasGroup last = Person(go.transform, "Salmin Abdulrahman", "Sound designer", 130f);
            AddCreditsText(last.transform, "Role", "QA tester", 40, -95f, false);
            AddCreditsText(last.transform, "Name", "Kerimbekov Tilek", 76, -165f, true);
            last.name = "Team";
            frames.Add((last, 4f));

            CreditsRoll roll = go.AddComponent<CreditsRoll>();
            Set(roll, ("triggerEvent", trigger), ("delay", 1.2f), ("fadeOut", 2.5f), ("blackBefore", 0.8f), ("frameFade", 0.8f), ("blackBetween", 0.4f));
            var so = new SerializedObject(roll);
            SerializedProperty list = so.FindProperty("frames");
            list.arraySize = frames.Count;
            for (int i = 0; i < frames.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("group").objectReferenceValue = frames[i].group;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("hold").floatValue = frames[i].hold;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CanvasGroup Person(Transform parent, string name, string role, float y) =>
            CreditsFrame(parent, name, (role, 40, y + 35f, false), (name, 76, y - 35f, true));

        private static CanvasGroup CreditsFrame(Transform parent, string name, params (string text, int size, float y, bool bright)[] lines)
        {
            var frame = new GameObject(name, typeof(RectTransform));
            frame.transform.SetParent(parent, false);
            var rect = (RectTransform)frame.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var group = frame.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            foreach ((string text, int size, float y, bool bright) in lines)
                AddCreditsText(frame.transform, bright ? "Name" : "Role", text, size, y, bright);
            frame.SetActive(false);
            return group;
        }

        private static void AddCreditsText(Transform parent, string name, string value, int size, float y, bool bright)
        {
            var textGo = new GameObject(name, typeof(RectTransform));
            textGo.transform.SetParent(parent, false);
            var rect = (RectTransform)textGo.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(0f, size * 1.6f);
            rect.anchoredPosition = new Vector2(0f, y);
            Text text = textGo.AddComponent<Text>();
            text.font = GameFont();
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = bright ? new Color(0.88f, 0.88f, 0.86f) : new Color(0.55f, 0.57f, 0.58f);
            text.text = value;
            text.raycastTarget = false;
        }

        // ================================================================== 2: the shack

        // The designers' interior ("house" root at DesignRoot, not rotated). Coordinates in "D" = that scene's world.
        private static readonly Vector3 DesignRoot = new(0.75f, 0.55f, 4f);
        private const float InteriorMinX = -3.25f, InteriorMaxX = 3.29f, InteriorMinZ = 2.40f, InteriorMaxZ = 7.60f;
        private const float Floor = 0.55f, Ceiling = 3.55f;

        private static Vector3 D(float x, float y, float z) => new Vector3(x, y, z) - DesignRoot; // → interior local

        /// <summary>
        /// The shack, closed: wake up → the fridge → fade to black (Arthur cooks) → at the table with breakfast and the
        /// TV on → the news → he stands up → the gear → the front door → the boat (scene 3).
        /// </summary>
        private static void BuildShack()
        {
            Scene scene = CopyScene(ShackSource, Scene2);

            // ---- story assets
            GameEvent fridge = StoryEvent("Story_FridgeOpened");
            GameEvent news = StoryEvent("Story_NewsFinished");
            GameEvent gearDone = StoryEvent("Story_GearCollected");
            GameEvent leaveQuest = StoryEvent("Story_LeaveQuestStarted");
            GameEvent left = StoryEvent("Story_ShackLeft");
            GameEvent served = Ev("Game_BreakfastServed", "Scene 2: black screen after the fridge — breakfast is on the table, the TV is on.");
            GameEvent atTable = Ev("Game_AtBreakfastTable", "Scene 2: faded back in at the table — the news.");

            QuestDefinition qLeave = Load<QuestDefinition>($"{StoryData}/Quests/Quest_S2_Leave.asset"); // the front door
            QuestDefinition qGear = CopyQuest($"{StoryData}/Quests/Quest_S2_Gear.asset", "G2_Gear", qLeave);
            QuestDefinition qFridge = CopyQuest($"{StoryData}/Quests/Quest_S2_Fridge.asset", "G2_Fridge", null); // no cooking quests
            Set(qFridge, ("screenHint", "")); // no "Look at things and press [E]" at the start

            var dWake = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_S2_WakeUp.asset");
            var dFridge = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_S2_Fridge.asset");
            var dNews = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_S2_News.asset");
            var dGear = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_S2_GearDone.asset");

            // ---- interior
            Transform interior = Root(scene, "house").transform;
            if (PrefabUtility.IsPartOfPrefabInstance(interior.gameObject))
                PrefabUtility.UnpackPrefabInstance(interior.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            interior.gameObject.AddComponent<FootstepSurface>();
            GameObject raincoat = Root(scene, "raincoat");
            raincoat.transform.SetParent(interior, true);
            // The pan stays cold on the stove: the cooking happens off screen.
            Transform pan = Root(scene, "pan").transform;
            pan.Find("Sizzle Particle").gameObject.SetActive(false);

            // Furniture colliders (fitted to the meshes).
            foreach (string n in new[] { "bed", "bedside_shelf", "bookshelf", "chair", "freezer", "stove", "table", "tv", "door" })
            {
                Transform t = interior.Find(n);
                if (t != null && t.GetComponent<Collider>() == null) t.gameObject.AddComponent<BoxCollider>();
            }
            BuildShell(interior);

            // The fridge; the front door (closed) — the way out once the gear is collected.
            Interact(interior.Find("freezer").gameObject, "[E] Open the fridge", true, null, fridge, false, Clip("click1"));
            Interact(interior.Find("door").gameObject, "[E] Go fishing", false, leaveQuest, left, false, Clip("click2"));

            // Breakfast: the food is on the table after the fade.
            GameObject food = interior.Find("food").gameObject;
            food.SetActive(false);

            // The chair: seated on black, stands up after the news.
            var seatGo = new GameObject("BreakfastSeat");
            seatGo.transform.SetParent(interior, false);
            seatGo.transform.localPosition = D(0.62f, 1.0f, 6.8f);
            seatGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // faces the table and the TV (+X)
            var standGo = new GameObject("BreakfastStandPoint");
            standGo.transform.SetParent(interior, false);
            standGo.transform.localPosition = D(0.6f, Floor + 0.05f, 6.0f);
            BoatSeat chairSeat = seatGo.AddComponent<BoatSeat>();
            Set(chairSeat, ("eyeHeight", 0.72f), ("yawLimit", 100f), ("interactRadius", 0.01f), ("standUpPoint", standGo.transform), ("maxStandUpSpeed", 100f));

            // The TV.
            GameObject screen = Prim(PrimitiveType.Cube, "ScreenOn", interior, D(2.395f, 1.83f, 6.8f), new Vector3(0.01f, 0.42f, 0.56f), StoryMat("Screen_On"), collider: false);
            screen.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var tvLightGo = new GameObject("TVLight");
            tvLightGo.transform.SetParent(interior, false);
            tvLightGo.transform.localPosition = D(2.05f, 1.85f, 6.8f);
            Light tvLight = tvLightGo.AddComponent<Light>();
            tvLight.type = LightType.Point;
            tvLight.color = new Color(0.6f, 0.75f, 1f);
            tvLight.intensity = 1.5f;
            tvLight.range = 3.5f;
            Set(tvLightGo.AddComponent<LightFlicker>(), ("amount", 0.35f), ("speed", 9f));
            screen.SetActive(false);
            tvLightGo.SetActive(false);

            // Gear from the old placeholder shack, placed around the real one.
            Transform oldHouse = Root(scene, "Shack").transform.Find("House");
            AudioClip pickUp = Clip("putItemInventory");
            Gear(oldHouse, interior, "FishingRod", D(3.05f, Floor + 0.02f, 2.62f), null, pickUp);
            // The rest are real models now: the lamp and the lighter from the designers' prefabs, the tackle box model,
            // the raincoat hanging in the scene. They take over the placeholders' Interactables (the gear quest).
            GearModel(oldHouse, "Lamp", PlaceModel(Load<GameObject>($"{ItemsFolder}/Prefabs/lamp.prefab"), interior,
                D(-1.0f, 1.16f, 3.35f), Quaternion.identity, 1f), "[E] Take the lamp", pickUp);
            // The model is about 5x a real Zippo: scaled down (a bit larger than life, so it is easy to spot).
            GearModel(oldHouse, "Zippo", PlaceModel(Load<GameObject>($"{ItemsFolder}/Prefabs/lighter.prefab"), interior,
                D(1.9f, 1.43f, 6.5f), Quaternion.Euler(0f, 20f, 0f), 0.45f), "[E] Take the Zippo lighter", pickUp);
            GearModel(oldHouse, "TackleBag", PlaceModel(Load<GameObject>($"{ItemsFolder}/tacklebox.fbx"), interior,
                D(2.65f, Floor, 4.6f), Quaternion.identity, 1f), "[E] Take the tackle box", pickUp);
            GearModel(oldHouse, "Raincoat", raincoat, "[E] Take the raincoat", pickUp);
            DestroyRoot(scene, "Shack");

            // ---- logic
            GameObject story = Root(scene, "Story");
            foreach (ObjectActivator a in story.GetComponents<ObjectActivator>()) Object.DestroyImmediate(a);
            Set(story.GetComponent<SceneTransition>(), ("nextScene", Scene3), ("loadEvent", left), ("loadDelay", 0.3f),
                ("fadeOutDuration", 2.5f), ("blackHold", 1f), ("fadeInDuration", 3.5f));
            // The fridge → black (he cooks) → at the table with breakfast and the TV on.
            Set(story.AddComponent<FadeCut>(), ("triggerEvent", fridge), ("delay", 2.6f), ("fadeOut", 1.2f), ("hold", 3.5f), ("fadeIn", 1.8f),
                ("activate", new Object[] { food, screen, tvLightGo }), ("blackEvent", served), ("finishedEvent", atTable));
            Set(story.AddComponent<SeatOnEvent>(), ("seat", chairSeat), ("sitEvent", served), ("standEvent", news), ("standDelay", 0.6f));

            GameObject qs = Root(scene, "QuestSystem");
            foreach (QuestGiver g in qs.GetComponents<QuestGiver>()) Object.DestroyImmediate(g);
            Set(qs.GetComponent<QuestManager>(), ("startingQuests", new Object[] { qFridge }));
            Set(qs.AddComponent<QuestGiver>(), ("quest", qGear), ("giveOnEvent", news), ("eventDelay", 0.5f));

            GameObject ds = Root(scene, "DialogueSystem");
            foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>()) Object.DestroyImmediate(t);
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", dWake), ("playOnStart", true), ("delay", 3.5f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", dFridge), ("triggerEvent", fridge), ("delay", 0.2f), ("interrupt", true));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", dNews), ("triggerEvent", atTable), ("delay", 1f));
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", dGear), ("triggerEvent", gearDone), ("delay", 0.3f));
            AudioClip adult = AdultVoice();
            Voices(ds, adult, Voice(Arthur, adult, 0.92f, null, 0.6f), Voice("TV", adult, 1.08f, screen.transform, 0.8f));

            // ---- player: wakes up by the bed
            GameObject player = Root(scene, "Player");
            player.transform.SetPositionAndRotation(interior.TransformPoint(D(-0.3f, Floor + 0.05f, 3.25f)), Quaternion.Euler(0f, interior.eulerAngles.y, 0f));
            Footsteps(player);

            // ---- sounds: birds outside the walls; on black — the stove, the plate, the TV
            var sounds = new GameObject("Sounds").transform;
            Vector3 c = interior.TransformPoint(D((InteriorMinX + InteriorMaxX) * 0.5f, 2f, (InteriorMinZ + InteriorMaxZ) * 0.5f));
            Sound(sounds, "BirdsEast", c + Vector3.right * 6f, Clip("houseAmbienceBird"), 0.55f, loop: true, onStart: true, min: 3f, max: 30f);
            Sound(sounds, "BirdsWest", c - Vector3.right * 6f + Vector3.forward * 2f, Clip("houseAmbienceBird"), 0.4f, loop: true, onStart: true, min: 3f, max: 30f);
            EventSound stoveOn = Sound(sounds, "StoveClick", pan.position, Clip("click2"), 0.8f, min: 1f, max: 12f);
            Set(stoveOn, ("triggerEvent", served), ("delay", 0.3f));
            EventSound plate = Sound(sounds, "Plate", food.transform.position, Clip("putItemInventory"), 0.7f, min: 1f, max: 12f);
            Set(plate, ("triggerEvent", served), ("delay", 1.8f));
            EventSound tvClick = Sound(sounds, "TVClick", screen.transform.position, Clip("click1"), 0.8f, min: 1f, max: 12f);
            Set(tvClick, ("triggerEvent", served), ("delay", 2.9f));

            Save(scene);
        }

        /// <summary>Box colliders of the floor, the walls and the ceiling (the house is closed).</summary>
        private static void BuildShell(Transform interior)
        {
            var shell = new GameObject("ShellColliders").transform;
            shell.SetParent(interior, false);
            const float t = 0.3f;
            float x0 = InteriorMinX, x1 = InteriorMaxX, z0 = InteriorMinZ, z1 = InteriorMaxZ;
            Box(shell, "Floor", new Vector3(x0, Floor - 0.2f, z0), new Vector3(x1, Floor, z1));
            Box(shell, "Ceiling", new Vector3(x0 - t, Ceiling, z0 - t), new Vector3(x1 + t, Ceiling + 0.2f, z1 + t));
            Box(shell, "Wall_W", new Vector3(x0 - t, Floor, z0 - t), new Vector3(x0, Ceiling, z1 + t));
            Box(shell, "Wall_N", new Vector3(x0 - t, Floor, z1), new Vector3(x1 + t, Ceiling, z1 + t));
            Box(shell, "Wall_S", new Vector3(x0 - t, Floor, z0 - t), new Vector3(x1 + t, Ceiling, z0));
            Box(shell, "Wall_E", new Vector3(x1, Floor, z0 - t), new Vector3(x1 + t, Ceiling, z1 + t));
        }

        private static void Box(Transform parent, string name, Vector3 min, Vector3 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = D((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, (min.z + max.z) * 0.5f);
            go.AddComponent<BoxCollider>().size = max - min;
        }

        /// <summary>A model placed with the bottom of its renderers' bounds at <paramref name="bottom"/> (parent space).</summary>
        private static GameObject PlaceModel(GameObject prefab, Transform parent, Vector3 bottom, Quaternion rotation, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rotation;
            go.transform.localScale = Vector3.one * scale;
            go.transform.localPosition = bottom;
            Bounds b = RendererBounds(go);
            Vector3 target = parent.TransformPoint(bottom);
            go.transform.position += target - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        private static Bounds RendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            return b;
        }

        /// <summary>Makes a model a piece of gear: a collider around it and the placeholder's Interactable.</summary>
        private static void GearModel(Transform from, string placeholder, GameObject model, string prompt, AudioClip sound)
        {
            Transform ph = from != null ? from.Find(placeholder) : null;
            var source = ph != null ? ph.GetComponent<Interactable>() : null;
            if (source == null)
            {
                Debug.LogError("Assemble Game Scenes: gear '" + placeholder + "' not found in the placeholder shack");
                return;
            }
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Bounds world = RendererBounds(model);
            var local = new Bounds(model.transform.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? world.min.x : world.max.x, (i / 2) % 2 == 0 ? world.min.y : world.max.y, i < 4 ? world.min.z : world.max.z);
                local.Encapsulate(model.transform.InverseTransformPoint(corner));
            }
            var box = model.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = Vector3.Max(local.size, Vector3.one * 0.08f / Mathf.Max(0.01f, model.transform.lossyScale.x));
            UnityEditorInternal.ComponentUtility.CopyComponent(source);
            UnityEditorInternal.ComponentUtility.PasteComponentAsNew(model);
            Set(model.GetComponent<Interactable>(), ("prompt", prompt), ("useSound", sound));
            model.name = placeholder;
        }

        private static void Gear(Transform from, Transform interior, string name, Vector3 local, Quaternion? rotation, AudioClip sound)
        {
            Transform t = from != null ? from.Find(name) : null;
            if (t == null)
            {
                Debug.LogError("Assemble Game Scenes: gear '" + name + "' not found in the placeholder shack");
                return;
            }
            Quaternion r = rotation ?? t.localRotation;
            t.SetParent(interior, false);
            t.localPosition = local;
            t.localRotation = r;
            var interactable = t.GetComponent<Interactable>();
            if (interactable != null) Set(interactable, ("useSound", sound));
        }

        // ================================================================== 3: the lake

        private static void BuildLake()
        {
            Scene scene = CopyScene(BoatSource, Scene3);
            GameObject lake = InstantiateLake();
            RenderSettings.skybox = Load<Material>(LakeSky);
            // 300 m of water cover the whole lake; a 1 km plane has triangles so big the PSX water shader drops them.
            Root(scene, "WaterPlane").transform.localScale = new Vector3(30f, 1f, 30f);

            // Put the boat (and everything placed around it) out on the lake, past where scene 2 ends.
            Vector3 pierEnd = FindPierEnd(out _);
            Quaternion rot = Quaternion.LookRotation(-PierDirection, Vector3.up);
            Vector3 origin = new(pierEnd.x + PierDirection.x * 30f, 0f, pierEnd.z + PierDirection.z * 30f);
            foreach (string n in new[] { "RowBoat", "Player", "Main Camera", "PlayerCamera", "Monster" })
            {
                GameObject go = Root(scene, n);
                go.transform.SetPositionAndRotation(origin + rot * go.transform.position, rot * go.transform.rotation);
            }
            Root(scene, "RowBoat").AddComponent<FootstepSurface>();

            // ---- the monster model
            GameObject monsterPrefab = Load<GameObject>(MonsterModel);
            Monster monster = Root(scene, "Monster").GetComponent<Monster>();
            Transform body = monster.transform.Find("Body");
            Object.DestroyImmediate(body.GetComponent<CapsuleCollider>());
            Object.DestroyImmediate(body.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(body.GetComponent<MeshFilter>());
            body.localScale = Vector3.one;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            model.name = "MonsterModel";
            model.transform.SetParent(body, false);
            model.transform.localPosition = new Vector3(0f, -body.localPosition.y - 0.7f, 0f);
            // The model looks along −Z, the monster faces the player along +Z: turned around, face to face.
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var mc = model.AddComponent<MeshCollider>();
            mc.sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
            Set(monster, ("distance", 26f), ("sinkDepth", 8f));
            // It comes up 26 m away and swims at the player; the first empty click scares it under; it comes back
            // up 5 s after the revolver is loaded and swims at the player again — three shots, or the end at 2 m.
            GameEvent resurfaced = Ev("Game_MonsterResurfaced", "Scene 3: the monster comes back up after the revolver is loaded.");
            Set(monster, ("diveEvent", Load<GameEvent>("Assets/_Data/Events/RevolverDryFired.asset")), ("diveDuration", 1.2f),
                ("resurfaceEvent", Load<GameEvent>("Assets/_Data/Events/RevolverLoaded.asset")), ("resurfaceDelay", 5f),
                ("approachSpeed", 1f), ("reachDistance", 2f), ("resurfacedEvent", resurfaced),
                ("reachedEvent", Load<GameEvent>("Assets/_Data/Events/MonsterKilled.asset")));

            // The hump coming at the boat out of the fog: the creature itself, neck up.
            Transform approach = Root(scene, "Story").transform.Find("Approach");
            Transform approachBody = approach.Find("Body");
            for (int i = approachBody.childCount - 1; i >= 0; i--) Object.DestroyImmediate(approachBody.GetChild(i).gameObject);
            var swimmer = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            swimmer.name = "MonsterModel";
            swimmer.transform.SetParent(approachBody, false);
            swimmer.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            swimmer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // The monster itself comes straight up and at the player now: the hump stays unused.
            Set(approach.GetComponent<SubmergedShape>(), ("depth", 7.5f), ("triggerEvent", null), ("finishedEvent", null));
            Set(monster, ("appearEvent", Load<GameEvent>("Assets/_Data/Story/Events/Story_RevolverReady.asset")),
                ("appearDelay", 1.5f), ("risingEvent", Load<GameEvent>("Assets/_Data/Story/Events/Story_MonsterSurfacing.asset")));

            // ---- logic
            GameObject story = Root(scene, "Story");
            Set(story.GetComponent<SceneTransition>(), ("nextScene", Scene4));
            BuildFishingStory(scene, story);

            // ---- sounds
            GameObject player = Root(scene, "Player");
            Footsteps(player);
            AudioClip adult = AdultVoice();
            Voices(Root(scene, "DialogueSystem"), adult, Voice(Arthur, adult, 0.92f, null, 0.6f));

            FishingRodController rod = player.GetComponentInChildren<FishingRodController>(true);
            Set(rod.gameObject.AddComponent<FishingAudio>(), ("cast", Clip("casting")), ("reelOut", Clip("fishingReel.")),
                ("reelIn", Clip("fishingReelReelingIn")), ("splash", Clip("waterHookSplash")), ("store", Clip("putItemInventory")));
            RevolverController revolver = player.GetComponentInChildren<RevolverController>(true);
            Set(revolver.gameObject.AddComponent<RevolverAudio>(), ("draw", Clip("revolverPickup")), ("shot", Clip("revolverShot")),
                ("dryFire", Clip("emptyRevolver")), ("reload", Clip("revolverReload")));

            GameEvent fishDone = StoryEvent("Story_FishQuestDone");
            GameEvent bootStored = StoryEvent("Story_BootStored");
            GameEvent revolverReady = StoryEvent("Story_RevolverReady");
            GameEvent surfacing = StoryEvent("Story_MonsterSurfacing");
            var sounds = new GameObject("Sounds").transform;
            EventSound calm = Sound(sounds, "LakeAmbience", Vector3.zero, Clip("lake_sound"), 0.5f, loop: true, onStart: true, positional: false, fadeIn: 2f);
            Set(calm, ("stopEvent", fishDone), ("fadeOut", 12f));
            EventSound tension = Sound(sounds, "Tension", Vector3.zero, Clip("horrorTension"), 0.55f, loop: true, positional: false, fadeIn: 14f);
            Set(tension, ("triggerEvent", fishDone), ("delay", 2f));
            EventSound sting = Sound(sounds, "ShadowSting", Vector3.zero, Clip("horrorSound"), 0.75f, positional: false);
            Set(sting, ("triggerEvent", bootStored), ("delay", 3f));
            EventSound approachSound = Sound(sounds, "ApproachSting", Vector3.zero, Clip("horrorSound"), 1f, min: 8f, max: 90f);
            Set(approachSound, ("triggerEvent", revolverReady), ("delay", 1.5f), ("follow", approachBody));
            EventSound roar = Sound(sounds, "MonsterSurfacing", Vector3.zero, Clip("horrorSound (1)"), 1f, min: 8f, max: 120f);
            Set(roar, ("triggerEvent", surfacing), ("follow", body));
            EventSound roarAgain = Sound(sounds, "MonsterResurfacing", Vector3.zero, Clip("horrorSound (1)"), 1f, min: 8f, max: 120f);
            Set(roarAgain, ("triggerEvent", Load<GameEvent>($"{DataFolder}/Events/Game_MonsterResurfaced.asset")), ("follow", body));

            _ = lake;
            Save(scene);
        }

        /// <summary>
        /// Longer fishing: 5 fish → the oars vanish behind the player's back → 7 fish → the fog and the boot →
        /// 5 fish → "is anyone here?", the revolver and the monster. Every fish is one of three kinds at random.
        /// </summary>
        private static void BuildFishingStory(Scene scene, GameObject story)
        {
            GameEvent fishDone = StoryEvent("Story_FishQuestDone"); // the fog, the tension, the boot quest
            GameEvent bootStored = StoryEvent("Story_BootStored");
            GameEvent firstDone = Ev("Game_FirstFishDone", "Scene 3: the first 5 fish are in the bag — the oars vanish.");
            GameEvent oarsGone = Ev("Game_OarsVanished", "Scene 3: the oars vanished while the player wasn't looking.");
            GameEvent lastDone = Ev("Game_LastFishDone", "Scene 3: 5 more fish after the boot — something is out there.");

            QuestDefinition q3 = FishQuest("G3_Fish3", "Just a Few More", 5, lastDone, null);
            QuestDefinition q2 = FishQuest("G3_Fish2", "No Way Home", 7, fishDone, null);
            QuestDefinition q1 = FishQuest("G3_Fish1", "Another Day, Another Slay", 5, firstDone, q2);

            GameObject qs = Root(scene, "QuestSystem");
            Set(qs.GetComponent<QuestManager>(), ("startingQuests", new Object[] { q1 }));
            Set(qs.AddComponent<QuestGiver>(), ("quest", q3), ("giveOnEvent", bootStored), ("eventDelay", 1.5f));

            // The oars: gone the first moment the player looks away; Arthur notices at once.
            Transform boat = Root(scene, "RowBoat").transform;
            Set(story.AddComponent<VanishWhenUnseen>(), ("triggerEvent", firstDone), ("delay", 3f),
                ("targets", new Object[] { boat.Find("OarlockL").gameObject, boat.Find("OarlockR").gameObject }),
                ("disable", new Object[] { boat.GetComponent<BoatRowingController>() }),
                ("maxWait", 40f), ("vanishedEvent", oarsGone));
            DialogueDefinition dOars = DlgLines("G3_OarsGone",
                (Arthur, "Wait... Where in the hell are my oars?!"),
                (Arthur, "Damn it... Well, the fish ain't gonna catch themselves."));

            GameObject ds = Root(scene, "DialogueSystem");
            Set(ds.AddComponent<DialogueTrigger>(), ("dialogue", dOars), ("triggerEvent", oarsGone), ("delay", 0.2f), ("interrupt", true));
            // "Hey... Mr. Fish..? Is anyone here?" — now after the last fish, not right after the boot.
            // The bullets are in the tackle box now, not in a backpack.
            DialogueDefinition dEmpty = CopyDialogue("S3_RevolverEmpty", "G3_RevolverEmpty",
                ("The bullets... they're in my backpack!", "The bullets... they're in my tackle box!"));
            // The boot: only the Timberlands lines.
            DialogueDefinition dBoot = CopyDialogue("S3_Boot", "G3_Boot");
            KeepLines(dBoot, "Oh yeah, one more pair of free Timberlands.", "My size, bitch.");
            foreach (DialogueTrigger t in ds.GetComponents<DialogueTrigger>())
            {
                var so = new SerializedObject(t);
                Object d = so.FindProperty("dialogue").objectReferenceValue;
                if (d != null && d.name == "Dialogue_S3_Shadow") Set(t, ("triggerEvent", lastDone), ("delay", 2.5f));
                if (d != null && d.name == "Dialogue_S3_RevolverEmpty") Set(t, ("dialogue", dEmpty));
                if (d != null && d.name == "Dialogue_S3_Boot") Set(t, ("dialogue", dBoot));
            }
            TackleBox(boat);

            // Three kinds of fish, and a little more waiting for a bite.
            var bite = Object.FindAnyObjectByType<FishingBiteController>(FindObjectsInactive.Include);
            Set(bite, ("fishVariants", FishVariants()), ("minBiteDelay", 2f), ("maxBiteDelay", 7f));
        }

        /// <summary>The fish bag (a placeholder cube) becomes the tackle box from scene 2; it also holds the bullets.</summary>
        private static void TackleBox(Transform boat)
        {
            Transform bag = boat.Find("Bag");
            Vector3 bottom = bag.localPosition - Vector3.up * bag.localScale.y * 0.5f; // on the boat's floor
            Object.DestroyImmediate(bag.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(bag.GetComponent<MeshFilter>());
            bag.localScale = Vector3.one;
            GameObject model = PlaceModel(Load<GameObject>($"{ItemsFolder}/tacklebox.fbx"), boat, bottom, Quaternion.identity, 1f);
            model.name = "tacklebox";
            model.transform.SetParent(bag, true);
            model.layer = bag.gameObject.layer;
            // The collider fits the model's mesh (the model isn't rotated or scaled in the bag).
            Bounds mesh = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = bag.GetComponent<BoxCollider>();
            box.size = mesh.size;
            box.center = bag.InverseTransformPoint(model.transform.TransformPoint(mesh.center));
            // Only for aiming at it (E): a solid box would push the boat when a hooked fish swings into it.
            box.isTrigger = true;
            Set(bag.GetComponent<FishBag>(), ("prompt", "[E] Put the fish in the tackle box"));
        }

        private static void KeepLines(DialogueDefinition d, params string[] keep)
        {
            var so = new SerializedObject(d);
            SerializedProperty lines = so.FindProperty("lines");
            for (int i = lines.arraySize - 1; i >= 0; i--)
                if (System.Array.IndexOf(keep, lines.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue) < 0)
                    lines.DeleteArrayElementAtIndex(i);
            if (lines.arraySize != keep.Length) Debug.LogError("Assemble Game Scenes: not all kept lines found in " + d.name, d);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        private static DialogueDefinition CopyDialogue(string source, string name, params (string from, string to)[] replace)
        {
            var src = Load<DialogueDefinition>($"{StoryData}/Dialogues/Dialogue_{source}.asset");
            DialogueDefinition d = LoadOrCreate<DialogueDefinition>($"{DataFolder}/Dialogues/Dialogue_{name}.asset");
            EditorUtility.CopySerialized(src, d);
            d.name = "Dialogue_" + name;
            var so = new SerializedObject(d);
            SerializedProperty lines = so.FindProperty("lines");
            for (int i = 0; i < lines.arraySize; i++)
            {
                SerializedProperty text = lines.GetArrayElementAtIndex(i).FindPropertyRelative("text");
                foreach ((string from, string to) in replace)
                    if (text.stringValue == from) text.stringValue = to;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            return d;
        }

        private static QuestDefinition FishQuest(string name, string title, int count, GameEvent completed, QuestDefinition next)
        {
            QuestDefinition q = CopyQuest($"{StoryData}/Quests/Quest_S3_Fish.asset", name, next);
            var so = new SerializedObject(q);
            so.FindProperty("title").stringValue = title;
            so.FindProperty("description").stringValue = "Catch fish and put them in the tackle box";
            so.FindProperty("objectives").GetArrayElementAtIndex(0).FindPropertyRelative("description").stringValue = "Catch fish and put them in the tackle box";
            so.FindProperty("completedEvent").objectReferenceValue = completed;
            so.FindProperty("objectives").GetArrayElementAtIndex(0).FindPropertyRelative("required").intValue = count;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(q);
            return q;
        }

        private const float FishScale = 1.5f; // the models are life-size; a bit bigger reads better on the hook

        /// <summary>Prefabs of the arctic char and the northern pike, hung by the mouth like the sea trout.</summary>
        private static Object[] FishVariants()
        {
            // The sea trout model was re-exported at scale 1 (was 2.5): put its mouth back at the pivot (the hook).
            const float mouthAbovePivot = 0.015f;
            string troutPath = $"{PrefabsFolder}/SeaTrout.prefab";
            GameObject troutContents = PrefabUtility.LoadPrefabContents(troutPath);
            Transform troutModel = troutContents.transform.GetChild(0);
            troutModel.localScale = Vector3.one * FishScale;
            Bounds tb = RendererBounds(troutContents);
            troutModel.localPosition += Vector3.up * (mouthAbovePivot - (tb.max.y - troutContents.transform.position.y));
            tb = RendererBounds(troutContents);
            Quaternion troutRotation = troutModel.localRotation;
            PrefabUtility.SaveAsPrefabAsset(troutContents, troutPath);
            PrefabUtility.UnloadPrefabContents(troutContents);

            var result = new List<Object>();
            foreach ((string name, string model) in new[] { ("ArcticChar", "arctic_char"), ("NorthernPike", "northern_pike") })
            {
                var root = new GameObject(name);
                var fish = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{FishFolder}/{model}.fbx"));
                fish.transform.SetParent(root.transform, false);
                fish.transform.localRotation = troutRotation;
                fish.transform.localScale = Vector3.one * FishScale;
                Bounds b = RendererBounds(fish);
                // The mouth (top) where the trout's is.
                fish.transform.localPosition = new Vector3(tb.center.x - b.center.x, tb.max.y - b.max.y, tb.center.z - b.center.z);
                foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                result.Add(PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/{name}.prefab"));
                Object.DestroyImmediate(root);
            }
            return result.ToArray();
        }

        // ================================================================== shared world helpers

        private static GameObject InstantiateLake()
        {
            var prefab = Load<GameObject>(LakeModel);
            var lake = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            lake.name = "lake";
            lake.transform.position = LakePosition;
            lake.isStatic = false;
            Transform terrain = lake.transform.Find("terrain");
            terrain.gameObject.AddComponent<MeshCollider>();
            foreach (string pier in new[] { "pier", "pier.001" })
            {
                Transform p = lake.transform.Find(pier);
                if (p == null) continue;
                p.gameObject.AddComponent<MeshCollider>();
                p.gameObject.AddComponent<FootstepSurface>();
            }
            Physics.SyncTransforms();
            return lake;
        }

        /// <summary>The far end of the pier deck (world, at deck height) and the deck height.</summary>
        private static Vector3 FindPierEnd(out float deckY)
        {
            Physics.SyncTransforms();
            Vector3 last = PierShoreEnd;
            deckY = 2.5f;
            for (float t = -4f; t < 30f; t += 0.2f)
            {
                Vector3 p = PierShoreEnd + PierDirection * t;
                bool hitPier = false;
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 50f, p.z), Vector3.down, 100f))
                {
                    if (!h.collider.name.StartsWith("pier") || h.point.y < 1.5f) continue;
                    hitPier = true;
                    deckY = h.point.y;
                    break;
                }
                // The pier is two sections with a small gap between them: take the last deck hit.
                if (hitPier) last = new Vector3(p.x, deckY, p.z);
            }
            return last;
        }

        private static void Footsteps(GameObject player)
        {
            Set(player.AddComponent<PlayerFootsteps>(), ("grass", Clip("footstepsGrass")), ("wood", Clip("footstepWood")));
        }

        // ================================================================== audio helpers

        private static AudioClip Clip(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SoundsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileName(path);
                if (file.StartsWith(name) || (name.Length > 6 && file.Contains(name)))
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            Debug.LogWarning("Assemble Game Scenes: no sound '" + name + "' in " + SoundsFolder);
            return null;
        }

        /// <summary>dialogueSound2 is the adults' voice; if it isn't in the project, dialogueSound3 stands in.</summary>
        private static AudioClip AdultVoice()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SoundsFolder }))
                if (Path.GetFileName(AssetDatabase.GUIDToAssetPath(guid)).StartsWith("dialogueSound2"))
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            return Clip("dialogueSound3");
        }

        private static DialogueVoice.Voice Voice(string speaker, AudioClip clip, float pitch, Transform source, float volume) =>
            new() { speaker = speaker, clip = clip, pitch = pitch, source = source, volume = volume };

        private static void Voices(GameObject dialogueSystem, AudioClip defaultClip, params DialogueVoice.Voice[] voices)
        {
            var dv = dialogueSystem.GetComponent<DialogueVoice>();
            if (dv == null) dv = dialogueSystem.AddComponent<DialogueVoice>();
            var so = new SerializedObject(dv);
            so.FindProperty("defaultClip").objectReferenceValue = defaultClip;
            SerializedProperty list = so.FindProperty("voices");
            list.arraySize = voices.Length;
            for (int i = 0; i < voices.Length; i++)
            {
                SerializedProperty p = list.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("speaker").stringValue = voices[i].speaker;
                p.FindPropertyRelative("clip").objectReferenceValue = voices[i].clip;
                p.FindPropertyRelative("pitch").floatValue = voices[i].pitch;
                p.FindPropertyRelative("source").objectReferenceValue = voices[i].source;
                p.FindPropertyRelative("volume").floatValue = voices[i].volume;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static EventSound Sound(Transform parent, string name, Vector3 position, AudioClip clip, float volume,
            bool loop = false, bool onStart = false, bool positional = true, float min = 2f, float max = 40f, float fadeIn = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            EventSound s = go.AddComponent<EventSound>();
            Set(s, ("clip", clip), ("volume", volume), ("loop", loop), ("playOnStart", onStart), ("positional", positional),
                ("minDistance", min), ("maxDistance", max), ("fadeIn", fadeIn));
            return s;
        }

        // ================================================================== asset helpers

        private static GameEvent StoryEvent(string name) => Load<GameEvent>($"{StoryData}/Events/{name}.asset");

        private static GameEvent Ev(string name, string description)
        {
            GameEvent e = LoadOrCreate<GameEvent>($"{DataFolder}/Events/{name}.asset");
            Set(e, ("description", description));
            return e;
        }

        private static DialogueDefinition Dlg(string name, string speaker, string text)
        {
            DialogueDefinition d = LoadOrCreate<DialogueDefinition>($"{DataFolder}/Dialogues/Dialogue_{name}.asset");
            var so = new SerializedObject(d);
            so.FindProperty("charactersPerSecond").floatValue = 26f;
            so.FindProperty("blockPlayerInput").boolValue = false;
            SerializedProperty arr = so.FindProperty("lines");
            arr.arraySize = 1;
            SerializedProperty p = arr.GetArrayElementAtIndex(0);
            p.FindPropertyRelative("speaker").stringValue = speaker;
            p.FindPropertyRelative("text").stringValue = text;
            p.FindPropertyRelative("charactersPerSecond").floatValue = 0f;
            p.FindPropertyRelative("holdTime").floatValue = -1f;
            p.FindPropertyRelative("cameraId").stringValue = "";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DialogueDefinition DlgLines(string name, params (string speaker, string text)[] lines)
        {
            DialogueDefinition d = Dlg(name, lines[0].speaker, lines[0].text);
            var so = new SerializedObject(d);
            SerializedProperty arr = so.FindProperty("lines");
            arr.arraySize = lines.Length;
            for (int i = 1; i < lines.Length; i++)
            {
                SerializedProperty p = arr.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                p.FindPropertyRelative("text").stringValue = lines[i].text;
                p.FindPropertyRelative("charactersPerSecond").floatValue = 0f;
                p.FindPropertyRelative("holdTime").floatValue = -1f;
                p.FindPropertyRelative("cameraId").stringValue = "";
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            return d;
        }

        private static QuestDefinition Quest(string name, string title, string objective, GameEvent progress, int required,
            string hint, GameEvent started, float completeDelay, GameEvent completed, QuestDefinition next)
        {
            QuestDefinition q = LoadOrCreate<QuestDefinition>($"{DataFolder}/Quests/Quest_{name}.asset");
            var so = new SerializedObject(q);
            so.FindProperty("id").stringValue = "Game_" + name;
            so.FindProperty("title").stringValue = title;
            so.FindProperty("description").stringValue = objective;
            SerializedProperty list = so.FindProperty("objectives");
            list.arraySize = 1;
            SerializedProperty o = list.GetArrayElementAtIndex(0);
            o.FindPropertyRelative("description").stringValue = objective;
            o.FindPropertyRelative("progressEvent").objectReferenceValue = progress;
            o.FindPropertyRelative("required").intValue = required;
            o.FindPropertyRelative("alwaysShowProgress").boolValue = false;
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

        private static QuestDefinition CopyQuest(string sourcePath, string name, QuestDefinition next)
        {
            var source = Load<QuestDefinition>(sourcePath);
            QuestDefinition q = LoadOrCreate<QuestDefinition>($"{DataFolder}/Quests/Quest_{name}.asset");
            EditorUtility.CopySerialized(source, q);
            q.name = "Quest_" + name;
            var so = new SerializedObject(q);
            so.FindProperty("id").stringValue = "Game_" + name;
            so.FindProperty("nextQuest").objectReferenceValue = next;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(q);
            return q;
        }

        private static Material StoryMat(string name) => Load<Material>($"{StoryMaterials}/M_{name}.mat");

        private static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("Assemble Game Scenes: missing " + path);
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

        // ================================================================== scene helpers

        private static Scene CopyScene(string source, string name)
        {
            string path = $"{GameFolder}/{name}.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) AssetDatabase.DeleteAsset(path);
            if (!AssetDatabase.CopyAsset(source, path)) throw new System.Exception("Could not copy " + source + " to " + path);
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        private static GameObject Root(Scene scene, string name, bool optional = false)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == name) return r;
            if (!optional) Debug.LogError("Assemble Game Scenes: no root object '" + name + "' in " + scene.name);
            return null;
        }

        private static void DestroyRoot(Scene scene, string name)
        {
            GameObject go = Root(scene, name, optional: true);
            if (go != null) Object.DestroyImmediate(go);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void Interact(GameObject go, string prompt, bool startActive, GameEvent activate, GameEvent use, bool hideOnUse, AudioClip sound)
        {
            Set(go.AddComponent<Interactable>(), ("prompt", prompt), ("startActive", startActive), ("activateEvent", activate),
                ("useEvent", use), ("singleUse", true), ("hideOnUse", hideOnUse), ("useSound", sound));
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale,
            Material mat, Vector3 euler = default, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = localScale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Font GameFont() => Load<Font>(FontPath);

        private static void Save(Scene scene)
        {
            // All the game's text in Geist Pixel.
            Font font = GameFont();
            foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Text t in r.GetComponentsInChildren<Text>(true))
            {
                t.font = font;
                EditorUtility.SetDirty(t);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void SetBuildScenes()
        {
            // The main menu stays first (the built game starts there), then the game scenes, the rest off.
            var list = new List<EditorBuildSettingsScene> { new(MenuSetupTool.MainMenuScenePath, true) };
            foreach (string n in new[] { Scene1, Scene2, Scene3, Scene4 })
                list.Add(new EditorBuildSettingsScene($"{GameFolder}/{n}.unity", true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (!s.path.StartsWith(GameFolder + "/") && s.path != MenuSetupTool.MainMenuScenePath)
                    list.Add(new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = list.ToArray();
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
                    Debug.LogError($"Assemble Game Scenes: no field '{name}' on {target.GetType().Name}", target);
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
                    case Color c: p.colorValue = c; break;
                    default: Debug.LogError($"Assemble Game Scenes: unsupported value type for '{name}'"); break;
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
