# Hide and Seek: verification checklist

Scenes, in `Assets/HideSeek/Scenes/`:
- `HideSeek_MedicalPlaza.unity`: the first real map, and the one in the friend build.
- `HideSeek_Arena.unity`: the test arena with the house. The checklists below were written for it.

**Tools > Hide and Seek > Build Medical Plaza Map** and **Build Arena Scene** rebuild a scene from scratch and throw away changes made by hand.

## Medical Plaza

Two three-storey buildings joined by a bridge, 82 x 44 m. West: dentists, orthodontists, chiropractor, therapists, lawyers. East: surgery, recovery ward, X-ray, lawyers.

- **Stairs:** two in each building. Floors 2 and 3 have terraces, and the bridge roof links both second floors.
- **Doors:** 81 counting each half of a double door and the 6 trapdoors. Both halves of a double door or gate move together.
- **Trapdoors:** one per floor in each building. Floor 1 leads down to the tunnel under the bridge. Floors 2 and 3 drop you one floor.
- **Phase walls:** 14. They look like any other wall from the room. Walk through, and from inside you see the room as if the wall were tinted glass. Seekers can walk through too, but can't catch or see through them.
- A map of every secret is in `D:\ClaudeData\HideSeek-MedicalPlaza-map.png`.

To make a phase wall by hand, copy a `PhaseWall_...` object. Its painted side faces the room. Leave a space at least 1 m deep behind it.

Play run (2026-12-15), scripted, all passed with no console errors: every gate and main door, all 4 staircases up and down, all 6 trapdoors, all 14 phase walls both ways, all 69 hiding spots reachable by bots, a 5-minute round with a bot Seeker that used every floor and the tunnel hatch, and the host/friend checks (doors, trapdoors, phase walls, catches) with two copies on one PC.

Update (2026-12-16), scripted with real key presses, all passed with no console errors:

- **Box hitbox:** a jump clears 1.42 m and not 1.46 m, a crouch-jump clears 1.80 m and not 1.95 m, and a jump that is too low never ends on top. Steps up to 0.45 m are walked up, 0.47 m not. Slopes up to 44 degrees can be walked, 50 can't. Bunny hopping keeps its speed.
- **Trapdoors** slide into the floor and close again when you look at the opening, on both maps. All stairs, gates and phase walls were walked again.
- **Porta-potties:** walk in, close the door behind you, come out again. All 7.
- **Sounds:** nearly every trigger fired with temporary beeps, including a friend hearing the host's doors and steps. The real sounds went in later that day: all 31 were heard playing in scripted rounds on the plaza, with no console errors. Nobody has judged by ear yet how they sound.
- **Volume sliders (F2 menu):** dragged with the mouse, 0% is silent, and the setting survives a restart.

To bring an older scene up to date without rebuilding it: **Tools > Hide and Seek > Update Open Scene**, then **Add Sounds To Open Scene**.

## Quick timers for testing

Put a file at `%USERPROFILE%\AppData\LocalLow\DefaultCompany\My project\hideseek_config.json`. It overrides `Assets/StreamingAssets/hideseek_config.json`, and any field you leave out keeps its default:

```json
{ "hideDurationSeconds": 10, "seekDurationSeconds": 20, "roundEndDelaySeconds": 3 }
```

When a match starts, the Console logs which file was loaded and the values in use. Delete the override when you are done.

## Playing with a friend

1. Send your friend `Builds/HideSeek_Multiplayer.zip`. They unzip it and run `HideSeek.exe`.
2. You press Play in Unity (or run the same exe), type a name and click **Host online**. Send them the 6-character code.
3. They type the code and click **Join with code**.
4. When they appear in the player list, click **Start match** (or press F5). Only the host can start, reset, skip or pick the Seeker.

Up to 4 people can play. **Bots: ON/OFF** can be changed between matches. Someone who joins mid-round plays from the next round. If the host leaves, the game ends for everyone.

**Host on my network** and **Join by IP** skip Unity's servers. They use UDP port 7777, and Windows may ask the host to allow the game through the firewall.

**After changing the game, make a new build and send it again.** Both sides need the same version. If you change what is sent over the network, raise `Version` in `NetProtocol.cs` so old copies are refused with a clear message.

