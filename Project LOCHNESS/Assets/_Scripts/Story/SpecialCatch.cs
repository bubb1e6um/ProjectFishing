using Lochness.Events;
using Lochness.Fishing;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// A scripted catch instead of a fish (the boot): when <see cref="armEvent"/> is raised, the next bite
    /// on the player's rod brings <see cref="catchPrefab"/>. Raises <see cref="hookedEvent"/> when it is hooked
    /// and <see cref="storedEvent"/> when it is put in the bag; after that the rod catches fish again.
    /// </summary>
    public class SpecialCatch : MonoBehaviour
    {
        [Tooltip("The player's rod. Found automatically if empty.")]
        [SerializeField] private FishingBiteController bite;
        [Tooltip("What hangs on the hook; its pivot is the point held by the hook.")]
        [SerializeField] private GameObject catchPrefab;
        [Tooltip("Next bite brings the special catch once this event is raised.")]
        [SerializeField] private GameEvent armEvent;
        [Tooltip("Seconds from the hook landing in water to the bite while armed (shorter than for fish). Negative = as for fish.")]
        [SerializeField] private float biteDelay = 4f;
        [Tooltip("Raised when the special catch is hooked.")]
        [SerializeField] private GameEvent hookedEvent;
        [Tooltip("Raised when the special catch is put in the bag.")]
        [SerializeField] private GameEvent storedEvent;

        private bool _armed;
        private bool _hooked; // the special catch (not a fish hooked before arming) is on the hook

        public bool IsArmed => _armed;

        private void Awake()
        {
            if (bite == null) bite = FindAnyObjectByType<FishingBiteController>(FindObjectsInactive.Include);
            if (armEvent != null) armEvent.Raised += OnArm;
        }

        private void OnDestroy()
        {
            if (armEvent != null) armEvent.Raised -= OnArm;
            Disarm();
        }

        private void OnArm(int _) => Arm();

        public void Arm()
        {
            if (_armed || bite == null || catchPrefab == null) return;
            _armed = true;
            bite.SetCatchOverride(catchPrefab, biteDelay);
            bite.FishHooked += OnHooked;
            bite.FishTaken += OnTaken;
        }

        private void Disarm()
        {
            if (!_armed) return;
            _armed = false;
            if (bite == null) return;
            bite.FishHooked -= OnHooked;
            bite.FishTaken -= OnTaken;
            bite.ClearCatchOverride();
        }

        private void OnHooked()
        {
            if (!bite.HasCatchOverrideOnHook) return;
            _hooked = true;
            if (hookedEvent != null) hookedEvent.Raise();
        }

        private void OnTaken()
        {
            if (!_hooked) return;
            _hooked = false;
            Disarm();
            if (storedEvent != null) storedEvent.Raise();
        }
    }
}
