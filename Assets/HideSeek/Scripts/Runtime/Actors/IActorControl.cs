using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>How the match freezes, hides and moves an actor. Humans and bots implement it differently.</summary>
    public interface IActorControl
    {
        /// <summary>False blocks movement, looking and attacking.</summary>
        void SetControlEnabled(bool enabled);

        /// <summary>True removes the actor from play (no body, no collisions) until the next round.</summary>
        void SetCaught(bool caught);

        void TeleportTo(Vector3 feetPosition, float yawDegrees);
    }
}
