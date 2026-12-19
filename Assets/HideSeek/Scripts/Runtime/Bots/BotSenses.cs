using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Shared line-of-sight check for bots. Only level geometry blocks sight; actors do not.</summary>
    public static class BotSenses
    {
        public static bool CanSee(Vector3 eye, Vector3 target, float maxDistance, LayerMask blockers)
        {
            Vector3 delta = target - eye;
            if (delta.sqrMagnitude > maxDistance * maxDistance) return false;
            return !Physics.Linecast(eye, target, blockers, QueryTriggerInteraction.Ignore);
        }
    }
}
