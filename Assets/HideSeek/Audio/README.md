# Sounds

Put a sound file in this folder (subfolders are fine), then run **Tools > Hide and Seek > Refresh Sounds**. The file name decides when it plays, so nothing has to be dragged anywhere. The Console lists the sounds that still have no file; those are silent.

- `SFX_` = effects, `UI_` = menu, `AMB_` = background loops.
- Add `_01`, `_02`, ... for several versions. One is picked at random each time.
- WAV, 44.1 or 48 kHz. Trim silence from the start, or the sound feels late.
- Volume, how far a sound carries, and random pitch are set per sound in `SoundLibrary`. Refresh keeps what you change there.

## List

Made with Mirelo on 2026-12-16: all 31, for 2,116 credits. The uncut recordings are in `ArtSource/Sounds`.

| Name | Versions | Length | What it should be |
|---|---|---|---|
| `SFX_StepConcrete` | 4 | 0.3 s | One running footstep, sneaker on outdoor concrete, dry |
| `SFX_StepTile` | 4 | 0.3 s | One running footstep, sneaker on hospital tile, slight squeak |
| `SFX_StepWood` | 4 | 0.3 s | One running footstep, sneaker on a wooden floor |
| `SFX_StepCarpet` | 4 | 0.3 s | One running footstep, sneaker on office carpet, soft |
| `SFX_Jump` | 2 | 0.4 s | Cloth rustle and shoe push-off, no voice |
| `SFX_Land` | 2 | 0.5 s | Two shoes landing on a hard floor |
| `SFX_Swing` | 3 | 0.4 s | Fast arm grab through the air |
| `SFX_PhaseWall` | 2 | 0.8 s | Soft magical shimmer, passing through a wall |
| `SFX_Caught` | 1 | 1 s | Playful "got you!" sting, cartoon |
| `SFX_DoorOpen` | 2 | 0.5 s | Wooden office door, handle and quick swing |
| `SFX_DoorClose` | 2 | 0.5 s | Wooden office door shutting, latch click |
| `SFX_GateOpen` | 2 | 0.8 s | Heavy steel and glass double doors, push bar |
| `SFX_GateClose` | 2 | 0.8 s | Heavy steel and glass double doors closing |
| `SFX_HatchOpen` | 2 | 0.55 s | Hidden floor panel sliding open inside the floor, low scrape |
| `SFX_HatchClose` | 2 | 0.55 s | Hidden floor panel sliding shut, soft thunk |
| `SFX_PottyOpen` | 2 | 0.5 s | Hollow plastic porta-potty door, spring and latch |
| `SFX_PottyClose` | 2 | 0.5 s | Hollow plastic porta-potty door slamming |
| `SFX_RoundStart` | 1 | 1.5 s | Bright playful game-show start |
| `SFX_SeekStart` | 1 | 2 s | Dramatic air horn and drum hit, "ready or not" |
| `SFX_TimeAlert` | 1 | 1 s | Two-note warning chime |
| `SFX_CountdownTick` | 1 | 0.15 s | Clean clock tick |
| `SFX_RoundWon` | 1 | 2 s | Short happy brass fanfare |
| `SFX_RoundLost` | 1 | 2 s | Short comic sad trombone |
| `SFX_RouletteTick` | 1 | 0.1 s | Prize-wheel click |
| `SFX_RouletteChosen` | 1 | 1.5 s | Big reveal hit with sparkle |
| `UI_Click` | 1 | 0.1 s | Soft menu button click |
| `UI_Hover` | 1 | 0.08 s | Very quiet menu tick |
| `AMB_Outdoors` | 1 | 20 s, seamless loop | City plaza by day, light wind, a few birds, far traffic |
| `AMB_Indoors` | 1 | 20 s, seamless loop | Quiet clinic, air conditioning and light hum |
| `AMB_Tunnel` | 1 | 20 s, seamless loop | Concrete tunnel, low rumble, drips |
| `SFX_Fountain` | 1 | 15 s, seamless loop | Stone garden fountain, splashing water |

### Game-feel sounds (made 2026-12-19)

| Name | Files | What it is |
|---|---|---|
| `SFX_Heartbeat` | 1 | Low lub-dub, played faster as the Seeker gets closer |
| `SFX_CatchHit` | 2 | Snap and body thud when a catch lands |
| `SFX_Denied` | 1 | Dull knock: swing not allowed yet, or E with nothing to use |
| `SFX_Breath` | 1 | Relieved exhale after a close call |
| `SFX_Cloth` | 2 | Fabric rustle when crouching |
| `SFX_Hurt` | 1 | Heavy thud for fall damage and being caught |

These six are synthesised, not recorded: `ArtSource/Scripts/feel_sounds.py` makes them (no Mirelo credits used). Replace any with a recording of the same name to upgrade it.

That's 64 files for 37 sounds. To replace one, save a new file under the same name and run Refresh Sounds. Door, gate and toilet closing sounds start with a short silence on purpose: the thud comes when the door meets the frame (0.3 s).

## Good to know

- **Volume sliders** are in the F2 menu: Main volume is everything, Music is the three `AMB_` loops. Each computer remembers its own (`SoundSettings.cs`). There is no real music yet; when there is, multiply its volume by `SoundSettings.MusicGain` so the same slider controls it.
- **Tools > Hide and Seek > Add Volume Sliders To Open Scene** adds them to a scene that doesn't have them.
- Running is heard up to 20 m away and muffled through walls. Walking (Shift) is quiet and short-ranged. Crouching makes no sound.
- Only you hear yourself pass a phase wall, so it doesn't give you away.
- A catch is heard where it happens by everyone else; the caught player and the Seeker get their own sounds (see `Feedback/README.md`).
- The code is in `Scripts/Runtime/Audio/`. `SoundId.cs` has every sound name.
- **Tools > Hide and Seek > Add Sounds To Open Scene** puts the sound system in a scene that doesn't have it.

## Breaking glass (2026-12-19)

`SFX_GlassBreak_01` and `_02` (SoundId GlassBreak = 16) play where a window pane breaks: heard up to 40 m, muffled by walls. Made from scratch by `ArtSource/Scripts/glass_sounds.py` (no Mirelo credits). Swap in recordings with the same names and run Tools > Hide and Seek > Refresh Sounds.
