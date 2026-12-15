using Lochness.Events;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Makes things disappear behind the player's back (the oars): after <see cref="triggerEvent"/> (+ delay) it waits
    /// until none of <see cref="targets"/> is in the main camera's view, then switches them off (and the
    /// <see cref="disable"/> behaviours, e.g. the rowing) and raises <see cref="vanishedEvent"/>. When the place they
    /// were at comes back into view, <see cref="noticedEvent"/> is raised (for "where are my oars?!").
    /// Timeouts make sure the story goes on even if the player never looks away / back.
    /// </summary>
    public class VanishWhenUnseen : MonoBehaviour
    {
        [Tooltip("Start waiting for the right moment when this event is raised.")]
        [SerializeField] private GameEvent triggerEvent;
        [Tooltip("Seconds after the event before the objects may vanish.")]
        [SerializeField, Min(0f)] private float delay = 2f;
        [Tooltip("Objects that vanish.")]
        [SerializeField] private GameObject[] targets;
        [Tooltip("Behaviours switched off at the same moment (e.g. BoatRowingController).")]
        [SerializeField] private Behaviour[] disable;
        [Tooltip("Vanish anyway after this many seconds of waiting, even in plain view.")]
        [SerializeField, Min(0f)] private float maxWait = 40f;
        [Tooltip("Raised when the objects have vanished.")]
        [SerializeField] private GameEvent vanishedEvent;
        [Tooltip("Raised when the empty place is in view again (the player notices).")]
        [SerializeField] private GameEvent noticedEvent;
        [Tooltip("Seconds the place must have been out of view (in total) after vanishing before looking back counts as noticing.")]
        [SerializeField, Min(0f)] private float minUnseen = 1.5f;
        [Tooltip("Raise the noticed event anyway after this many seconds.")]
        [SerializeField, Min(0f)] private float maxNotice = 30f;

        private enum Stage { Idle, Delay, Waiting, Gone, Done }

        private Stage _stage = Stage.Idle;
        private float _t;
        private float _unseen;
        private readonly System.Collections.Generic.List<Bounds> _places = new();
        private Camera _cam;
        private readonly Plane[] _planes = new Plane[6];

        private void Awake()
        {
            if (triggerEvent != null) triggerEvent.Raised += OnEvent;
        }

        private void OnDestroy()
        {
            if (triggerEvent != null) triggerEvent.Raised -= OnEvent;
        }

        private void OnEvent(int _)
        {
            if (_stage != Stage.Idle) return;
            _stage = Stage.Delay;
            _t = 0f;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            switch (_stage)
            {
                case Stage.Delay:
                    if (_t < delay) break;
                    _stage = Stage.Waiting;
                    _t = 0f;
                    break;

                case Stage.Waiting:
                    if (!AnyTargetInView() || _t >= maxWait) Vanish();
                    break;

                case Stage.Gone:
                    bool inView = AnyPlaceInView();
                    if (!inView) _unseen += Time.deltaTime;
                    // Noticed on looking back after a glance away (or anyway, after a while).
                    if ((inView && _unseen >= minUnseen) || _t >= maxNotice)
                    {
                        _stage = Stage.Done;
                        if (noticedEvent != null) noticedEvent.Raise();
                    }
                    break;
            }
        }

        private void Vanish()
        {
            // Each object's own place (a box around all of them can hold the camera itself).
            _places.Clear();
            foreach (GameObject t in targets)
            {
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) _places.Add(r.bounds);
            }
            foreach (GameObject t in targets)
                if (t != null) t.SetActive(false);
            foreach (Behaviour b in disable)
                if (b != null) b.enabled = false;
            _stage = Stage.Gone;
            _t = 0f;
            _unseen = 0f;
            if (vanishedEvent != null) vanishedEvent.Raise();
        }

        private bool AnyTargetInView()
        {
            foreach (GameObject t in targets)
            {
                if (t == null || !t.activeInHierarchy) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    if (InView(r.bounds)) return true;
            }
            return false;
        }

        private bool AnyPlaceInView()
        {
            foreach (Bounds b in _places)
                if (InView(b)) return true;
            return false;
        }

        private bool InView(Bounds b)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return false;
            GeometryUtility.CalculateFrustumPlanes(_cam, _planes);
            return GeometryUtility.TestPlanesAABB(_planes, b);
        }
    }
}
