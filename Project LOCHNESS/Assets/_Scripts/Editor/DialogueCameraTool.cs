using Lochness.Dialogue;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Create Dialogue Camera: a CinemachineCamera + <see cref="DialogueCamera"/> under
    /// "DialogueCameras", placed at the Scene view's current view. Frame the shot in the Scene view, run it,
    /// rename the object (the name is the id) and type that id into a dialogue line's Camera Id.
    /// </summary>
    public static class DialogueCameraTool
    {
        private const string RootName = "DialogueCameras";

        [MenuItem("Tools/Lochness/Create Dialogue Camera")]
        public static void CreateDialogueCamera()
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Create Dialogue Cameras root");
            }

            var go = new GameObject(GameObjectUtility.GetUniqueNameForSibling(root.transform, "DialogueCam"));
            Undo.RegisterCreatedObjectUndo(go, "Create Dialogue Camera");
            go.transform.SetParent(root.transform, false);

            SceneView view = SceneView.lastActiveSceneView;
            if (view != null && view.camera != null)
                go.transform.SetPositionAndRotation(view.camera.transform.position, view.camera.transform.rotation);

            var vcam = go.AddComponent<CinemachineCamera>();
            Camera main = Camera.main;
            if (main != null) vcam.Lens = LensSettings.FromCamera(main);
            go.AddComponent<DialogueCamera>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log($"Create Dialogue Camera: '{go.name}' — use this name as a dialogue line's Camera Id. Save the scene.", go);
        }
    }
}
