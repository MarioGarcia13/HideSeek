using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Something a player can use with the Interact key (E). Found by raycast from the player's view.</summary>
    public interface IInteractable
    {
        /// <summary>Short action text for the HUD, e.g. "Open door".</summary>
        string Prompt { get; }

        /// <summary>Use it. <paramref name="userPosition"/> lets doors swing away from whoever opened them.</summary>
        void Interact(Vector3 userPosition);

        /// <summary>Fires when the state changes (so the prompt text can update).</summary>
        event Action StateChanged;
    }
}
