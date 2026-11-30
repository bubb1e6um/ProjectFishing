using System;
using UnityEngine;

namespace Lochness.Events
{
    /// <summary>
    /// A game event channel stored as an asset ("fish caught", "reached the pier", "cutscene X finished"...).
    /// Whoever produces the event calls <see cref="Raise(int)"/>; quests, cutscenes and scene listeners
    /// subscribe to <see cref="Raised"/> without knowing about each other.
    /// The int payload is an amount (how many fish, how many items); use 1 when it does not matter.
    /// </summary>
    [CreateAssetMenu(menuName = "Lochness/Game Event", fileName = "GameEvent")]
    public class GameEvent : ScriptableObject
    {
        [Tooltip("What this event means and who raises it (for designers only).")]
        [SerializeField, TextArea] private string description;

        [Tooltip("Log every Raise to the console.")]
        [SerializeField] private bool debugLog;

        /// <summary>Raised with the amount passed to <see cref="Raise(int)"/>.</summary>
        public event Action<int> Raised;

        /// <summary>Raise with amount 1 (handy from UnityEvents in the inspector).</summary>
        public void Raise() => Raise(1);

        public void Raise(int amount)
        {
            if (debugLog) Debug.Log($"[GameEvent] {name} ({amount})", this);
            Raised?.Invoke(amount);
        }

        // With "Enter Play Mode Options" (no domain reload) subscribers from the last session would survive.
        private void OnDisable() => Raised = null;
    }
}
