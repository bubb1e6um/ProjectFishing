using System;
using System.Collections.Generic;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// Where caught fish go: look at it with a fish on the hook and press E (see <see cref="FishingBiteController"/>).
    /// Needs a collider on this object or its children — that is what the player aims at.
    /// While at least one bag is enabled in the scene, fish can only be taken off the hook into a bag.
    /// </summary>
    [DisallowMultipleComponent]
    public class FishBag : MonoBehaviour
    {
        [Tooltip("Fish in the bag.")]
        [SerializeField, Min(0)] private int count;
        [Tooltip("Prompt shown while aiming at the bag with a fish on the hook.")]
        [SerializeField] private string prompt = "[E] Put the fish in the bag";
        [Tooltip("Raised with the amount each time fish are put in the bag. Optional.")]
        [SerializeField] private GameEvent fishStoredEvent;

        private static readonly List<FishBag> Bags = new();

        /// <summary>Enabled bags in the scene.</summary>
        public static IReadOnlyList<FishBag> All => Bags;
        public int Count => count;
        public string Prompt => prompt;

        /// <summary>Raised after fish were put in the bag (new count).</summary>
        public event Action<int> Stored;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Bags.Clear();

        private void OnEnable()
        {
            if (!Bags.Contains(this)) Bags.Add(this);
            if (GetComponentInChildren<Collider>() == null)
                Debug.LogWarning($"{nameof(FishBag)}: '{name}' has no collider, the player can't aim at it.", this);
        }

        private void OnDisable() => Bags.Remove(this);

        public void Store(int amount = 1)
        {
            if (amount <= 0) return;
            count += amount;
            Stored?.Invoke(count);
            if (fishStoredEvent != null) fishStoredEvent.Raise(amount);
        }
    }
}
