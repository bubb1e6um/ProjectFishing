using Lochness.Boat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lochness.EditorTools
{
    /// <summary>
    /// Tools > Lochness > Setup RowBoat: creates invisible player-only walls around the boat deck,
    /// the central seat, and the physics layers they rely on. Safe to re-run: walls are rebuilt.
    /// </summary>
    public static class BoatSetupTool
    {
        public const string PlayerLayer = "Player";
        public const string PlayerBlockerLayer = "PlayerBlocker";
        public const string BoatLayer = "Boat";
        public const string WaterLayer = "Water";

        private const string BoatName = "RowBoat";
        private const string WaterName = "WaterPlane";
        private const string BoundsName = "PlayerBounds";
        private const string SeatName = "CenterSeat";

        // Inner outline of the walkable deck in RowBoat local space (x = half width, z along the hull).
        // Bow is at -Z. Measured from rowboat.fbx; tweak the generated boxes in the scene if needed.
        private static readonly Vector2[] RightSideOutline =
        {
            new(0.12f, -1.50f),
            new(0.42f, -1.20f),
            new(0.60f, -0.50f),
            new(0.60f, 0.30f),
            new(0.45f, 1.10f),
            new(0.12f, 1.42f),
        };

        private const float WallThickness = 0.1f;
        private const float WallBottom = -0.1f; // below the deck so the capsule can't slip under
        private const float WallTop = 2.0f;

        private static readonly Vector3 SeatLocalPosition = new(0f, 0.21f, -0.1f); // middle bench surface
        private static readonly Quaternion SeatLocalRotation = Quaternion.Euler(0f, 180f, 0f); // face the bow (-Z)

        [MenuItem("Tools/Lochness/Setup RowBoat")]
        public static void SetupRowBoat()
        {
            GameObject boat = GameObject.Find(BoatName);
            if (boat == null)
            {
                Debug.LogError($"Setup RowBoat: '{BoatName}' not found in the active scene.");
                return;
            }

            int player = EnsureLayer(PlayerLayer, 6);
            int blocker = EnsureLayer(PlayerBlockerLayer, 7);
            int boatLayer = EnsureLayer(BoatLayer, 8);
            int water = LayerMask.NameToLayer(WaterLayer);
            ConfigureCollisionMatrix(player, blocker);

            Undo.SetCurrentGroupName("Setup RowBoat");
            int undoGroup = Undo.GetCurrentGroup();

            SetLayerRecursive(boat, boatLayer);

            GameObject waterGo = GameObject.Find(WaterName);
            if (waterGo != null && water >= 0)
            {
                Undo.RecordObject(waterGo, "Set Water layer");
                waterGo.layer = water;
            }

            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                Undo.RecordObject(playerGo, "Set Player layer");
                playerGo.layer = player; // children (CameraTarget) have no colliders
            }

            BuildWalls(boat.transform, blocker);
            BuildSeat(boat.transform, boatLayer);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(boat.scene);
            Debug.Log("Setup RowBoat: done. Save the scene (Ctrl+S) to keep the changes.", boat);
        }

        private static void BuildWalls(Transform boat, int layer)
        {
            Transform old = boat.Find(BoundsName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            var root = new GameObject(BoundsName) { layer = layer };
            Undo.RegisterCreatedObjectUndo(root, "Create PlayerBounds");
            root.transform.SetParent(boat, false);

            // Closed polygon: right side bow->stern, then the mirrored left side stern->bow.
            int n = RightSideOutline.Length;
            var poly = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                poly[i] = RightSideOutline[i];
                poly[n * 2 - 1 - i] = new Vector2(-RightSideOutline[i].x, RightSideOutline[i].y);
            }

            Vector2 centroid = Vector2.zero;
            foreach (Vector2 p in poly) centroid += p;
            centroid /= poly.Length;

            float height = WallTop - WallBottom;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Length];
                Vector2 dir = (b - a).normalized;
                Vector2 normal = new(dir.y, -dir.x);
                Vector2 mid = (a + b) * 0.5f;
                if (Vector2.Dot(normal, mid - centroid) < 0f) normal = -normal;

                Vector2 c = mid + normal * (WallThickness * 0.5f);
                var wall = new GameObject($"Wall_{i:00}") { layer = layer };
                wall.transform.SetParent(root.transform, false);
                wall.transform.localPosition = new Vector3(c.x, WallBottom + height * 0.5f, c.y);
                wall.transform.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);

                var box = wall.AddComponent<BoxCollider>();
                box.size = new Vector3(WallThickness, height, Vector2.Distance(a, b) + WallThickness);
            }
        }

        private static void BuildSeat(Transform boat, int layer)
        {
            Transform seatT = boat.Find(SeatName);
            if (seatT == null)
            {
                var go = new GameObject(SeatName);
                Undo.RegisterCreatedObjectUndo(go, "Create Seat");
                seatT = go.transform;
                seatT.SetParent(boat, false);
            }
            Undo.RecordObject(seatT, "Position Seat");
            seatT.gameObject.layer = layer;
            seatT.localPosition = SeatLocalPosition;
            seatT.localRotation = SeatLocalRotation;
            if (seatT.GetComponent<BoatSeat>() == null) Undo.AddComponent<BoatSeat>(seatT.gameObject);
        }

        /// <summary>PlayerBlocker collides with the Player layer only.</summary>
        private static void ConfigureCollisionMatrix(int player, int blocker)
        {
            for (int i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(blocker, i, i != player);

            SaveProjectPhysicsSettings();
        }

        /// <summary>Persist the layer collision matrix to ProjectSettings/DynamicsManager.asset.</summary>
        public static void SaveProjectPhysicsSettings()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset");
            if (assets.Length > 0)
            {
                EditorUtility.SetDirty(assets[0]);
                AssetDatabase.SaveAssets();
            }
        }

        public static int EnsureLayer(string name, int preferredIndex)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");

            int index = -1;
            if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(preferredIndex).stringValue))
                index = preferredIndex;
            else
                for (int i = 8; i < 32 && index < 0; i++)
                    if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                        index = i;

            if (index < 0)
            {
                Debug.LogError($"Setup RowBoat: no free layer slot for '{name}'.");
                return 0;
            }

            layers.GetArrayElementAtIndex(index).stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return index;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            Undo.RecordObject(go, "Set layer");
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
