using System.Collections.Generic;
using Lochness.Audio;
using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Something the player can use with E while looking at it (needs a collider on this object or a child):
    /// the fridge, the stove, a piece of gear, the boat at the pier. Raises <see cref="useEvent"/>.
    /// Can start inactive and be switched on by <see cref="activateEvent"/>, so the story unlocks
    /// interactions step by step. Found by <see cref="PlayerInteractor"/>.
    /// </summary>
    public class Interactable : MonoBehaviour
    {
        private static readonly List<Interactable> Items = new();

        [Tooltip("Prompt under the screen centre, e.g. \"[E] Open the fridge\".")]
        [SerializeField] private string prompt = "[E] Use";
        [Tooltip("Can be used from the start. Off = waits for Activate Event.")]
        [SerializeField] private bool startActive = true;
        [Tooltip("Becomes usable when this event is raised.")]
        [SerializeField] private GameEvent activateEvent;
        [Tooltip("Raised when the player uses it.")]
        [SerializeField] private GameEvent useEvent;
        [Tooltip("Can be used only once.")]
        [SerializeField] private bool singleUse = true;
        [Tooltip("Hide the whole object after use (picked up).")]
        [SerializeField] private bool hideOnUse;
        [Tooltip("Sound played here when used (3D: louder closer).")]
        [SerializeField] private AudioClip useSound;
        [SerializeField, Range(0f, 1f)] private float useVolume = 0.8f;

        private bool _active;

        public static IReadOnlyList<Interactable> All => Items;
        public string Prompt => prompt;
        public bool IsUsable => _active && isActiveAndEnabled;

        private void Awake()
        {
            _active = startActive;
            if (activateEvent != null) activateEvent.Raised += OnActivate;
        }

        private void OnDestroy()
        {
            if (activateEvent != null) activateEvent.Raised -= OnActivate;
        }

        private void OnEnable() => Items.Add(this);
        private void OnDisable() => Items.Remove(this);

        private void OnActivate(int _) => _active = true;

        /// <summary>Use it (E). Returns false if it is not usable right now.</summary>
        public bool Use()
        {
            if (!IsUsable) return false;
            if (singleUse) _active = false;
            if (useSound != null) SoundUtil.PlayAt(useSound, transform.position, useVolume, 1f, 12f);
            if (useEvent != null) useEvent.Raise();
            if (hideOnUse) gameObject.SetActive(false);
            return true;
        }
    }
}
