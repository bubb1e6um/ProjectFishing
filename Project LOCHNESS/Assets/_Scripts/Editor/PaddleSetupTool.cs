using Lochness.Boat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Paddles: puts the paddle model under RowBoat/OarlockL|R/OarPivot, oriented by the
    /// <see cref="BoatOarVisual"/> convention (shaft along the outboard axis, blade outboard and upright), and
    /// tunes the oar angles to the model's length. Run Setup RowBoat first. Safe to re-run.
    ///
    /// paddle.fbx: shaft along the mesh's Y, handle end at y = +0.96, blade tip at y = −0.78, blade width along Z.
    /// The oarlock pin sits <see cref="InboardLength"/> m from the handle end.
    /// </summary>
    public static class PaddleSetupTool
    {
        private const string PaddlePath = "Assets/_Assets/3D Models/Fishing/Paddle/paddle.fbx";
        private const string BoatName = "RowBoat";
        private const string PaddleName = "Paddle";
        private const float HandleEndY = 0.96f;
        private const float InboardLength = 0.5f;

        [MenuItem("Tools/Lochness/Setup Paddles")]
        public static void SetupPaddles()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PaddlePath);
            if (model == null)
            {
                Debug.LogError($"Setup Paddles: '{PaddlePath}' not found.");
                return;
            }
            GameObject boat = GameObject.Find(BoatName);
            if (boat == null)
            {
                Debug.LogError($"Setup Paddles: '{BoatName}' not found in the active scene.");
                return;
            }

            int count = 0;
            foreach (BoatOarVisual visual in boat.GetComponentsInChildren<BoatOarVisual>(true))
            {
                var so = new SerializedObject(visual);
                var pivot = so.FindProperty("oarPivot").objectReferenceValue as Transform;
                if (pivot == null)
                {
                    Debug.LogWarning($"Setup Paddles: '{visual.name}' has no oar pivot, skipped.", visual);
                    continue;
                }
                bool left = visual.GetComponent<BoatOar>().Side == OarSide.Left;

                Transform paddle = pivot.Find(PaddleName);
                if (paddle == null)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model, pivot);
                    go.name = PaddleName;
                    Undo.RegisterCreatedObjectUndo(go, "Create Paddle");
                    paddle = go.transform;
                }
                paddle.gameObject.layer = pivot.gameObject.layer;
                foreach (Transform t in paddle.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = pivot.gameObject.layer;

                // Mesh −Y (blade) → outboard (+X left / −X right); mesh Z (blade width) → up.
                Vector3 outboard = left ? Vector3.right : Vector3.left;
                Quaternion rot = Quaternion.LookRotation(Vector3.up, -outboard);
                float pinY = HandleEndY - InboardLength;
                Undo.RecordObject(paddle, "Place Paddle");
                paddle.SetLocalPositionAndRotation(-(rot * new Vector3(0f, pinY, 0f)), rot);
                paddle.localScale = Vector3.one;

                // Angles for a 1.24 m outboard part with the pin 0.62 m above the water.
                SetIfDefault(so, "inWaterDip", 28f, 38f);
                SetIfDefault(so, "outboardLength", 1.6f, 0.78f + pinY);
                SetIfDefault(so, "inboardLength", 0.55f, InboardLength);
                so.ApplyModifiedProperties();
                count++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"Setup Paddles: {count} paddle(s). Save the scene.");
        }

        private static void SetIfDefault(SerializedObject so, string name, float oldDefault, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null && Mathf.Approximately(p.floatValue, oldDefault)) p.floatValue = value;
        }
    }
}
