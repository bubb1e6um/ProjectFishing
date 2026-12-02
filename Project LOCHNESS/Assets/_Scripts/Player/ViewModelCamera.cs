using UnityEngine;
using UnityEngine.Rendering;

namespace Lochness.Player
{
    /// <summary>
    /// Overlay camera for first-person held items (rod, revolver) on the ViewModel layer. It sits in the main
    /// camera's URP stack and clears depth before drawing, so held items never clip into the boat or the
    /// world, while the main camera skips that layer. Copies the main camera's lens every frame because
    /// Cinemachine drives the main camera's FOV.
    ///
    /// Held items on this layer cast no shadows on the world (the main camera doesn't render them).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ViewModelCamera : MonoBehaviour
    {
        [Tooltip("Base camera whose stack this overlay camera is in. Defaults to the parent camera.")]
        [SerializeField] private Camera baseCamera;

        private Camera _camera;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (baseCamera == null && transform.parent != null) baseCamera = transform.parent.GetComponent<Camera>();
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

        // The base camera starts rendering after Cinemachine has set its lens and before the stack's overlays draw.
        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != baseCamera || baseCamera == null) return;
            _camera.fieldOfView = baseCamera.fieldOfView;
        }
    }
}
