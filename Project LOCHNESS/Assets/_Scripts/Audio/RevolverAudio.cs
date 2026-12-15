using Lochness.Weapons;
using UnityEngine;

namespace Lochness.Audio
{
    /// <summary>Sounds of the revolver: drawing it, shots, the empty click, reloading. On the RevolverRig.</summary>
    [RequireComponent(typeof(RevolverController))]
    public class RevolverAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip draw;
        [SerializeField] private AudioClip shot;
        [SerializeField] private AudioClip dryFire;
        [SerializeField] private AudioClip reload;
        [SerializeField, Range(0f, 1f)] private float volume = 0.9f;

        private RevolverController _revolver;
        private AudioSource _source;
        private bool _wasDrawn;

        private void Awake()
        {
            _revolver = GetComponent<RevolverController>();
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            SoundUtil.Make2D(_source);
        }

        private void OnEnable()
        {
            _revolver.Fired += OnFired;
            _revolver.DryFired += OnDryFired;
            _revolver.Loaded += OnLoaded;
        }

        private void OnDisable()
        {
            _revolver.Fired -= OnFired;
            _revolver.DryFired -= OnDryFired;
            _revolver.Loaded -= OnLoaded;
        }

        private void Update()
        {
            bool drawn = _revolver.IsDrawn;
            if (drawn && !_wasDrawn && draw != null) _source.PlayOneShot(draw, volume);
            _wasDrawn = drawn;
        }

        private void OnFired(bool _)
        {
            if (shot == null) return;
            _source.pitch = Random.Range(0.95f, 1.05f);
            _source.PlayOneShot(shot, volume);
        }

        private void OnDryFired()
        {
            _source.pitch = 1f;
            if (dryFire != null) _source.PlayOneShot(dryFire, volume);
        }

        private void OnLoaded()
        {
            _source.pitch = 1f;
            if (reload != null) _source.PlayOneShot(reload, volume);
        }
    }
}
