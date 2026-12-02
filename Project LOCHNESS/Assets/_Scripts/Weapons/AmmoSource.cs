using System.Collections.Generic;
using UnityEngine;

namespace Lochness.Weapons
{
    /// <summary>
    /// Where the revolver is loaded from (the backpack): look at it with the revolver drawn and not full,
    /// press E — the revolver is loaded at once (see <see cref="RevolverController"/>).
    /// Needs a collider on this object or its children — that is what the player aims at.
    /// Future: open the backpack and drag the rounds into the cylinder one by one (drag &amp; drop);
    /// that would replace only the instant <see cref="RevolverController.Load"/> call.
    /// </summary>
    [DisallowMultipleComponent]
    public class AmmoSource : MonoBehaviour
    {
        [Tooltip("Prompt shown while aiming at it with a revolver that isn't full.")]
        [SerializeField] private string prompt = "[E] Load the revolver";

        private static readonly List<AmmoSource> Sources = new();

        /// <summary>Enabled ammo sources in the scene.</summary>
        public static IReadOnlyList<AmmoSource> All => Sources;
        public string Prompt => prompt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Sources.Clear();

        private void OnEnable()
        {
            if (!Sources.Contains(this)) Sources.Add(this);
            if (GetComponentInChildren<Collider>() == null)
                Debug.LogWarning($"{nameof(AmmoSource)}: '{name}' has no collider, the player can't aim at it.", this);
        }

        private void OnDisable() => Sources.Remove(this);
    }
}
