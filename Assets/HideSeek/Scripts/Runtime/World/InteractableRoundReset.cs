using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Closes every door and trapdoor and mends every window when a new Seeker is picked and on match reset, so each round starts fair.</summary>
    public sealed class InteractableRoundReset : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.SeekerAssigned += OnSeekerAssigned;
            _channel.MatchReset += CloseAll;
        }

        private void OnDisable()
        {
            if (_channel == null) return;
            _channel.SeekerAssigned -= OnSeekerAssigned;
            _channel.MatchReset -= CloseAll;
        }

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => CloseAll();

        private static void CloseAll()
        {
            var all = HingedInteractable.All;
            for (int i = 0; i < all.Count; i++) all[i].ResetClosed();
            BreakableGlass.RestoreAll();
        }
    }
}
