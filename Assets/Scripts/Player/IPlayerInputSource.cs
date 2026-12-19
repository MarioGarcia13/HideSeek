using UnityEngine;

namespace Game.Player
{
    /// <summary>Everything the movement simulation needs from input for one tick.</summary>
    public struct MovementCommand
    {
        public Vector2 Move;        // x = strafe (-1..1), y = forward (-1..1)
        public bool JumpPressed;    // pressed at least once since the previous tick
        public bool JumpHeld;
        public bool CrouchHeld;
        public bool WalkHeld;
    }

    /// <summary>
    /// Source of player input. The real game uses <see cref="PlayerInputReader"/>; tests or AI can supply their own.
    /// </summary>
    public interface IPlayerInputSource
    {
        /// <summary>Called once per movement tick. Clears the latched jump press.</summary>
        MovementCommand ReadCommand();

        /// <summary>Look input for this frame, in mouse counts (CS2 sensitivity math applies).</summary>
        Vector2 ReadLookDelta();
    }
}
