using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Lochness.Dialogue
{
    /// <summary>
    /// A camera shot that dialogue lines can show by id (<see cref="DialogueLine.cameraId"/>).
    /// Put it on a CinemachineCamera placed in the scene. It stays disabled until a line asks for it; then it is
    /// enabled with a priority above the player camera. A line with an empty camera id goes back to the player camera.
    /// Transitions to and from a dialogue camera are hard cuts (<see cref="cut"/>); off = the brain's default blend.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class DialogueCamera : MonoBehaviour
    {
        [Tooltip("Id that dialogue lines use to show this camera. Defaults to the GameObject name.")]
        [SerializeField] private string id;
        [Tooltip("Priority while shown; must be above the player camera's.")]
        [SerializeField] private int activePriority = 100;
        [Tooltip("Cut to this camera and away from it instantly. Off = the CinemachineBrain's default blend.")]
        [SerializeField] private bool cut = true;

        private static readonly Dictionary<string, DialogueCamera> Registry = new();
        private static DialogueCamera _active;

        private CinemachineCamera _camera;

        public string Id => string.IsNullOrEmpty(id) ? gameObject.name : id;
        /// <summary>The dialogue camera shown now, or null (player camera).</summary>
        public static DialogueCamera Active => _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registry.Clear();
            _active = null;
            CinemachineCore.GetBlendOverride -= OverrideBlend;
            CinemachineCore.GetBlendOverride += OverrideBlend;
        }

        private static CinemachineBlendDefinition OverrideBlend(ICinemachineCamera from, ICinemachineCamera to,
            CinemachineBlendDefinition defaultBlend, Object owner)
        {
            return WantsCut(from) || WantsCut(to)
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : defaultBlend;
        }

        private static bool WantsCut(ICinemachineCamera cam)
        {
            if (cam is not CinemachineVirtualCameraBase vcam || vcam == null) return false;
            DialogueCamera d = vcam.GetComponent<DialogueCamera>();
            return d != null && d.cut;
        }

        /// <summary>
        /// Shows the camera with this id; null or empty = back to the player camera.
        /// An unknown id logs a warning and also goes back to the player camera.
        /// </summary>
        public static void Show(string cameraId)
        {
            DialogueCamera next = null;
            if (!string.IsNullOrEmpty(cameraId) && !Registry.TryGetValue(cameraId, out next))
                Debug.LogWarning($"{nameof(DialogueCamera)}: no camera with id '{cameraId}' in the scene, showing the player camera.");
            if (next == _active) return;
            if (_active != null) _active.SetShown(false);
            _active = next;
            if (_active != null) _active.SetShown(true);
        }

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _camera.enabled = false;
        }

        private void OnEnable()
        {
            if (Registry.TryGetValue(Id, out DialogueCamera other) && other != null && other != this)
                Debug.LogWarning($"{nameof(DialogueCamera)}: duplicate id '{Id}' ({other.name} and {name}).", this);
            Registry[Id] = this;
        }

        private void OnDisable()
        {
            if (_active == this) Show(null);
            if (Registry.TryGetValue(Id, out DialogueCamera c) && c == this) Registry.Remove(Id);
        }

        private void SetShown(bool shown)
        {
            _camera.Priority = activePriority;
            _camera.enabled = shown;
        }
    }
}
