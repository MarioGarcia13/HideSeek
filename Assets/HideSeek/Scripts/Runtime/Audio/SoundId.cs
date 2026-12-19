namespace Game.HideSeek
{
    /// <summary>
    /// Every sound in the game. The name is also the file name: StepTile plays SFX_StepTile_01, _02, ... (or AMB_ / UI_).
    /// Never change the numbers; they are saved in the sound library.
    /// </summary>
    public enum SoundId
    {
        None = 0,

        // players
        StepConcrete = 1, StepTile = 2, StepWood = 3, StepCarpet = 4,
        Jump = 5, Land = 6, Swing = 7, PhaseWall = 8, Caught = 9,

        // feel (made in ArtSource/Scripts/feel_sounds.py)
        Heartbeat = 10, CatchHit = 11, Denied = 12, Breath = 13, Cloth = 14, Hurt = 15,

        // windows (made in ArtSource/Scripts/glass_sounds.py)
        GlassBreak = 16,

        // doors
        DoorOpen = 20, DoorClose = 21, GateOpen = 22, GateClose = 23,
        HatchOpen = 24, HatchClose = 25, PottyOpen = 26, PottyClose = 27,

        // match
        RoundStart = 40, SeekStart = 41, TimeAlert = 42, CountdownTick = 43, RoundWon = 44, RoundLost = 45,
        RouletteTick = 46, RouletteChosen = 47,

        // menu
        Click = 60, Hover = 61,

        // loops
        Outdoors = 80, Indoors = 81, Tunnel = 82, Fountain = 83,
    }
}
