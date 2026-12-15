using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>What a collider (or everything under this object) sounds like to walk on. No marker = grass.</summary>
    public class FootstepSurface : MonoBehaviour
    {
        public enum Kind { Grass, Wood }

        [SerializeField] private Kind kind = Kind.Wood;

        public Kind Surface => kind;
    }
}
