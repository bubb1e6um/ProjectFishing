using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// When <see cref="triggerEvent"/> is raised (after <see cref="delay"/>), switches objects on and off:
    /// breakfast appears on the table, the TV turns on, a placeholder is replaced by another one.
    /// </summary>
    public class ObjectActivator : MonoBehaviour
    {
        [Tooltip("Event that switches the objects.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds between the event and the switch.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("Switched on.")]
        [SerializeField] private GameObject[] activate = new GameObject[0];
        [Tooltip("Switched off.")]
        [SerializeField] private GameObject[] deactivate = new GameObject[0];

        private void Awake()
        {
            // Subscribed in Awake, so the activator itself may sit on an object that is switched off later.
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (delay > 0f) Invoke(nameof(Apply), delay);
            else Apply();
        }

        public void Apply()
        {
            foreach (GameObject go in activate) if (go != null) go.SetActive(true);
            foreach (GameObject go in deactivate) if (go != null) go.SetActive(false);
        }
    }
}
