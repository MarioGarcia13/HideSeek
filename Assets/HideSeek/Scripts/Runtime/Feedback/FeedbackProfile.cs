using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Every number that shapes how the game feels: shakes, flashes, the heartbeat, timings. Change them here, even
    /// during Play; no code edits needed. One shared asset: Assets/HideSeek/Feedback/FeedbackProfile.
    /// </summary>
    [CreateAssetMenu(menuName = "Hide and Seek/Feedback Profile", fileName = "FeedbackProfile")]
    public sealed class FeedbackProfile : ScriptableObject
    {
        [Header("Camera shake (shared)")]
        [Tooltip("Degrees of turn at full shake.")]
        public float ShakeMaxAngle = 3.5f;
        [Tooltip("How fast the shake wobbles.")]
        public float ShakeFrequency = 22f;
        [Tooltip("Shake lost per second (it starts at 0..1).")]
        public float ShakeDecay = 1.8f;
        [Tooltip("Stiffness and damping of the camera kick spring. Higher stiffness = snappier return.")]
        public float KickStiffness = 260f;
        public float KickDamping = 24f;

        [Header("C - Getting caught (you, the hider)")]
        [Range(0f, 1f)] public float CaughtShake = 0.95f;
        [Tooltip("Degrees the view is shoved away from the Seeker.")]
        public float CaughtKick = 5f;
        public Color CaughtFlash = new Color(1f, 0.12f, 0.08f, 0.6f);
        public float CaughtFlashSeconds = 0.55f;
        [Range(0f, 1f)] public float CaughtVignette = 0.85f;
        [Tooltip("World sound is muffled this long so the sting cuts through.")]
        public float CaughtDuckSeconds = 0.45f;
        [Range(0f, 1f)] public float CaughtDuckVolume = 0.35f;
        public float CaughtDuckCutoff = 900f;
        [Tooltip("Seconds you stay in your own eyes before the spectator camera takes over.")]
        public float SpectateDelay = 0.7f;
        [Tooltip("Seconds the spectator camera takes to glide to its target (start and switches).")]
        public float SpectateGlide = 0.45f;

        [Header("B - Catching someone (you, the Seeker)")]
        [Tooltip("The view and hands hold still this long on contact (hitstop, local only; the match never slows).")]
        public float CatchHold = 0.06f;
        [Tooltip("Degrees the view lunges toward the catch.")]
        public float CatchKick = 2.2f;
        [Range(0f, 1f)] public float CatchShake = 0.3f;
        [Tooltip("Field of view narrows by this many degrees, then springs back.")]
        public float CatchFovPop = 4f;
        public float CatchFovSeconds = 0.22f;
        [Tooltip("How bright and how long the caught player flashes.")]
        public float TargetFlashIntensity = 4f;
        public float TargetFlashSeconds = 0.3f;
        public Color TargetFlashColor = Color.white;
        [Tooltip("Caught players stay visible this long so the flash can be seen.")]
        public float CaughtHideDelay = 0.3f;
        public int BurstParticles = 22;
        public float HitMarkerSeconds = 0.3f;

        [Header("A - Seeker nearby (hiders)")]
        [Tooltip("Seconds between checks of what you can see and hear.")]
        public float SenseInterval = 0.2f;
        [Tooltip("Threat by flat distance to the Seeker (metres).")]
        public AnimationCurve ByDistance = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(6f, 0.85f), new Keyframe(25f, 0f));
        [Tooltip("Threat by height difference (metres). One storey is about 3.5 m.")]
        public AnimationCurve ByHeight = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1.5f, 0.9f), new Keyframe(3.5f, 0.3f), new Keyframe(7f, 0f));
        [Tooltip("Seeing the Seeker counts fully; hearing them run counts this much.")]
        [Range(0f, 1f)] public float HeardWeight = 0.6f;
        [Tooltip("Hearing through a wall or floor counts this much of that.")]
        [Range(0f, 1f)] public float ThroughWalls = 0.5f;
        [Tooltip("Running is heard this far (metres); matches the footstep range.")]
        public float HearingRange = 20f;
        [Tooltip("The Seeker must be within this many degrees of where you look to be seen, unless very close.")]
        public float SightAngle = 75f;
        public float AlwaysNoticed = 3f;
        public float ThreatRise = 2.5f;
        public float ThreatFall = 0.45f;
        [Tooltip("Below this the heartbeat stops.")]
        public float HeartbeatFrom = 0.15f;
        public float HeartbeatSlowBpm = 62f;
        public float HeartbeatFastBpm = 140f;
        [Range(0f, 1f)] public float HeartbeatVolume = 0.9f;
        [Range(0f, 1f)] public float TensionVignette = 0.5f;
        public float TensionFovCreep = 2f;
        [Tooltip("Tiny view nudge on each beat, degrees.")]
        public float HeartbeatSway = 0.25f;
        [Tooltip("World sound is gently muffled down to this cutoff (Hz) at full threat.")]
        public float TensionCutoff = 4500f;

        [Header("D1 - Getting away")]
        public float EscapeAfterThreat = 0.55f;
        public float EscapeBelow = 0.12f;
        public float EscapeHoldSeconds = 1.2f;

        [Header("D - Small cues")]
        public Color HurtFlash = new Color(1f, 0.15f, 0.1f, 0.5f);
        public float HurtFlashSeconds = 0.45f;
        [Tooltip("Damage that gives the strongest flash and dip.")]
        public float HurtFull = 40f;
        public float HurtDip = 3f;
        [Range(0f, 1f)] public float DeniedShake = 0.15f;
        [Tooltip("Landings faster than this (units per second) dip the view.")]
        public float LandDipFrom = 300f;
        public float LandDipPerSpeed = 0.008f;
        public float LandDipMax = 2.5f;
        public Color WallTint = new Color(0.45f, 0.8f, 1f, 0.35f);
        public float CardSeconds = 1.6f;
    }
}