How it works: the host runs the real match (`MatchDirector`), the bots and the doors. Each friend's copy moves its own player, asks the host for catches and doors, and shows what the host reports (`ReplicatedMatch`). The host trusts friends' positions, which is fine for friends but not for public games.

To test alone, run two copies on one PC and start the second with `-profile two`.

To put the Hider and Seeker models back on the bots and friends in the open scene: **Tools > Hide and Seek > Refresh Characters In Open Scene**. It replaces only the models.

To add multiplayer to the open scene again without rebuilding it: **Tools > Hide and Seek > Add Multiplayer To Open Scene**.

## Catch range

`catchRangeMeters` in `Assets/StreamingAssets/hideseek_config.json` sets how close the Seeker must be for a left click to catch (default 2.5, allowed 0.5 to 10). It is read when Play starts and applies to bot Seekers too. To try values live, change **Range** on the `MeleeAttack` component of `Player_Human` during Play, then copy the one you like into the file.

## Debug keys

| Key | Command |
|---|---|
| F1 | Debug panel (frees the cursor) |
| F2 | Multiplayer menu |
| F5 | StartMatch |
| F6 | ResetMatch |
| F7 | SkipHideTimer |
| F8 | SetSeeker (picks the next player each press) |
| F9 | RemoveActor: removes the last bot (simulates a disconnect). To remove a friend, type their id in the F1 panel. |

## Automated

- [ ] Window > General > Test Runner > EditMode > `Game.HideSeek.Tests`. All 25 tests should pass.

## Manual pass (about 5 minutes with quick timers)

**Start and roulette**
- [ ] Press Play. You can walk around freely in warm-up, and the HUD says to press F5.
- [ ] Press F5. "CHOOSING THE SEEKER..." appears. Names cycle in rainbow colours, slow down, and land after about 4.5 s. The chosen name turns gold, and the feed reports "X is the Seeker for round 1".
- [ ] Nobody can move during the roulette.

**Hiding phase (you as Seeker)**
- [ ] Press F8 until you are the Seeker. Your screen is fully black, and you cannot move, look around, or attack.
- [ ] The countdown is visible. Alerts fire at 60/30/10 s if the phase is long enough. The timer turns red at 10 s.
- [ ] The black screen stays when you open F1, alt-tab, or resize the window.
- [ ] Bots run to hiding spots while you are blind.

**Seeking phase**
- [ ] When the timer reaches 0 (or you press F7), the screen clears, "READY OR NOT, HERE I COME!" shows, and you can move.
- [ ] HUD shows HP 9999 / 9999. Jumping off the tower or standing on the red hazard pad lowers it but never ends anything.
- [ ] Put the crosshair on a bot within 2.5 m and left-click. It disappears, and the feed says "first catch". Clicking from farther away, or with the crosshair off the bot, does nothing.
- [ ] A Hider on the hazard pad or falling from the tower is not caught (the feed says "damage ignored").
- [ ] Let the timer run out with Hiders left: "HIDERS WIN".
- [ ] Catch everyone instead: "SEEKER WINS!" appears immediately.

**Rotation**
- [ ] The next round starts automatically. The first Hider caught is the Seeker, with no roulette. The old Seeker is a Hider.
- [ ] A round with zero catches is followed by the roulette.
- [ ] As a Hider, get caught by the bot Seeker. You switch to an orbit camera on a live player; click, 1 and 2 change the target. The round keeps going. At the next round you get your own camera back.

**Disconnects and reset**
- [ ] F9 during the round end, on the player due to seek next: the next round uses the roulette, and that player is not in it.
- [ ] F9 on the Seeker during a round: the round is cancelled and the next Seeker is chosen by roulette.
- [ ] Remove players until 1 is left: the match stops.
- [ ] F6: everything returns to warm-up. Removed players come back, and scores and roles are cleared.

## The house (south side of the arena, east of the Seeker room)

Look at a door or trapdoor within about 2.5 m and press **E**. The HUD shows "[E] Open door" or "[E] Close door". Doors swing away from you. Every door and trapdoor shuts when a new Seeker is chosen and on reset.

**Rooms:** living room (front door, north side), kitchen (back door, east side), bedroom (off the kitchen).

