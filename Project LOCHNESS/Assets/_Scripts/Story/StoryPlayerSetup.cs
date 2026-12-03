using Lochness.Player;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Per-scene tweaks of the player rig for story scenes: sitting at the campfire (no walking, lower eyes,
    /// limited look-around) or walking around the shack.
    /// </summary>
    [RequireComponent(typeof(PlayerLook))]
    public class StoryPlayerSetup : MonoBehaviour
    {
        [Tooltip("Allow walking. Off = the player only looks around (sitting).")]
        [SerializeField] private bool allowWalking = true;
        [Tooltip("Eye height (m) above the player's feet. ≤ 0 = keep the rig's value.")]
        [SerializeField] private float eyeHeight = -1f;
        [Tooltip("Look-around limit (degrees left / right of where the player faces at start). ≤ 0 = no limit.")]
        [SerializeField] private float yawLimit = -1f;
        [Tooltip("Pitch at start (degrees, + = down).")]
        [SerializeField] private float startPitch;

        private void Start()
        {
            var look = GetComponent<PlayerLook>();
            if (!allowWalking)
            {
                var move = GetComponent<PlayerMovement>();
                if (move != null) move.enabled = false;
            }
            if (eyeHeight > 0f && look.CameraTarget != null)
            {
                Vector3 p = look.CameraTarget.localPosition;
                p.y = eyeHeight;
                look.CameraTarget.localPosition = p;
            }
            look.SyncFromTransform();
            look.SetAngles(look.Yaw, startPitch);
            if (yawLimit > 0f)
            {
                // The limit is around the parent's forward: give the player a parent facing the start direction.
                if (transform.parent == null)
                {
                    var frame = new GameObject(name + "_Frame").transform;
                    frame.SetPositionAndRotation(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                    transform.SetParent(frame, true);
                    look.SyncFromTransform();
                    look.SetAngles(look.Yaw, startPitch);
                }
                look.SetYawLimit(yawLimit);
            }
        }
    }
}
