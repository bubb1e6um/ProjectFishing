using Lochness.Fishing;
using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>
    /// Sounds of the fishing rod: the cast swing, the reel paying out line while the hook flies, the splash where
    /// the hook lands (3D, at the hook), reeling a catch in, and putting it in the bag (3D, at the bag).
    /// On the FishingRodRig.
    /// </summary>
    [RequireComponent(typeof(FishingRodController))]
    public class FishingAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip cast;
        [SerializeField] private AudioClip reelOut;
        [SerializeField] private AudioClip reelIn;
        [SerializeField] private AudioClip splash;
        [SerializeField] private AudioClip store;
        [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

        private FishingRodController _rod;
        private FishingHook _hook;
        private AudioSource _source;
        private AudioSource _reel;

        private void Awake()
        {
            _rod = GetComponent<FishingRodController>();
            _hook = _rod.Hook;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            SoundUtil.Make2D(_source);
            _reel = gameObject.AddComponent<AudioSource>();
            _reel.playOnAwake = false;
            _reel.loop = true;
            SoundUtil.Make2D(_reel);
        }

        private void OnEnable()
        {
            _rod.StateChanged += OnState;
            if (_hook != null) _hook.EnteredWater += OnEnteredWater;
            foreach (FishBag bag in FindObjectsByType<FishBag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                bag.Stored += OnStored;
        }

        private void OnDisable()
        {
            _rod.StateChanged -= OnState;
            if (_hook != null) _hook.EnteredWater -= OnEnteredWater;
            foreach (FishBag bag in FindObjectsByType<FishBag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                bag.Stored -= OnStored;
        }

        private void OnState(FishingRodController.RodState state)
        {
            switch (state)
            {
                case FishingRodController.RodState.Casting:
                    if (cast != null) _source.PlayOneShot(cast, volume);
                    break;
                case FishingRodController.RodState.HookInFlight:
                    if (reelOut != null)
                    {
                        _reel.clip = reelOut;
                        _reel.volume = volume * 0.6f;
                        _reel.Play();
                    }
                    break;
                case FishingRodController.RodState.ReelingIn:
                    _reel.Stop();
                    if (reelIn != null) _source.PlayOneShot(reelIn, volume);
                    break;
                default:
                    _reel.Stop();
                    break;
            }
        }

        private void OnEnteredWater(Vector3 point)
        {
            _reel.Stop();
            SoundUtil.PlayAt(splash, point, volume, 3f, 45f);
        }

        private void OnStored(int _)
        {
            Vector3 p = transform.position;
            foreach (FishBag bag in FishBag.All) { p = bag.transform.position; break; }
            SoundUtil.PlayAt(store, p, volume, 1f, 15f);
        }
    }
}