**Secret spots:**
- **Living room west wall** is fake. Walk through it into a closet.
- **Bedroom south wall** is fake. Walk through it into a narrow strip behind it.
- **Trapdoor in the living-room floor**, and a second one in the kitchen floor. They look like the floorboards and lead down stairs to a cellar under the house.
- **Cellar south-east wall** is fake. Walk through it into a hidden nook.

**Checks:**
- [ ] Walk through each fake wall. The walls next to them are solid.
- [ ] Doors: E opens and closes them, they block you when closed, and you can walk through doorways without catching on anything.
- [ ] Trapdoors: stand on a closed one (it's solid). Open it, go down the stairs, close it from below, and come back up.
- [ ] As the Seeker, stand outside a fake wall with a Hider behind it. Swinging does nothing. Step through and the catch works.
- [ ] Bots: as the Seeker, watch them during the hiding phase (F1 > Set Seeker, then fly the spectator around). Most go into secret spots and open doors and trapdoors on the way.

## House play run (2026-12-13)

A scripted Play-mode run checked 35 conditions and all passed, with no console errors. It covered:
- Bots can reach all 6 hiding places in the house.
- You can walk through the fake walls, and the real walls next to them stop you.
- Doors: E opens and closes them, the prompt text updates, and the doorways don't snag.
- Trapdoor: solid while closed, opens with E, and leads down the stairs.
- Every door and trapdoor closes when a round starts.
- All 3 bots hid in secret spots and opened 4 doors or trapdoors on the way.
- Catches don't go through fake walls, and bots can't see through them.
- A bot Seeker opened the doors along its path.

## Last automated play run (2026-12-13)

A scripted Play-mode run through MCP checked 51 conditions, and all 51 passed, with no console errors. It covered every item above except the alt-tab/resize check and the bots' hiding behaviour. Screenshots are in `Docs/Screenshots/`.

## Click-to-catch play run (2026-12-14)

A scripted Play-mode run checked 12 conditions and all passed, with no console errors: catches at 2.3 m and at touching distance, no catch at 2.7 m, with the crosshair off the body, or through a wall, raising the range during Play, a left mouse click through the Input System, Hiders unable to catch, and a bot Seeker still catching.

## Multiplayer run (2026-12-14)

The editor hosted and separate built copies joined, all on one PC, with scripted players. All checks passed with no console errors, both directly and through Unity Relay with a real join code: joining, names, positions, roles, blind Seeker, catches both ways, doors, spectating, round rotation, leaving, rejoining, two friends at once, a crashed friend (removed after 10 s), the host quitting, a wrong code, and the menu buttons. Not covered: two different houses, or a slow connection.

## Game feel run (2026-12-19)

Scripted Play-mode runs in the Medical Plaza checked 31 conditions and all passed, with no console errors, plus the 25 edit-mode tests:
- Seeker 4 m in view: threat 0.89, heartbeat, vignette, view widens. Same Seeker standing still behind you: nothing (no radar). Breath of relief after.
- Caught: heavy shake, world ducked to 35% for 0.45 s, red flash and vignette slam, sting in your ears, spectating starts after 0.7 s, "Watching" card with the name.
- Catching: hitstop, hit tick, sparks, target flash (then cleared), body stays visible 0.3 s, hit sound, no "got you" for the Seeker.
- Bystanders: sparks, and the catch is heard positionally.
- Fall damage (Seeker), swing while blind or on cooldown, E on nothing, crouch, inside a secret wall.
- Screen shake at 0% removes the effects.
Not checked by ear or eye in real play: how strong each effect feels. Tune in `Feedback/FeedbackProfile`.

- [ ] Play a round as a hider and as the Seeker and say what feels too strong or too weak.

## Main menu run (2026-12-19)

The game now starts on `HideSeek_MainMenu` (first in the build list). Checked in play mode and in a build:

- All five screens draw correctly: home with the Seeker and Hider, Pick a map (2 cards with pictures), Multiplayer, Settings, Customize (coming soon). No console errors.
- Solo > Medical Plaza: the map loads, the F2 menu stays closed, bots are on and the round starts (Hiding phase).
- F2 > Main menu: back to the menu with the mouse pointer free.
- Multiplayer > Host on my network > Testing Grounds: the map loads and the game is hosting.
- Friend on the wrong map: a built copy hosted Testing Grounds; the editor joined by IP with Medical Plaza loaded. The host refused with the map name, the friend switched to Testing Grounds and joined again by itself. The host listed the friend.
- Edit-mode tests: 28/28 (3 new ones for the join message).
- Not tested: Host online / Join with code (needs Unity's online services; same code path as by IP), hover feel by a human.

To change the maps in the list: `Assets/HideSeek/UI/MapCatalog.asset`. To remake the menu: Tools > Hide and Seek > Build Main Menu. To add the Main menu button to a map: open it, then Tools > Hide and Seek > Add Main Menu Link To Open Scene.

## Breakable windows run (2026-12-19)

Medical Plaza only (the arena has no windows). All 46 window panes can be smashed with left click by Hiders and the Seeker (not while caught, and not by the Seeker while blind). Openings are now 0.6 m to 2.65 m high, so a player who jumps while holding forward lands on the sill and goes through. Glass is mended at every new round.

Play mode, scripted with real key presses:
- Hider swing breaks a pane; glass sound plays; 220 shards fly.
- Hider climbs out through the broken window (jump + forward) and back in.
- A whole pane still stops the same jump.
- Blind Seeker can't break glass. Seeker swinging at a Hider behind glass breaks the glass and does not catch; the next swing catches through the hole. The Seeker climbs through to chase.
- New round mends all glass.
- Every one of the 46 windows has room for a standing player on the sill and on both sides (Tools: CheckWindowClearance). Four pieces of furniture were slid 0.4 to 0.75 m along their wall to make room.

Two copies (editor host + built friend), by IP:
- Both list the same 46 panes in the same order.
- Friend's break shows on the host. A break from too far away is refused by the host and undone on the friend.
- Host's break shows on the friend, with shards.
- New round mends glass on both. A friend joining later sees panes that were already broken.

Edit-mode tests 28/28. Build starts with no errors.

Not tested: how the jump-through feels to a person; bots don't use windows (they walk the doors as before).

To redo on a map: open it, Tools > Hide and Seek > Make Windows Breakable In Open Scene (safe to run again).

## Spiral Park run (2026-12-19)

New map from Mario's sketch, 90 x 67 m: Tools > Hide and Seek > Build Spiral Park Map (replaces the whole scene). A curved avenue and a street meeting at a traffic-light T; the V-shaped bank (lobby, tellers, offices, staff room, vault, basement, tunnel under the street to a pump house); a fenced park with a pond, a statue you can step inside, a hedge maze with hollow hedges and a cellar; north of the avenue a parking lot with a booth, a gazebo lawn, restrooms with a hidden cupboard, a playground; a back alley with a storm drain. 38 doors, gates and hatches, 10 walk-through walls, 35 hiding spots, 15 breakable windows. Hiders start on the blue pad at the west edge; the Seeker starts in the ranger station (north-east).

Play mode, scripted with real key presses:
- All 35 hiding spots can be reached by bots from the hider pad and from the Seeker room.
- Walk from the hider pad along the sidewalks and roads to the south exit.
- Open park gate A with the use key and walk in. Step inside the statue pedestal.
- Walk the hedge maze to the centre, down the hatch to the cellar, through its secret wall.
- Bank: in through the glass doors, through the manager's secret wall, open the vault gate, down the vault stairs, through the tunnel, up into the pump house, out of its door.
- Break a bank window and climb in. Restroom hidden cupboard. Alley manhole and the drain's secret wall. Out of the Seeker room gate.
- A real round with bots: the Hider bots walk off to hide.

Two copies (editor host + built friend), by IP, on Spiral Park:
- Friend joins; both list the same 15 windows in the same order.
- Host opens a hatch, friend sees it; friend opens the vault gate with the use key, host sees it.
- Round starts on both.

Edit-mode tests 28/28. Build starts with no errors.

Found and fixed during the run: on the bank's turned stairs, the player's square box caught the floor slab, so the vault and pump house openings are longer than the stairs. The garden hatch was moved off the inner hedge.

Not tested: how it feels to a person. Bots don't use windows. Traffic lights are not synced between players, so each PC shows its own cycle.
