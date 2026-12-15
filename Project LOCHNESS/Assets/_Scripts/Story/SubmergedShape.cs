using Lochness.Encounter;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Something big moving in the water (a dark hump / the monster under the surface). On <see cref="triggerEvent"/>
    /// it surfaces at a start point, glides to an end point over <see cref="duration"/> seconds with a slow bob, and
    /// then either sinks (<see cref="sinkAtEnd"/>) or simply vanishes; raises <see cref="finishedEvent"/> at the end.
    /// Placement:
    /// <list type="bullet">
    /// <item><see cref="Placement.PlayerView"/> — relative to the player (the main camera) at the moment it starts:
    /// the start is <see cref="startDistance"/> m away at the horizontal screen place <see cref="startScreenX"/>
    /// (0 = left edge, 0.5 = centre, 1 = right edge), the end <see cref="endDistance"/> m away at
    /// <see cref="endScreenX"/> (outside 0..1 = off the screen). It moves around the player along that arc. The whole
    /// path is checked against the land (<see cref="LakeSpawn"/>); if it crosses the shore, it is turned aside
    /// (preferring <see cref="preferSide"/>) until it lies on the water.</item>
    /// <item><see cref="Placement.Anchor"/> — <see cref="from"/> / <see cref="to"/> in the anchor's (the boat's)
    /// space, flattened to the water surface; bow = −Z.</item>
    /// </list>
    /// The root stays active (listens to the event); the visible part is <see cref="body"/>.
    /// </summary>
    public class SubmergedShape : MonoBehaviour
    {
        public enum Placement { PlayerView, Anchor }

        [Tooltip("Visible part (renderers); off until triggered.")]
        [SerializeField] private Transform body;
        [Tooltip("Start when this event is raised (once).")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the start.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("Where the path is laid out: around the player's view (now) or in the boat's space.")]
        [SerializeField] private Placement placement = Placement.PlayerView;

        [Header("Player view")]
        [Tooltip("Distance (m) from the player it appears at.")]
        [SerializeField, Min(0f)] private float startDistance = LakeSpawn.DefaultDistance;
        [Tooltip("Horizontal screen place it appears at: 0 = left edge, 0.5 = centre, 1 = right edge.")]
        [SerializeField] private float startScreenX = 0.3f;
        [Tooltip("Distance (m) from the player at the end.")]
        [SerializeField, Min(0f)] private float endDistance = LakeSpawn.DefaultDistance;
        [Tooltip("Horizontal screen place at the end (< 0 = past the left edge, > 1 = past the right edge).")]
        [SerializeField] private float endScreenX = -0.3f;
        [Tooltip("Radius (m) of water it needs around itself.")]
        [SerializeField, Min(0f)] private float footprint = 2f;
        [Tooltip("If the path crosses land, turn it this way first: −1 left, +1 right.")]
        [SerializeField, Range(-1, 1)] private int preferSide = -1;

        [Header("Anchor")]
        [Tooltip("Positions are relative to this transform (the boat). Empty = world space.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Start point in anchor space (y ignored). The boat's bow is −Z, the rower's left is +X.")]
        [SerializeField] private Vector3 from = new(14f, 0f, -18f);
        [Tooltip("End point in anchor space (y ignored).")]
        [SerializeField] private Vector3 to = new(12f, 0f, 14f);

        [Header("Motion")]
        [Tooltip("Seconds from start to end.")]
        [SerializeField, Min(0.1f)] private float duration = 6f;
        [Tooltip("Height of the water surface.")]
        [SerializeField] private float waterY;
        [Tooltip("How far the top sticks out of the water at most (m).")]
        [SerializeField] private float surfaceHeight;
        [Tooltip("Depth (m) it rises from and sinks to.")]
        [SerializeField, Min(0f)] private float depth = 2.5f;
        [Tooltip("Fraction of the time spent rising at the start / sinking at the end.")]
        [SerializeField, Range(0f, 0.5f)] private float riseFraction = 0.2f;
        [Tooltip("Sink at the end. Off = stay up until the end, then disappear at once.")]
        [SerializeField] private bool sinkAtEnd = true;
        [Tooltip("Bob amplitude (m) and frequency (Hz) while moving.")]
        [SerializeField] private float bobAmplitude = 0.12f;
        [SerializeField] private float bobFrequency = 0.6f;
        [Tooltip("Raised at the end.")]
        [SerializeField] private GameEvent finishedEvent;

        // Path: polar around _origin (player view) or a straight line (anchor).
        private bool _polar;
        private Vector3 _origin;
        private Vector3 _dirFrom;
        private float _yawSpan;
        private Vector3 _fromWorld;
        private Vector3 _toWorld;
        private float _t;
        private bool _started;

        /// <summary>Where it went under (or will): the end of its path, on the water surface.</summary>
        public Vector3 EndPoint => _toWorld;
        public bool HasPlayed => _started;

        private void Awake()
        {
            if (body == null) body = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (body != null) body.gameObject.SetActive(false);
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (_started) return;
            if (delay > 0f) Invoke(nameof(Play), delay);
            else Play();
        }

        public void Play()
        {
            if (_started) return;
            _started = true;
            if (placement == Placement.PlayerView && LakeSpawn.TryGetViewer(out Camera cam, out Vector3 eye, out Vector3 fwd))
                LayOutAroundPlayer(cam, eye, fwd);
            else
            {
                _polar = false;
                _fromWorld = ToWorld(from);
                _toWorld = ToWorld(to);
            }
            _t = 0f;
            if (body != null) body.gameObject.SetActive(true);
            enabled = true;
            Step();
        }

        private void LayOutAroundPlayer(Camera cam, Vector3 eye, Vector3 forward)
        {
            _polar = true;
            _origin = LakeSpawn.Flat(eye);
            _origin.y = waterY;
            float yawFrom = LakeSpawn.ScreenYaw(cam, startScreenX);
            float yawTo = LakeSpawn.ScreenYaw(cam, endScreenX);
            _yawSpan = yawTo - yawFrom;
            Vector3 baseDir = LakeSpawn.Rotate(forward, yawFrom);

            // Turn the whole path aside until all of it is over the water (the first try is the wanted one).
            _dirFrom = baseDir;
            for (int i = 0; i <= 36; i++)
            {
                Vector3 dir = LakeSpawn.Rotate(baseDir, LakeSpawn.OffsetAt(i, preferSide));
                if (!PathOnWater(dir)) continue;
                _dirFrom = dir;
                break;
            }
            _fromWorld = PolarPoint(0f);
            _toWorld = PolarPoint(1f);
        }

        private bool PathOnWater(Vector3 dirFrom)
        {
            float arc = Mathf.Abs(_yawSpan) * Mathf.Deg2Rad * Mathf.Max(startDistance, endDistance)
                        + Mathf.Abs(endDistance - startDistance);
            int n = Mathf.Clamp(Mathf.CeilToInt(arc / 3f), 1, 40);
            for (int i = 0; i <= n; i++)
                if (!LakeSpawn.IsWater(PolarPoint(i / (float)n, dirFrom), waterY, footprint))
                    return false;
            return true;
        }

        private Vector3 PolarPoint(float u) => PolarPoint(u, _dirFrom);

        private Vector3 PolarPoint(float u, Vector3 dirFrom)
        {
            Vector3 dir = LakeSpawn.Rotate(dirFrom, _yawSpan * u);
            Vector3 p = _origin + dir * Mathf.Lerp(startDistance, endDistance, u);
            p.y = waterY;
            return p;
        }

        private Vector3 ToWorld(Vector3 local)
        {
            if (anchor == null) return new Vector3(local.x, waterY, local.z);
            Vector3 fwd = anchor.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            Quaternion yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            Vector3 p = anchor.position + yaw * new Vector3(local.x, 0f, local.z);
            p.y = waterY;
            return p;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            Step();
            if (_t < duration) return;
            enabled = false;
            if (body != null) body.gameObject.SetActive(false);
            if (finishedEvent != null) finishedEvent.Raise();
        }

        private Vector3 PathPoint(float u) => _polar ? PolarPoint(u) : Vector3.Lerp(_fromWorld, _toWorld, u);

        private void Step()
        {
            float u = Mathf.Clamp01(_t / duration);
            Vector3 pos = PathPoint(u);

            // 0 → 1 while rising, 1 in the middle, 1 → 0 while sinking.
            float up = riseFraction > 0f ? Mathf.Clamp01(u / riseFraction) : 1f;
            if (sinkAtEnd && riseFraction > 0f) up = Mathf.Min(up, Mathf.Clamp01((1f - u) / riseFraction));
            up = up * up * (3f - 2f * up);
            float bob = bobAmplitude * Mathf.Sin(_t * bobFrequency * 2f * Mathf.PI);
            pos.y = waterY + surfaceHeight - depth * (1f - up) + bob * up;

            // Face along the path (its tangent here).
            Vector3 dir = PathPoint(Mathf.Min(1f, u + 0.01f)) - PathPoint(Mathf.Max(0f, u - 0.01f));
            dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : transform.rotation;
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
