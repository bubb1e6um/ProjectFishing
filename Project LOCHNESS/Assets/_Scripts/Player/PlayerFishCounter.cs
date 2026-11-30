using System;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Player
{
    /// <summary>How many fish the player has caught.</summary>
    [DisallowMultipleComponent]
    public class PlayerFishCounter : MonoBehaviour
    {
        [Tooltip("Fish caught so far.")]
        [SerializeField, Min(0)] private int count;

        [Tooltip("Game event raised with the number of fish each time fish are added (drives quests). Optional.")]
        [SerializeField] private GameEvent fishCaughtEvent;

        public int Count => count;

        /// <summary>Raised after the count changed (new count).</summary>
        public event Action<int> Changed;

        public void Add(int amount = 1)
        {
            if (amount == 0) return;
            count = Mathf.Max(0, count + amount);
            Changed?.Invoke(count);
            if (amount > 0 && fishCaughtEvent != null) fishCaughtEvent.Raise(amount);
        }
    }
}
