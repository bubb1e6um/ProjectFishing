using UnityEngine;

namespace Lochness.Encounter
{
    /// <summary>
    /// Where things show up on the lake: points at a fixed distance from the player (the main camera), at a given
    /// horizontal place on the screen, checked against the land. Land = a collider (the shore, the lake mesh) that a
    /// ray from above meets higher than <c>waterY − minDepth</c>; open water (nothing under it or a deep bed) is fine.
    /// </summary>
    public static class LakeSpawn
    {
        /// <summary>Default distance (m) from the player everything appears at.</summary>
        public const float DefaultDistance = 26f;

        private static int _landMask = -1;

        // Water, the player, the boat, invisible walls, the hook, the view models and triggers don't count as land.
        private static int LandMask
        {
            get
            {
                if (_landMask == -1)
                    _landMask = ~LayerMask.GetMask("Water", "Player", "PlayerBlocker", "Boat", "Hook", "ViewModel",
                        "Ignore Raycast", "UI");
                return _landMask;
            }
        }

        /// <summary>The player's eyes (main camera): flat position and flat look direction.</summary>
        public static bool TryGetViewer(out Camera cam, out Vector3 position, out Vector3 forward)
        {
            cam = Camera.main;
            position = default;
            forward = Vector3.forward;
            if (cam == null) return false;
            Transform t = cam.transform;
            position = t.position;
            forward = Flat(t.forward);
            if (forward.sqrMagnitude < 1e-4f) forward = Flat(t.up); // looking straight down/up
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            return true;
        }

        /// <summary>Yaw (degrees, + = right) of the given horizontal screen place: 0 = left edge, 0.5 = centre,
        /// 1 = right edge; values outside 0..1 are off-screen.</summary>
        public static float ScreenYaw(Camera cam, float viewportX)
        {
            float tanHalfV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanHalfH = tanHalfV * cam.aspect;
            return Mathf.Atan((viewportX * 2f - 1f) * tanHalfH) * Mathf.Rad2Deg;
        }

        public static Vector3 Rotate(Vector3 dir, float yaw) => Quaternion.AngleAxis(yaw, Vector3.up) * dir;

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>The point and a few around it (<paramref name="radius"/>) are over water.</summary>
        public static bool IsWater(Vector3 p, float waterY, float radius, float minDepth = 1f)
        {
            if (!IsWaterAt(p, waterY, minDepth)) return false;
            if (radius <= 0f) return true;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                if (!IsWaterAt(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, waterY, minDepth))
                    return false;
            }
            return true;
        }

        /// <summary>The whole straight path from <paramref name="a"/> to <paramref name="b"/> is over water.</summary>
        public static bool IsPathWater(Vector3 a, Vector3 b, float waterY, float radius, float minDepth = 1f,
            float step = 3f)
        {
            float len = Vector3.Distance(Flat(a), Flat(b));
            int n = Mathf.Max(1, Mathf.CeilToInt(len / Mathf.Max(0.5f, step)));
            for (int i = 0; i <= n; i++)
                if (!IsWater(Vector3.Lerp(a, b, i / (float)n), waterY, radius, minDepth))
                    return false;
            return true;
        }

        private static bool IsWaterAt(Vector3 p, float waterY, float minDepth)
        {
            const float above = 80f;
            var from = new Vector3(p.x, waterY + above, p.z);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, above * 2f, LandMask,
                    QueryTriggerInteraction.Ignore))
                return true;
            return hit.point.y < waterY - minDepth;
        }

        /// <summary>
        /// A point <paramref name="distance"/> m from <paramref name="origin"/> on the water, as close as possible to
        /// the direction <paramref name="baseDir"/>. Tries turning further and further away from it (both ways,
        /// <paramref name="preferSide"/> first: −1 left, +1 right, 0 = left first).
        /// Returns false (and the wanted point) if there is no water anywhere around.
        /// </summary>
        public static bool TryFindPoint(Vector3 origin, Vector3 baseDir, float distance, float waterY, float radius,
            out Vector3 point, out Vector3 dirFromOrigin, int preferSide = 0)
        {
            origin = Flat(origin);
            baseDir = Flat(baseDir);
            if (baseDir.sqrMagnitude < 1e-6f) baseDir = Vector3.forward;
            baseDir.Normalize();
            point = default;
            dirFromOrigin = baseDir;
            for (int i = 0; i <= 36; i++)
            {
                Vector3 dir = Rotate(baseDir, OffsetAt(i, preferSide));
                Vector3 p = origin + dir * distance;
                p.y = waterY;
                if (i == 0) point = p;
                if (!IsWater(p, waterY, radius)) continue;
                point = p;
                dirFromOrigin = dir;
                return true;
            }
            return false;
        }

        /// <summary>0, then ±10°, ±20° … up to ±180°.</summary>
        public static float OffsetAt(int i, int preferSide)
        {
            if (i == 0) return 0f;
            int k = (i + 1) / 2;
            float sign = i % 2 == 1 ? (preferSide > 0 ? 1f : -1f) : (preferSide > 0 ? -1f : 1f);
            return sign * k * 10f;
        }
    }
}
