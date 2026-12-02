using Lochness.Fishing;
using Lochness.Player;
using Lochness.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Unity.Cinemachine;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup View Model: moves the held rod and revolver models to the ViewModel layer and
    /// renders that layer with an overlay camera stacked on the main camera, so they draw on top of the boat
    /// instead of clipping into it when looking down. The line, the hook and a fish on it switch to the layer while
    /// the hook is out of the water near the player (<see cref="ViewModelHookLayer"/>).
    /// Run after Setup Fishing Rod / Setup Revolver Encounter. Safe to re-run.
    /// </summary>
    public static class ViewModelSetupTool
    {
        public const string ViewModelLayer = "ViewModel";
        private const string CameraName = "ViewModelCamera";

        [MenuItem("Tools/Lochness/Setup View Model")]
        public static void SetupViewModel()
        {
            Camera main = Camera.main;
            if (main == null)
            {
                Debug.LogError("Setup View Model: no camera tagged MainCamera in the active scene.");
                return;
            }
            int layer = BoatSetupTool.EnsureLayer(ViewModelLayer, 10);
            int bit = 1 << layer;

            // Held models.
            int moved = 0;
            var rod = Object.FindFirstObjectByType<FishingRodController>(FindObjectsInactive.Include);
            if (rod != null)
            {
                Transform pivot = rod.transform.Find("RodPivot");
                if (pivot != null) { SetLayerRecursive(pivot.gameObject, layer); moved++; }
                else Debug.LogWarning("Setup View Model: 'RodPivot' not found under the rod rig.", rod);
                if (rod.GetComponent<ViewModelHookLayer>() == null) Undo.AddComponent<ViewModelHookLayer>(rod.gameObject);
                var hookSo = new SerializedObject(rod.GetComponent<ViewModelHookLayer>());
                hookSo.FindProperty("rod").objectReferenceValue = rod;
                hookSo.ApplyModifiedProperties();
            }
            var revolver = Object.FindFirstObjectByType<RevolverController>(FindObjectsInactive.Include);
            if (revolver != null) { SetLayerRecursive(revolver.gameObject, layer); moved++; }

            // Base camera skips the layer.
            Undo.RecordObject(main, "Setup View Model");
            main.cullingMask &= ~bit;
            var mainData = main.GetUniversalAdditionalCameraData();

            // Overlay camera.
            Transform camT = main.transform.Find(CameraName);
            if (camT == null)
            {
                var go = new GameObject(CameraName, typeof(Camera));
                Undo.RegisterCreatedObjectUndo(go, "Create View Model Camera");
                camT = go.transform;
                camT.SetParent(main.transform, false);
            }
            camT.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            camT.gameObject.layer = main.gameObject.layer;

            var cam = camT.GetComponent<Camera>();
            Undo.RecordObject(cam, "Setup View Model");
            cam.cullingMask = bit;
            cam.fieldOfView = main.fieldOfView;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            cam.depth = main.depth + 1;

            var data = cam.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "Setup View Model");
            data.renderType = CameraRenderType.Overlay;
            data.renderShadows = false;
            data.renderPostProcessing = false;
            EditorUtility.SetDirty(data);

            Undo.RecordObject(mainData, "Setup View Model");
            if (!mainData.cameraStack.Contains(cam)) mainData.cameraStack.Add(cam);
            EditorUtility.SetDirty(mainData);

            if (camT.GetComponent<ViewModelCamera>() == null) Undo.AddComponent<ViewModelCamera>(camT.gameObject);
            var so = new SerializedObject(camT.GetComponent<ViewModelCamera>());
            so.FindProperty("baseCamera").objectReferenceValue = main;
            CinemachineCamera playerCam = FindPlayerCamera();
            if (playerCam != null) so.FindProperty("playerCamera").objectReferenceValue = playerCam;
            else Debug.LogWarning("Setup View Model: no CinemachineCamera following CameraTarget; the overlay stays on for every camera.");
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"Setup View Model: layer '{ViewModelLayer}' ({layer}), {moved} held model(s), overlay camera ready. Save the scene.");
        }

        private static CinemachineCamera FindPlayerCamera()
        {
            foreach (var c in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.Follow != null && c.Follow.name == "CameraTarget" && c.GetComponent<Lochness.Dialogue.DialogueCamera>() == null)
                    return c;
            return null;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            Undo.RecordObject(go, "Set layer");
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
