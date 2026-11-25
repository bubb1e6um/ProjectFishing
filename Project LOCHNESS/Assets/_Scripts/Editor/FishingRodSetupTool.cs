using Lochness.Fishing;
using Lochness.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup Fishing Rod: assembles the first-person rod rig in the player's hands
    /// from the FishingRod / FishingHook objects in the scene, and saves it as a prefab.
    /// </summary>
    public static class FishingRodSetupTool
    {
        private const string RigName = "FishingRodRig";
        private const string RodMeshName = "FishingRod";
        private const string HookName = "FishingHook";
        private const string ReelName = "FishingLineTape";
        private const string HookLayer = "Hook";
        private const float HookMass = 0.05f; // kg; a hook with a bit of weight on it
        private const string PrefabPath = "Assets/_Prefabs/FishingRodRig.prefab";
        private const string LineMaterialPath = "Assets/_Assets/Materials/FishingLineMat.mat";

        // Rig placement relative to the camera target (the "hands").
        private static readonly Vector3 RigLocalPosition = new(0.22f, -0.3f, 0.3f);
        // Distance from the butt of the rod to where the hand grips it.
        private const float GripFromButt = 0.3f;
        private const float LineWidth = 0.006f;

        [MenuItem("Tools/Lochness/Setup Fishing Rod")]
        public static void SetupFishingRod()
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerLook look = player != null ? player.GetComponent<PlayerLook>() : null;
            if (look == null || look.CameraTarget == null)
            {
                Debug.LogError("Setup Fishing Rod: Player with PlayerLook/CameraTarget not found. Run Setup Player first.");
                return;
            }

            Undo.SetCurrentGroupName("Setup Fishing Rod");
            int undoGroup = Undo.GetCurrentGroup();

            Transform cameraTarget = look.CameraTarget;
            Transform rig = cameraTarget.Find(RigName);
            if (rig == null) rig = BuildRig(cameraTarget);
            if (rig == null) return;

            Wire(rig);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(player.scene);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath)!);
            if (!PrefabUtility.IsPartOfPrefabInstance(rig.gameObject))
                PrefabUtility.SaveAsPrefabAssetAndConnect(rig.gameObject, PrefabPath, InteractionMode.UserAction);
            else
                PrefabUtility.ApplyPrefabInstance(rig.gameObject, InteractionMode.UserAction);

            Selection.activeTransform = rig;
            Debug.Log($"Setup Fishing Rod: done, prefab at {PrefabPath}. Save the scene (Ctrl+S).", rig);
        }

        private static Transform BuildRig(Transform cameraTarget)
        {
            GameObject rodFound = GameObject.Find(RodMeshName);
            // The model has several meshes (blank + reel); the blank is the longest one.
            MeshFilter rodFilter = null;
            if (rodFound != null)
                foreach (MeshFilter mf in rodFound.transform.root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null &&
                        (rodFilter == null || mf.sharedMesh.bounds.size.magnitude > rodFilter.sharedMesh.bounds.size.magnitude))
                        rodFilter = mf;
            GameObject rodMesh = rodFilter != null ? rodFilter.gameObject : null;
            GameObject hook = GameObject.Find(HookName);
            if (rodMesh == null || hook == null)
            {
                Debug.LogError($"Setup Fishing Rod: '{RodMeshName}' and '{HookName}' must exist in the scene.");
                return null;
            }

            var rigGo = new GameObject(RigName);
            Undo.RegisterCreatedObjectUndo(rigGo, "Create rig");
            Transform rig = rigGo.transform;
            rig.SetParent(cameraTarget, false);
            rig.localPosition = RigLocalPosition;
            rigGo.layer = cameraTarget.gameObject.layer;

            var pivot = new GameObject("RodPivot").transform;
            Undo.RegisterCreatedObjectUndo(pivot.gameObject, "Create RodPivot");
            pivot.SetParent(rig, false);

            // Move the whole rod model (top-most ancestor of the mesh) under the pivot, pointing +Z.
            Transform rodRoot = rodMesh.transform.root;
            Undo.SetTransformParent(rodRoot, pivot, "Parent rod");
            rodRoot.localPosition = Vector3.zero;
            rodRoot.localRotation = Quaternion.Euler(0f, 180f, 0f); // model points along -Z

            // Find butt and tip from the mesh, in pivot space.
            Mesh mesh = rodMesh.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] verts = mesh.vertices;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector3 v in verts) { minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); }
            Vector3 tipLocal = AverageWhere(verts, v => v.z <= minZ + 0.02f);
            Vector3 buttLocal = AverageWhere(verts, v => v.z >= maxZ - 0.02f);

            Transform meshT = rodMesh.transform;
            Vector3 buttP = pivot.InverseTransformPoint(meshT.TransformPoint(buttLocal));
            Vector3 tipP = pivot.InverseTransformPoint(meshT.TransformPoint(tipLocal));
            // The hand holds the rod at the reel; without a reel, a fixed distance from the butt.
            Transform reel = FindDeep(rodRoot, ReelName);
            Vector3 grip = reel != null
                ? pivot.InverseTransformPoint(reel.position)
                : buttP + (tipP - buttP).normalized * GripFromButt;
            rodRoot.localPosition -= grip; // grip sits on the pivot

            var tip = new GameObject("RodTip").transform;
            Undo.RegisterCreatedObjectUndo(tip.gameObject, "Create RodTip");
            tip.SetParent(meshT, false);
            tip.localPosition = tipLocal;

            var lineGo = new GameObject("FishingLine");
            Undo.RegisterCreatedObjectUndo(lineGo, "Create line");
            lineGo.transform.SetParent(rig, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.widthMultiplier = LineWidth;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.useWorldSpace = true;
            lr.sharedMaterial = GetOrCreateLineMaterial();
            lineGo.AddComponent<FishingLine>();

            Undo.SetTransformParent(hook.transform, rig, "Parent hook");
            hook.transform.localPosition = new Vector3(0f, -1f, 2f);
            hook.transform.localRotation = Quaternion.identity;

            var controller = Undo.AddComponent<FishingRodController>(rigGo);
            SetRef(controller, "rodPivot", pivot);
            SetRef(controller, "rodTip", tip);
            SetRef(controller, "line", lineGo.GetComponent<FishingLine>());
            return rig; // the hook reference is set up in Wire()
        }

        /// <summary>Settings that are safe to re-apply on an existing rig.</summary>
        private static void Wire(Transform rig)
        {
            var controller = rig.GetComponent<FishingRodController>();
            if (controller == null) return;

            Transform hookT = rig.Find(HookName);
            if (hookT == null)
            {
                Debug.LogError($"Setup Fishing Rod: '{HookName}' not found under the rig.");
                return;
            }
            SetRef(controller, "hook", ConfigureHookPhysics(hookT.gameObject));

            // The rod is a viewmodel: no shadows from it onto the boat/face.
            foreach (Renderer r in rig.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Renderer settings");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Rigidbody + collider + joint + FishingHook on its own layer that only hits ground and boat.</summary>
        private static FishingHook ConfigureHookPhysics(GameObject hookGo)
        {
            int hookLayer = BoatSetupTool.EnsureLayer(HookLayer, 9);
            int player = LayerMask.NameToLayer(BoatSetupTool.PlayerLayer);
            int boat = LayerMask.NameToLayer(BoatSetupTool.BoatLayer);
            for (int i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(hookLayer, i, !(i == 0 || i == boat)); // Default + Boat only
            if (player >= 0) Physics.IgnoreLayerCollision(hookLayer, player, true);
            BoatSetupTool.SaveProjectPhysicsSettings();

            foreach (Transform t in hookGo.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(t.gameObject, "Hook layer");
                t.gameObject.layer = hookLayer;
            }

            var rb = hookGo.GetComponent<Rigidbody>();
            if (rb == null) rb = Undo.AddComponent<Rigidbody>(hookGo);
            Undo.RecordObject(rb, "Hook rigidbody");
            rb.mass = HookMass;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            if (hookGo.GetComponent<Collider>() == null)
            {
                // Box around the mesh, in the hook's local space. Its centre (= centre of mass) sits
                // below and in front of the eye, so the hook hangs at a natural angle.
                var box = Undo.AddComponent<BoxCollider>(hookGo);
                Bounds b = LocalMeshBounds(hookGo.transform);
                box.center = b.center;
                box.size = b.size;
            }

            if (hookGo.GetComponent<ConfigurableJoint>() == null) Undo.AddComponent<ConfigurableJoint>(hookGo);

            var hook = hookGo.GetComponent<FishingHook>();
            if (hook == null) hook = Undo.AddComponent<FishingHook>(hookGo);
            var so = new SerializedObject(hook);
            so.FindProperty("waterMask").intValue = LayerMask.GetMask(BoatSetupTool.WaterLayer);
            so.FindProperty("groundMask").intValue = LayerMask.GetMask("Default");
            so.ApplyModifiedProperties();
            return hook;
        }

        private static Bounds LocalMeshBounds(Transform root)
        {
            bool any = false;
            var result = new Bounds();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            return any ? result : new Bounds(Vector3.zero, Vector3.one * 0.05f);
        }

        private static Material GetOrCreateLineMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            mat = new Material(shader) { name = "FishingLineMat" };
            mat.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.8f, 1f));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LineMaterialPath)!);
            AssetDatabase.CreateAsset(mat, LineMaterialPath);
            return mat;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static Vector3 AverageWhere(Vector3[] verts, System.Func<Vector3, bool> pred)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Vector3 v in verts)
                if (pred(v)) { sum += v; n++; }
            return n > 0 ? sum / n : Vector3.zero;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
