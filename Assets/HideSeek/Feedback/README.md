# Game feel

Shakes, flashes, the heartbeat and the other small reactions that make moments land. All of it is cosmetic and local:
nothing here is sent over the network, and the match never slows down (the hitstop only freezes your own camera and hands).

**Change how it feels:** select `FeedbackProfile` in this folder and edit the numbers in the Inspector, even during Play.
Every timing, strength, colour and curve is there, grouped by moment.

## What happens when

| Moment | Who | What you get |
|---|---|---|
| You get caught | the hider | view shoved away from the Seeker, heavy shake, world goes quiet and muffled under the sting, red edge flash, dark vignette, then the spectator camera glides in after 0.7 s |
| You catch someone | the Seeker | camera and hands hold for 0.06 s, view lunges toward them, field of view pops, hit sound, sparks, the caught player flashes white, a tick by the crosshair |
| Someone else is caught | everyone else | sparks and flash where it happened; the catch is heard from that spot, through walls like other sounds |
| The Seeker is near | hiders, during the seek | heartbeat (faster when closer), pulsing vignette, view widens slightly, world sounds slightly muffled |
| You got away | hiders | after a close call, once the danger has gone for 1.2 s: a breath of relief and the screen clears |
| Fall damage | the Seeker (hiders take none) | red flash, thud, view dips; stronger for bigger falls |
| Swing not allowed yet | the Seeker | dull thud and a tiny shake (still blind, or swinging too fast) |
| E with nothing to use | anyone | soft tick |
| Crouch / hard landing | you | cloth rustle / view dips |
| Last 10 seconds | everyone | ticks rise in pitch, the timer pulses, harder for the last 3 |
| Spectator switches player | caught players | camera glides over, "Watching" card with the name |
| Inside a secret wall | you | blue shimmer at the screen edges |

**"Seeker nearby" is honest:** it only counts a Seeker you could see (in front of you, nothing in the way) or hear running.
A Seeker standing still behind a wall gives nothing away. Floors count: one storey up or down feels much further than the
same distance across a room.

**Screen shake** in the F2 menu scales every shake, kick and field-of-view change (0% turns them off). Each computer remembers its own.

## Where things are

- Code: `Scripts/Runtime/Feedback/` (camera effects, one listener per moment) and `Scripts/UI/Feedback/FeedbackOverlay.cs` (screen effects, on its own canvas `Canvas_Feedback`).
- Sounds: `Heartbeat`, `CatchHit`, `Denied`, `Breath`, `Cloth`, `Hurt` in `Audio/` (see that README).
- **Tools > Hide and Seek > Add Game Feel To Open Scene** adds or refreshes all of it in a scene (also adds the Screen shake slider).
- `Burst_Catch_A` is the spark material. The character material has a faint emission turned on so the catch flash can light bodies up; it looks the same as before.
