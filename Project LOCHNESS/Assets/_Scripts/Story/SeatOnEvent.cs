using System.Collections;
using Lochness.Boat;
using Lochness.Events;
using Lochness.Player;
using UnityEngine;

namespace Lochness.Story
{
    /// <summary>
    /// Scripted sitting: on <see cref="sitEvent"/> the player sits down on <see cref="seat"/> (e.g. the chair at
    /// the breakfast table) and can't get up with F; on <see cref="standEvent"/> they stand up again.
    /// </summary>
    public class SeatOnEvent : MonoBehaviour
    {
        [SerializeField] private BoatSeat seat;
        [SerializeField] private GameEvent sitEvent;
        [SerializeField, Min(0f)] private float sitDelay;
        [SerializeField] private GameEvent standEvent;
        [SerializeField, Min(0f)] private float standDelay = 0.5f;
        [Tooltip("Raised once the player is seated.")]
        [SerializeField] private GameEvent seatedEvent;

        private PlayerSeatController _player;

        private void Awake() => _player = FindAnyObjectByType<PlayerSeatController>();

        private void OnEnable()
        {
            if (sitEvent != null) sitEvent.Raised += OnSit;
            if (standEvent != null) standEvent.Raised += OnStand;
        }

        private void OnDisable()
        {
            if (sitEvent != null) sitEvent.Raised -= OnSit;
            if (standEvent != null) standEvent.Raised -= OnStand;
            StopAllCoroutines();
        }

        private void OnSit(int _) => StartCoroutine(Sit());
        private void OnStand(int _) => StartCoroutine(Stand());

        private IEnumerator Sit()
        {
            if (sitDelay > 0f) yield return new WaitForSeconds(sitDelay);
            if (_player == null || seat == null) yield break;
            while (_player.IsTransitioning) yield return null;
            if (_player.CurrentSeat != null) yield break;
            _player.Locked = true;
            if (!_player.TrySit(seat))
            {
                _player.Locked = false;
                yield break;
            }
            while (!_player.IsSeated) yield return null;
            if (seatedEvent != null) seatedEvent.Raise();
        }

        private IEnumerator Stand()
        {
            if (standDelay > 0f) yield return new WaitForSeconds(standDelay);
            if (_player == null) yield break;
            while (_player.IsTransitioning) yield return null;
            if (_player.CurrentSeat != seat) yield break;
            _player.Locked = false;
            _player.StandUp();
        }
    }
}
