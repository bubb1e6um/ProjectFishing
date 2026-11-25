using Lochness.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Player: builds (or repairs) the Player rig in the active scene.
    /// Safe to run several times — existing objects are reused, missing pieces are added.
    /// </summary>
    public static class PlayerSetupTool
    {
        private const string PlayerName = "Player";
        private const string CameraTargetName = "CameraTarget";
        private const string VirtualCameraName = "PlayerCamera";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        private const float ControllerHeight = 1.8f;
        private const float ControllerRadius = 0.3f;
        private const float EyeHeight = 1.6f;

        [MenuItem("Tools/Lochness/Setup Player")]
        public static void SetupPlayer()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "FishingTest" &&
                !EditorUtility.DisplayDialog("Setup Player",
                    $"Active scene is '{scene.name}', not 'FishingTest'. Continue anyway?", "Continue", "Cancel"))
                return;

            Undo.SetCurrentGroupName("Setup Player");
            int undoGroup = Undo.GetCurrentGroup();

            // --- Player root -------------------------------------------------
            GameObject player = GameObject.Find(PlayerName);
            if (player == null)
            {
                player = new GameObject(PlayerName);
                Undo.RegisterCreatedObjectUndo(player, "Create Player");
                player.transform.position = Vector3.zero;
            }
            player.tag = "Player";
            int playerLayer = LayerMask.NameToLayer(BoatSetupTool.PlayerLayer);
            if (playerLayer >= 0) player.layer = playerLayer;

            var controller = GetOrAdd<CharacterController>(player);
            Undo.RecordObject(controller, "Configure CharacterController");
            controller.height = ControllerHeight;
            controller.radius = ControllerRadius;
            controller.center = new Vector3(0f, ControllerHeight * 0.5f, 0f);
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.03f;
            controller.minMoveDistance = 0f;

            var inputReader = GetOrAdd<PlayerInputReader>(player);
            GetOrAdd<PlayerMovement>(player);
            var look = GetOrAdd<PlayerLook>(player);
            GetOrAdd<PlayerSeatController>(player);

            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (actions == null)
                Debug.LogWarning($"Setup Player: input actions not found at {InputActionsPath}. Assign them on PlayerInputReader manually.");
            SetReference(inputReader, "actions", actions);

            // --- Camera target (eye pivot) -----------------------------------
            Transform cameraTarget = player.transform.Find(CameraTargetName);
            if (cameraTarget == null)
            {
                var go = new GameObject(CameraTargetName);
                Undo.RegisterCreatedObjectUndo(go, "Create CameraTarget");
                cameraTarget = go.transform;
                cameraTarget.SetParent(player.transform, false);
            }
            Undo.RecordObject(cameraTarget, "Position CameraTarget");
            cameraTarget.localPosition = new Vector3(0f, EyeHeight, 0f);
            cameraTarget.localRotation = Quaternion.identity;
            SetReference(look, "cameraTarget", cameraTarget);

            // --- Main Camera + Brain -----------------------------------------
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            GetOrAdd<CinemachineBrain>(mainCamera.gameObject);

            // --- Cinemachine camera ------------------------------------------
            GameObject vcamGo = GameObject.Find(VirtualCameraName);
            if (vcamGo == null)
            {
                vcamGo = new GameObject(VirtualCameraName);
                Undo.RegisterCreatedObjectUndo(vcamGo, "Create PlayerCamera");
            }
            Undo.RecordObject(vcamGo.transform, "Position PlayerCamera");
            vcamGo.transform.SetPositionAndRotation(cameraTarget.position, cameraTarget.rotation);

            var vcam = GetOrAdd<CinemachineCamera>(vcamGo);
            Undo.RecordObject(vcam, "Configure CinemachineCamera");
            vcam.Target.TrackingTarget = cameraTarget;
            vcam.Priority.Value = 10;
            var lens = vcam.Lens;
            lens.FieldOfView = 70f;
            lens.NearClipPlane = 0.05f;
            vcam.Lens = lens;

            // Body: sit exactly on the target (first person).
            var follow = GetOrAdd<CinemachineThirdPersonFollow>(vcamGo);
            Undo.RecordObject(follow, "Configure ThirdPersonFollow");
            follow.CameraDistance = 0f;
            follow.ShoulderOffset = Vector3.zero;
            follow.VerticalArmLength = 0f;
            follow.Damping = Vector3.zero;

            // Aim: copy the target's rotation (yaw from body, pitch from CameraTarget).
            var rotate = GetOrAdd<CinemachineRotateWithFollowTarget>(vcamGo);
            Undo.RecordObject(rotate, "Configure RotateWithFollowTarget");
            rotate.Damping = 0f;

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = player;
            Debug.Log("Setup Player: done. Save the scene (Ctrl+S) to keep the changes.", player);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"Setup Player: field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
