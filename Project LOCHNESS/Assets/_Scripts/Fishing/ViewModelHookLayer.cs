using System.Collections.Generic;
using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// Draws the fishing line, the hook and the fish on it on the ViewModel layer (on top of the world, like the rod)
    /// while the hook is out of the water and near the player — held, reeled in, a caught fish hanging from the tip —
    /// so they never clip into the boat. Once the hook is cast far or is in the water they go back to their world
    /// layers: drawn on top they would show through the water surface and through anything in front of them.
    ///
    /// Only renderer objects without colliders are switched: the hook's collider keeps the Hook layer, so physics
    /// is unchanged. A fish spawned on the hook is picked up automatically (the hook's hierarchy changes).
    /// </summary>
    [DefaultExecutionOrder(900)] // after the rod / hook have moved this frame
    public class ViewModelHookLayer : MonoBehaviour
    {
        [Tooltip("Found in this object or its children if empty.")]
        [SerializeField] private FishingRodController rod;
        [Tooltip("The player's eye; distance to the hook is measured from it. Defaults to the main camera.")]
        [SerializeField] private Transform eye;
        [Tooltip("Hook closer than this (m) and out of the water → drawn on the ViewModel layer.")]
        [SerializeField, Min(0f)] private float maxDistance = 3f;
        [SerializeField] private string viewModelLayer = "ViewModel";

        private readonly List<GameObject> _objects = new();
        private readonly List<int> _worldLayers = new();
        private int _layer = -1;
        private int _hierarchyCount = -1;
        private bool _onViewModel;

        /// <summary>The line / hook / fish are drawn on the ViewModel layer now.</summary>
        public bool IsOnViewModel => _onViewModel;

        private void Awake()
        {
            if (rod == null) rod = GetComponentInChildren<FishingRodController>(true);
            _layer = LayerMask.NameToLayer(viewModelLayer);
            if (_layer < 0) Debug.LogWarning($"{nameof(ViewModelHookLayer)}: layer '{viewModelLayer}' does not exist.", this);
            if (rod == null || rod.Hook == null) Debug.LogWarning($"{nameof(ViewModelHookLayer)}: no rod / hook.", this);
        }

        private void OnDisable() => Apply(false);

        private void LateUpdate()
        {
            if (_layer < 0 || rod == null || rod.Hook == null) return;
            if (eye == null && Camera.main != null) eye = Camera.main.transform;

            Transform hook = rod.Hook.transform;
            if (hook.hierarchyCount != _hierarchyCount) Collect(hook);

            bool near = eye == null || (hook.position - eye.position).sqrMagnitude < maxDistance * maxDistance;
            Apply(!rod.Hook.InWater && near);
        }

        private void Collect(Transform hook)
        {
            bool wasOn = _onViewModel;
            Apply(false); // restore world layers before forgetting them
            _objects.Clear();
            _worldLayers.Clear();
            _hierarchyCount = hook.hierarchyCount;

            foreach (Renderer r in hook.GetComponentsInChildren<Renderer>(true)) Add(r.gameObject);
            if (rod.Line != null) Add(rod.Line.gameObject);

            Apply(wasOn);
        }

        private void Add(GameObject go)
        {
            if (_objects.Contains(go) || go.GetComponent<Collider>() != null) return;
            _objects.Add(go);
            _worldLayers.Add(go.layer);
        }

        private void Apply(bool onViewModel)
        {
            if (onViewModel == _onViewModel) return;
            _onViewModel = onViewModel;
            for (int i = 0; i < _objects.Count; i++)
                if (_objects[i] != null) _objects[i].layer = onViewModel ? _layer : _worldLayers[i];
        }
    }
}
