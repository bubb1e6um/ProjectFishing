using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lochness.Player
{
    /// <summary>
    /// Overlay camera for first-person items on the ViewModel layer (rod, revolver, and the line / hook / fish while
    /// they are near the player — see Fishing.ViewModelHookLayer). It sits in the main camera's URP stack and clears
    /// depth before drawing, so these never clip into the boat or the world, while the main camera skips that layer.
    /// Copies the main camera's FOV every frame because Cinemachine drives it.
    ///
    /// Only in first person: when the brain shows (or blends to / from) any other camera — a dialogue shot, a cutscene —
    /// the overlay is turned off and the main camera draws the ViewModel layer as normal world geometry.
    ///
    /// Items on this layer cast no shadows on the world (the main camera doesn't render them).
    /// </summary>
    [DefaultExecutionOrder(1000)] // after CinemachineBrain has picked the active camera
    [RequireComponent(typeof(Camera))]
    public class ViewModelCamera : MonoBehaviour
    {
        [Tooltip("Base camera whose stack this overlay camera is in. Defaults to the parent camera.")]
        [SerializeField] private Camera baseCamera;
        [Tooltip("The first-person camera. While another camera is live the overlay is off. Empty = always on.")]
        [SerializeField] private CinemachineCamera playerCamera;
        [Tooltip("Layer drawn by this camera.")]
        [SerializeField] private string viewModelLayer = "ViewModel";

        private Camera _camera;
        private CinemachineBrain _brain;
        private int _bit;
        private bool _firstPerson = true;

        /// <summary>The overlay is active (first-person view).</summary>
        public bool IsFirstPerson => _firstPerson;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (baseCamera == null && transform.parent != null) baseCamera = transform.parent.GetComponent<Camera>();
            if (baseCamera != null) _brain = baseCamera.GetComponent<CinemachineBrain>();
            int layer = LayerMask.NameToLayer(viewModelLayer);
            _bit = layer >= 0 ? 1 << layer : 0;
            if (_bit == 0) Debug.LogWarning($"{nameof(ViewModelCamera)}: layer '{viewModelLayer}' does not exist.", this);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            SetFirstPerson(true);
        }

        private void LateUpdate()
        {
            bool firstPerson = playerCamera == null || _brain == null
                || (ReferenceEquals(_brain.ActiveVirtualCamera, playerCamera) && !_brain.IsBlending);
            SetFirstPerson(firstPerson);
        }

        private void SetFirstPerson(bool firstPerson)
        {
            if (firstPerson == _firstPerson || baseCamera == null || _camera == null) return;
            _firstPerson = firstPerson;
            _camera.enabled = firstPerson;
            if (firstPerson) baseCamera.cullingMask &= ~_bit;
            else baseCamera.cullingMask |= _bit;
        }

        // The base camera starts rendering after Cinemachine has set its lens and before the stack's overlays draw.
        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != baseCamera || baseCamera == null) return;
            _camera.fieldOfView = baseCamera.fieldOfView;
        }
    }
}
