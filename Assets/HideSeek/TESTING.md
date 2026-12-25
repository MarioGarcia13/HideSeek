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
2. You open the main menu (Play in Unity, or the same exe), choose **Multiplayer**, type a name and click **HOST**. The lobby opens with a 6-character invite code. **COPY** puts it on the clipboard.
3. They choose **Multiplayer > JOIN WITH CODE**, type the code and appear in the lobby.
4. You click **PICK MAP** and, if you like, **MATCH SETTINGS**. Everyone sees the choice at once.
5. Everyone clicks **READY**. When the last one does and a map is picked, a 5-second countdown starts for all. Anyone can cancel it. At 0 every copy opens the map, and the match starts when all have it open (after 30 seconds it starts without the slow ones, who join in later).

Up to 4 people can play. A match needs two; bots count, so with bots on you can start alone. Someone who joins during a match goes straight to the map and plays from the next round. F2 in the map shows the players and the code; there the host can call everyone **Back to lobby**, where the code, map and settings are kept. If the host leaves, everyone goes back to the main menu.

**HOST ON MY NETWORK** and **JOIN BY IP ADDRESS** skip Unity's servers. They use UDP port 7777, and Windows may ask the host to allow the game through the firewall.

**After changing the game, make a new build and send it again:** Tools > Hide and Seek > **Build Release (Raises The Version)**, then zip `Builds/HideSeek_Multiplayer` (without the `DoNotShip` folder). Both sides need the same version; the host refuses any other and says who must update. A build made any other way keeps the old number, so raise Version in Player Settings yourself. Playing from the editor counts as the last version built. If you change what is sent over the network, also raise `Version` in `NetProtocol.cs`.

How the lobby works: `LobbyManager` (in the main menu scene, kept through map loads) owns the connection. The host's copy keeps the `LobbyState`, which holds the rules for ready, countdown and locking, and sends all of it to everyone on each change. `LobbyUI` only shows it. In the map, `NetSession` runs the match over the same connection. To add a rule to the settings, follow the comment on `MatchRule` in `Core/MatchSettingsData.cs`. Maps come from `Assets/HideSeek/UI/MapCatalog.asset`. To rebuild only the online screens: **Tools > Hide and Seek > Add Lobby To Main Menu**.

How the match works: the host runs the real match (`MatchDirector`), the bots and the doors. Each friend's copy moves its own player, asks the host for catches and doors, and shows what the host reports (`ReplicatedMatch`). The host trusts friends' positions, which is fine for friends but not for public games.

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

- [ ] Window > General > Test Runner > EditMode > `Game.HideSeek.Tests`. All 57 tests should pass.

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

## Toon look, model 1: Hider (2026-12-20)

The Hider uses the new HideSeek/Toon shader with profile ST_Hider. The Seeker and all props are unchanged.

Checked in the editor, in Spiral Park's real lighting:
- Before/after renders from four angles: sunlit, shadow side, 14 m away, face close-up.
- In the gazebo's shade: no rim glow. Brightness measured against the old material: shade 0.192 vs 0.188, sun 0.361 vs 0.356, so hiding in shadow is unchanged.
- Bank lobby (indoors, lamps), hit flash (flash shows and the toon values survive it), next to the old-material Seeker.
- Play mode: both bots, the player's body, the first-person body copy and the first-person arms all carry the profile. No console errors or warnings.
- ToonModel.Apply and the hit-flash path: 0 bytes allocated over 1,000 runs each. Shader is SRP Batcher compatible.
- Edit-mode tests 28/28. Player build of Spiral Park: no errors, and its log shows no shader errors.

Not tested: by a person playing; online with a friend (the look is local only, nothing is sent); the Medical Plaza and arena scenes in play mode (they got the same one-component change).

## Toon look, model 2: Seeker (2026-12-20)

The Seeker uses HideSeek/Toon with profile ST_Seeker. It is a copy of the Hider's values, except saturation 1.05 and the head torch glowing (the palette's lamp cell now has alpha 0, which the shader reads as glow).

Checks:
- Before/after renders, and next to the Hider in sun and from the shadow side. Also in the bank lobby and the gazebo's shade, where the torch reads as a light and there is no rim glow.
- Brightness against the old material: sun 0.320 vs 0.323, shade 0.160 vs 0.173.
- Play mode with a real role switch (PlayerRoleController.SetRole): the player's Seeker body, its first-person copy, the Seeker arms and a Seeker bot all carry ST_Seeker, and the Hider bots keep ST_Hider. No console errors.
- Found and fixed: a model switched off before its Start missed the first-person copy, so ToonModel now collects renderers on every enable (into a kept list).
- 0 bytes allocated over 1,000 Apply, 1,000 flashes and 1,000 off/on switches.
- Edit-mode tests 28/28. Player build: no errors or warnings, no shader errors in its log.

Not tested: by a person playing; online.

## Toon look, model 3: street props (2026-12-20)

The 58 PRP_Street meshes are drawn with M_PropsToon, which the ST_Props profile writes to. All 406 copies in Spiral Park were switched in place (no rebuild). The other maps don't use this set. The street light glass glows (alpha 0 on the props palette's lamp cell).

Checks:
- A row of props with the Hider and Seeker, old vs toon, from the sun side and the shadow side, plus four views around the map.
- Brightness against the old material (5 props): sun side 0.336 vs 0.326, shadow side 0.188 vs 0.185, gazebo shade 0.192 vs 0.196.
- Found and fixed: black blocks on trees, bushes and a dumpster. Faces with a flat palette colour have no usable tangent, and the shader had no fallback for it (the bake did), so it produced NaN, which bloom spread into squares. The shader now uses the same fallback as the bake.
- Found and fixed: SetPass calls went from 96 to 661, because URP drew each prop's outline straight after its body. Outlines now have their own pass tag, drawn by a Render Objects feature in one list: 150. That is 4 calls for every outline. Most of the rest (146 with the prop outlines off) comes from mixing Lit and toon in one frame, and goes down as the world is styled. The outline hull adds about 437k vertices per frame in that view (+21%).
- Play mode: no console errors or warnings. 0 bytes allocated (Apply, flash, off/on). The shader is still SRP Batcher compatible.
- Edit-mode tests 28/28. Player build: no errors or warnings, no shader errors in its log.

Not tested: by a person playing; online; on the Mobile renderer (the feature was added there too, but nothing runs on it).

## Toon look, model 4: outdoor props (2026-12-20)

The 15 PRP_Outdoor meshes (cars, ambulance, tank, fountain, porta-potty, bench, lamp post, tree, hedge, planter, parking stop) now use M_PropsToon with ST_Props, as the street props do. Switched in place: 55 copies in Medical Plaza (the fountain's water keeps its own material) and 60 in Spiral Park. Lamp posts, car lights and the ambulance's lights glow.

Changed for all props: ST_Props Smooth Shading went from 0.6 to 0.25, because the large flat faces showed a smeared dark gradient. The street-prop lineup was checked again at 0.25.

Checks:
- Before/after in both maps (fountain, car park, porta-potties, tank, car lot, pond, playground), and a lineup with the Hider and Seeker from the sun side and the shadow side.
- Brightness against the old material. Outdoor: sun 0.446 vs 0.425, shadow side 0.249 vs 0.233, gazebo shade 0.234 vs 0.226. Street at the new setting: 0.336 / 0.187 / 0.191 vs 0.326 / 0.185 / 0.196.
- SetPass calls: Medical Plaza 99 (old material 73). Spiral Park 150 with both sets, the same as with the street props alone (old material 96). Vertices: +3% in Medical Plaza.
- Play mode in both maps: no console errors or warnings. Edit-mode tests 28/28. Medical Plaza player build: no errors or warnings, and its log is clean.

Not tested: by a person playing; online.

## Toon look, model 5: office props (2026-12-20)

The 23 PRP_Office meshes use M_PropsToon with ST_Props. Switched in place: 233 copies in Medical Plaza and 30 in Spiral Park's bank.

Found and fixed for every toon model: indoors (lit by point lights), the toon look was brighter than the old one. The locked Hider was 7 to 29% brighter, which would make indoor hiders easier to spot. Two changes:
- Point lights now get the same soft form shading as the sun (shader).
- Additional Light Strength is 0.5 on ST_Hider, ST_Seeker and ST_Props, and on M_CharactersToon (it was 1).

Brightness against the old material, in the two ground-floor lobbies and the upstairs lounge, from two sides each:
- Office props: 0.230/0.226, 0.162/0.163, 0.260/0.261, 0.320/0.311, 0.269/0.268.
- Hider: 0.233/0.216, 0.222/0.215, 0.209/0.205, 0.226/0.214, 0.270/0.268, 0.242/0.227 (about +4%).
- One office-prop view (west lobby A) had the camera in a wall and is left out.
- Outdoor readings did not move: Hider 0.355/0.357 sun and 0.192/0.188 shade, Seeker 0.321/0.324 and 0.160/0.173, and the street and outdoor props.

Also checked:
- Before/after of four rooms, and the Hider and Seeker in the same rooms.
- SetPass calls in the east lobby: 108, against 72 with the old material (the mix of Lit and toon). Vertices +8%.
- Play mode: no console errors or warnings. 0 bytes allocated. The shader is still SRP Batcher compatible.
- Edit-mode tests 28/28. Medical Plaza player build: no errors or warnings, and its log is clean.

Not tested: by a person playing; online.

## Toon look, model 6: medical props (2026-12-20)

The 15 PRP_Medical meshes use M_PropsToon with ST_Props. Switched in place: 65 copies in Medical Plaza. The dental chair and surgery lamps glow. All four prop sets are now styled.

Brightness against the old material (5 props, the same 3 rooms from 2 sides each): +5 to +9%.

Known gap: white props indoors read slightly cool, because the toon shadow tone (blue) lights everything the sun doesn't reach. Measured as blue minus red: old about 0.02, toon about 0.09. The locked characters get the same tone indoors. It shows mostly against the walls, which are still the old cream material, and goes away as a mismatch when walls and floors are styled.

SetPass calls with every prop set styled, toon vs old material:
- east lobby: 112 vs 72;
- dental room: 154 vs 106;
- car park: 111 vs 73.
The rise comes from props on the toon shader sitting among walls and floors on Lit. Vertices: +12% in the lobby, +17% in the dental room (outlines).

Play mode: no console errors or warnings. Edit-mode tests 28/28. Medical Plaza player build: no errors or warnings, and its log is clean.

Not tested: by a person playing; online.

## Toon look, model 7: maps (2026-12-20)

Tools > Hide and Seek > Apply Toon Look To Maps switched 66 of the 69 materials in Assets/HideSeek/Materials to the toon shader, with each keeping its own colour (profile ST_World). MP_Glass, MP_Water and MP_HiddenSide are see-through and stay on URP Lit. Backup of the old materials: scratchpad/materials_backup_m7.

New: Neutral Shadow Under Lamps (shader `_LampShadeNeutral`, 1 on every profile). Under lamps the cool shadow tone becomes a grey of the same brightness, so rooms keep their colours. This removes model 6's lavender cast: blue minus red on medical props is now 0.004 to 0.025, below the old material (0.013 to 0.034).

Fairness, measured as Hider brightness minus its surroundings, old vs toon:
- Medical Plaza: lobby 0.183 / 0.186, lounge 0.186 / 0.180, surgery 0.149 / 0.150, fountain 0.219 / 0.236, potties 0.072 / 0.086.
- Arena: 0.143 / 0.164, 0.169 / 0.173, 0.094 / 0.125.
- Spiral Park: 0.110 / 0.092 (south street in sun, the one view where the Hider blends in a little more), 0.255 / 0.269, 0.034 / 0.039, 0.395 / 0.393.
Overall scene brightness changed by 2 to 5%. Hider brightness: outdoors +1 to +3%, indoors 0 to +6%.

SetPass calls, all toon vs all URP Lit:
- east lobby 74 vs 72;
- dental room 112 vs 106;
- Medical Plaza car park 75 vs 73;
- Spiral Park south road 100 vs 96.
With model 6's Lit and toon mix the first three were 112, 154 and 111.

Traffic signals: in play mode the lit lamps glow. On URP Lit they never did, because `_EMISSION` was off.

GC 0 bytes. SRP Batcher compatible. Play mode: no console errors or warnings. Edit-mode tests 28/28. Spiral Park and Medical Plaza player builds: no errors or warnings, and the log is clean.

Not tested: by a person playing; online; the Arena player build.


## High detail pass, model 1: Hider (2026-12-20)

`ArtSource/Scripts/hd.py hider` rebuilt `CHR_Hider` and baked `T_Hider_Normal` and `T_Hider_Mask`. Backup of the old model: scratchpad/hd_backup_m1.

Mesh: 15,994 triangles at LOD0 (was 4,156), 0 n-gons (was 90), 0 non-manifold edges. Unity Mesh LODs in the same mesh: 8,320 and 4,224. Forcing LOD2 in play mode, or raising the LOD threshold, changes what is drawn; at the default, bots within 10 m draw LOD0. Detail UV: 266 px/m, 80% of the surface between 241 and 282.

Fairness, Hider brightness old vs high detail (own pixels, four sides):
- Spiral Park street in sun: 79.0 / 80.1.
- Medical Plaza: sun 79.3 / 80.4, shade 69.2 / 68.7, ground floor 69.7 / 68.6 and 69.8 / 68.5, upper floor 73.3 / 71.1.
All within 3%. Silhouette 2.4% more pixels.

Seeker (same material, no maps): pixel-identical with the detail keyword on and off (0 of 200,000 pixels differ). Head torch still glows; the palette file is unchanged.

First person (Arena, play mode): Hider and Seeker arms, looking down, crouch, jump, catch, use. No console errors or warnings. The arm copies drop their extra LODs (they always draw LOD0); before that fix, a cut copy's LOD1 and LOD2 still held the whole body.

Close-ups checked and fixed: torn lines where joint balls met sleeves (now 7% / 3.5% wider), dashes along the shadow edge (the shadow edge now ignores the detail normal), a seam across the back (Unity now builds tangents from the Detail map, like the bake), ripstop on the shoes, plastic highlights on cloth and skin.

SetPass 62 in the Arena with bots in view, and no console errors. GC 0 bytes. SRP Batcher compatible. Edit-mode tests 28/28. Spiral Park and Medical Plaza player builds: no errors or warnings. Both start to the menu with a clean log.

Not tested: by a person playing; online; a match inside a player build; the Arena player build.

## High detail pass, model 2: Seeker (2026-12-20)

`ArtSource/Scripts/hd.py seeker` rebuilt `CHR_Seeker` and baked `T_Seeker_Normal` and `T_Seeker_Mask`. Backup of the old model and profile: scratchpad/hd_backup_m2.

Mesh: 15,038 triangles at LOD0 (was 4,368), 0 n-gons (was 102), 0 non-manifold edges. Mesh LODs 7,678 and 3,840. The first build had 19,114; `hd.py` now lengthens the edges until a model fits, and holds the Seeker at 15,100 so LOD2 fits too (Unity cannot thin the laces, straps and zip). Detail UV: 252 px/m, 80% of the surface between 225 and 264.

New secondary detail: back yoke seam, zip slider and pull, torch bezel, pouch snap, cargo pockets with flaps, knee-pad straps, boot laces.

Fairness, Seeker brightness old vs high detail (own pixels, four sides):
- Spiral Park street in sun: 54.3 / 55.1.
- Medical Plaza: sun 55.5 / 56.0, shade 58.1 / 57.7, ground floor 53.5 / 52.5 and 54.3 / 53.2, upper floor 49.2 / 47.4 (3.7% darker).
The new mesh with the old settings already reads 47.8 on the upper floor: the new dark parts make 2.8% of it, the shading 0.8%. Silhouette 2.6% more pixels.

Hider unchanged: the current `hd.py` and the locked Model 1 script build the identical Hider mesh (same vertex hash). A run of the locked script rewrote the Hider files by mistake; Unity's import hashes for both maps stayed the same, and the imported mesh (positions, palette UVs, triangles) hashes exactly as before.

Close-ups checked and fixed: a plastic sheen on the jacket (nylon now 0.86), shiny blotches on the boot toes, a glossy headband and mitts, a wavy torn crease at the elbows. The crease came from the baked occlusion, made in the rest pose: in the idle pose the elbow bends and the dark line no longer sits on the real crease. The Seeker now leaves the joints out of its baked occlusion, and joint balls keep the Hider's density.

First person (Arena, play mode): Seeker mitts, cuffs and sleeves in the catch swing and looking down. No console errors or warnings. The arm copy draws one LOD (2,808 triangles).

Play-mode stats in the Arena view match Model 1 exactly (SetPass 96, the same vertex counts). GC 0 bytes with the Seeker profile; SRP Batcher compatible. Edit-mode tests 28/28. Spiral Park and Medical Plaza player builds: 0 errors, 0 warnings. Both start with a clean log.

Not tested: by a person playing; online; a match inside a player build; the Arena player build.

## High detail pass, model 3: street props (2026-12-21)

`ArtSource/Scripts/hd_props.py -- street` rebuilt the 58 props of `PRP_Street`, baked `T_Street_Normal` and `T_Street_Mask` (4096) and exported `PRP_Street_Collision.fbx`, the old low-poly shapes. Backup of the old set, scene and profile: scratchpad/hd_backup_m3.

Mesh: 112,962 triangles (was 33,594), 0 n-gons, 0 non-manifold edges. Every prop is inside its tier at LOD0 (6,000 / 2,000 / 600). Unity thins small closed parts badly, so some LOD1 and LOD2 land over their target (trash can 1,080 / 642 against 1,000 / 500, dumpster LOD2 1,314 inside its 1,500). Atlas density 112 px/m, 80% between 107 and 116.

Spiral Park patched in place: 406 props on `M_StreetToon`, 94 mesh colliders on the low-poly twin. All 58 collision meshes match the old meshes in bounds and triangle count. Saving the scene also wrote Unity's default light component on some lights (no visible change).

Found and fixed:
- First bake used only 21% of the atlas (66 px/m): the margin was scaled with the islands. Faces nobody sees no longer take space.
- The autumn crown had a paint finish and shone like plastic; it is foliage now. Leaves were too faint; the pattern is larger and stronger.
- Bags and paper balls came out smooth; they fold along ridges now. The cone's stripe sank into the cone. The ducks' heads floated clear of their bodies (they did before too).
- Mesh LODs never switched: static batching merges props at full detail. Props with LODs are no longer Batching Static. Pushing the LODs further hid the gazebo's railing up close, so the threshold stays at Unity's 1 pixel.

Performance, Spiral Park in play mode, same editor session, old props / new props:

| View | Vertices | SetPass | Main thread frame |
|---|---|---|---|
| Gazebo | 943k / 1,057k | 32 / 39 | 2.84 / 3.04 ms |
| Bus stop | 504k / 626k | 26 / 36 | 2.84 / 3.12 ms |
| Playground | 601k / 738k | 32 / 39 | 2.89 / 2.78 ms |
| Bank | 625k / 767k | 34 / 50 | 3.15 / 3.16 ms |
| Pond | 948k / 1,191k | 27 / 41 | 2.96 / 3.10 ms |
| Maze | 2,492k / 3,084k | 69 / 83 | 3.36 / 3.53 ms |

GPU time was not measured (the counter reads 0.04 ms in the editor). GC 0 bytes, SRP Batcher compatible, Hider mesh hash unchanged.

Fairness, Hider beside props at seven spots, four sides, old / new: 85.1 / 85.9, 91.9 / 91.7, 77.4 / 77.4, 87.7 / 85.7, 86.6 / 87.3, 65.2 / 65.3, 82.4 / 82.5 (largest change 2.3%). The pixels around the Hider changed by at most 2.6%.

Edit-mode tests 28/28. Spiral Park and Medical Plaza player builds: 0 errors, 0 warnings; the Spiral Park build starts with a clean log.

Not tested: by a person playing; online; a match inside a player build; GPU time.

## High detail pass, model 4: outdoor props (2026-12-21)

`ArtSource/Scripts/hd_props.py -- outdoor` rebuilt the 15 props of `PRP_Outdoor` (cars, ambulance, tank, fountain and its water, porta-potty, bench, lamp post, tree, hedge, planter, parking stop), baked `T_Outdoor_Normal` and `T_Outdoor_Mask` (4096) and exported `PRP_Outdoor_Collision.fbx`, the old low-poly shapes. Backup of the old set, script and both scenes: scratchpad/hd_backup_m4.

Mesh: 62,186 triangles (was 13,908), 0 n-gons, 0 non-manifold edges, every prop inside its tier. New huge tier for props 8 m or longer (tank 9,624, fountain 8,220, water 6,784, against 12,000). Mesh LODs: cars 2,950 / 1,536, ambulance 3,134 / 1,600 (against 3,000 / 1,500), tank 6,210 / 3,136 (against 6,000 / 3,000), all within 7%. Atlas density 108 px/m, 80% between 99 and 111 (street set: 112).

Both maps patched in place: Medical Plaza 55 props on `M_OutdoorToon` (the fountain water keeps `MP_Water`), 37 mesh colliders on the low-poly twin; Spiral Park 60 props, 42 colliders. None of them Batching Static. All 15 collision meshes match the old meshes.

Found and fixed:
- Tank and fountain could not fit 6,000 at any coarseness: 80 modelled masonry joints alone cost about 8,000 triangles. The joints are baked now (pattern "masonry"), and props 8 m or longer get the huge tier.
- The hedge was two boxes and stayed one with lumps added on top (they read as stripes); it is four lumpy masses round a darker core now.
- The tank's star was five cubes; it is a flat five-pointed star.
- First hookup: car LOD1 and LOD2 were up to 28% over (20 wheel nuts per car that Unity cannot thin). One hub cap per wheel instead, cars held at 5,000 at LOD0, fewer skirt bolts on the tank.

Performance, play mode, same editor session, old props / new props (main thread frame is the CPU main-thread frame time):

| View | Vertices | SetPass | Main thread frame |
|---|---|---|---|
| Medical: fountain | 196k / 299k | 24 / 31 | 1.39 / 1.52 ms |
| Medical: tank | 470k / 611k | 32 / 36 | 1.45 / 1.54 ms |
| Medical: parking | 178k / 316k | 25 / 29 | 1.32 / 1.36 ms |
| Medical: long | 2,512k / 2,822k | 70 / 77 | 2.28 / 2.46 ms |
| Park: parking | 825k / 1,169k | 33 / 33 | 1.36 / 1.44 ms |
| Park: second lot | 1,426k / 1,621k | 57 / 57 | 1.49 / 1.53 ms |
| Park: gazebo | 1,057k / 1,357k | 39 / 39 | 1.40 / 1.39 ms |
| Park: long | 3,084k / 3,449k | 83 / 85 | 1.92 / 1.98 ms |

Medical Plaza's extra SetPass calls are the second prop material (`M_OutdoorToon` beside `M_PropsToon`). GPU time not measured. GC 0 bytes, SRP Batcher compatible, Hider mesh hash unchanged.

Fairness, Hider beside outdoor props at seven spots per map, four sides, old / new. Medical Plaza: 79.2 / 79.2, 77.0 / 77.3, 69.7 / 69.7, 59.1 / 59.6, 62.9 / 62.8, 53.6 / 53.6, 79.4 / 79.3. Spiral Park: 102.3 / 100.8, 104.6 / 103.4, 79.4 / 78.3, 77.4 / 77.4, 77.4 / 77.4, 62.5 / 62.5, 114.4 / 114.2. Largest change 1.5%. Around the Hider: within 2.5% everywhere except beside the parked cars in Spiral Park, 4 to 5% darker (117.0 / 111.0, 132.7 / 127.0). The new meshes with the old material read 111.8 there, so 0.7% is the shading and the rest the new dark trim (wheel-arch lips, hub caps, door lines).

Edit-mode tests 28/28. Medical Plaza and Spiral Park player builds: 0 errors, 0 warnings; the Medical Plaza build starts with a clean log.

Not tested: by a person playing; online; a match inside a player build; GPU time.

## High detail pass, model 5: office props (2026-12-21)

`ArtSource/Scripts/hd_props.py -- office` rebuilt the 23 props of `PRP_Office` (desk, office chair, waiting chairs, sofa, coffee table, bookshelf, filing cabinet, reception, plant, whiteboard, conference table, three paintings, diploma, toilet, sink, water cooler, justice scales, storage shelf, box stack, lockers, toy table), baked `T_Office_Normal` and `T_Office_Mask` (2048) and exported `PRP_Office_Collision.fbx`, the old low-poly shapes. Backup of the old set and both scenes: scratchpad/hd_backup_m5.

Mesh: 30,760 triangles (was 12,672), 0 n-gons, 0 non-manifold edges, every prop inside its tier (the bookshelf, 85 separate books, in the large tier). Mesh LODs all within 2.4% of 1,000 / 500 (lockers 1,020, toilet 1,024 / 512). Atlas density 143 px/m, 80% between 138 and 144.

Both maps patched in place: Medical Plaza 233 props on `M_OfficeToon`, 63 mesh colliders on the low-poly twin; Spiral Park 30 props, 8 colliders. None of them Batching Static. All 23 collision meshes match the old meshes.

Found and fixed:
- First hookup: sofa, plant, justice scales and water cooler LOD2 up to 25% over (tufting buttons, leaves, scale chains). Their LOD0 is held lower (`BUDGET`), and the scales lost two pan collars.
- The waiting chairs' end armrests stuck out past the bench; moved in.
- The toilet's seat lid was a flat board; it is round like the bowl now.

Performance, play mode, one session, office props swapped old / new in place at each view (main thread frame is the CPU main-thread frame time):

| View | Vertices | SetPass | Main thread frame |
|---|---|---|---|
| Medical: waiting room | 1,342k / 1,359k | 51 / 51 | 1.54 / 1.54 ms |
| Medical: office upstairs | 1,574k / 1,664k | 73 / 77 | 1.82 / 1.83 ms |
| Medical: lounge | 1,211k / 1,121k | 58 / 62 | 1.49 / 1.51 ms |
| Medical: corridor | 2,683k / 2,778k | 79 / 83 | 2.09 / 2.12 ms |
| Park: bank office | 825k / 812k | 42 / 45 | 1.30 / 1.35 ms |
| Park: bank bookshelf | 2,114k / 2,144k | 53 / 55 | 1.32 / 1.41 ms |
| Park: restroom | 1,896k / 1,911k | 44 / 46 | 1.41 / 1.43 ms |
| Park: basement storage | 2,939k / 2,952k | 78 / 76 | 1.60 / 1.61 ms |

Swapping back to new a second time gave 1.30 to 1.60 ms at the same views, so the differences are within noise. Extra SetPass calls are the office set's own material (`M_OfficeToon` beside `M_PropsToon`). Vertices drop in some views because the new props have Mesh LODs and the old ones had none. GPU time not measured. GC 0 bytes, SRP Batcher compatible, Hider mesh hash unchanged.

Fairness, Hider beside office props at 9 spots in Medical Plaza and 5 in Spiral Park, four sides, old / new. Medical Plaza: 100.3 / 100.1, 110.9 / 109.6, 81.4 / 81.6, 109.5 / 109.5, 77.2 / 77.8, 81.7 / 81.7, 105.5 / 105.5, 77.1 / 74.6, 56.9 / 56.9. Spiral Park: 68.5 / 68.5, 75.8 / 75.8, 70.3 / 70.3, 88.7 / 89.5, 62.1 / 62.0. Within 1.2% at 13 spots; beside one potted plant the Hider is 3.2% darker. The new meshes with the old material read 74.7 there, so that is the new leaves' shadow, not the shading. Around the Hider: within 1% everywhere except that plant, 6% brighter (94.8 / 100.5).

Edit-mode tests 28/28. Medical Plaza and Spiral Park player builds: 0 errors, 0 warnings; the Medical Plaza build starts with a clean log.

Not tested: by a person playing; online; a match inside a player build; GPU time.

## High detail pass, model 6: medical props (2026-12-21)

`ArtSource/Scripts/hd_props.py -- medical` rebuilt the 15 props of `PRP_Medical` (dental chair, exam table, chiropractic table, surgery table, surgery lamp, IV stand, hospital bed, medicine cabinet, sink counter, X-ray screen, skeleton, big tooth, eye chart, braces sign, screen divider), baked `T_Medical_Normal` and `T_Medical_Mask` (2048) and exported `PRP_Medical_Collision.fbx`, the old low-poly shapes. Backup of the old set, both scenes and the old script: scratchpad/hd_backup_m6.

Mesh: 31,668 triangles (was 9,292, with 134 n-gons), 0 n-gons, 0 non-manifold edges, every prop inside its tier (dental chair large by size; skeleton, 40 separate bones, and the big tooth, a statue on a plinth, in the large tier). Mesh LODs within 2.4% of their targets (surgery table 1,024 / 510, screen divider 932 / 512; the rest under). Atlas density 175 px/m, 80% between 165 and 179.

Medical Plaza patched in place: 65 props on `M_MedicalToon`, 37 mesh colliders on the low-poly twin, none Batching Static. Spiral Park has no medical props and is unchanged. All 15 collision meshes match the old meshes.

Found and fixed:
- First pass over budget: the surgery lamp's two lens bezels, the cabinet's 12 bottle caps and a 6-point pleat were too costly; removed or coarsened. The big tooth counts as a landmark.
- The skeleton's first curved ribs drooped too far and read as springs; flatter now, ending at the breastbone.
- Sink, cabinet, lamp and X-ray screen LODs were 11 to 53% over. Lowering LOD0 alone stalled (small closed parts); dropping the tap bases, aerator, drain cap, lamp knuckles, handle balls and four small hinges (one long hinge per door) and holding LOD0 lower (`BUDGET`) brought every LOD within 2.4%.

Performance, play mode, one session, medical props swapped old / new in place at each view (main thread frame is the CPU main-thread frame time):

| View | Vertices | SetPass | Main thread frame |
|---|---|---|---|
| Sink counter, ground floor | 629k / 704k | 42 / 42 | 1.59 / 1.63 ms |
| Medicine cabinet, upstairs | 746k / 816k | 49 / 51 | 1.66 / 1.67 ms |
| Skeleton, basement | 521k / 572k | 36 / 36 | 1.48 / 1.44 ms |
| Surgery table | 676k / 773k | 35 / 37 | 1.56 / 1.52 ms |
| Screen divider | 1,709k / 1,869k | 71 / 71 | 2.05 / 2.04 ms |

Swapping back to new a second time gave 1.44 to 2.10 ms at the same views, so the differences are within noise. Extra SetPass calls are the medical set's own material. GPU time not measured. GC 0 bytes, SRP Batcher compatible (`M_MedicalToon` code 0), Hider mesh hash unchanged.

Fairness, Hider beside medical props at 12 spots in Medical Plaza, four sides, old / new: 73.2 / 72.6, 64.7 / 66.2, 93.6 / 92.4, 63.2 / 63.2, 67.2 / 67.1, 71.1 / 73.9, 78.3 / 78.8, 68.0 / 68.1, 77.5 / 77.5, 68.5 / 68.6, 70.1 / 70.0, 63.1 / 63.2. Within 1.3% at 10 spots; 2.3% brighter beside the big tooth and 3.9% beside the screen divider. With the divider drawn only as a shadow the divider spot reads 64.3 / 64.2: the difference is the new curtain in front of the camera, not light on the Hider. Around the Hider within 0.8% except beside the divider (3.5%, same cause).

Edit-mode tests 28/28. Medical Plaza and Spiral Park player builds: 0 errors, 0 warnings; the Medical Plaza build starts with a clean log (37 lines).

Not tested: by a person playing; online; a match inside a player build; GPU time.

## High detail pass, model 7: maps (2026-12-21)

Map pieces (Unity's cube scaled to size) in Medical Plaza (1,455), Spiral Park (556) and the Arena (85) are now rounded boxes, one per size (748 sizes in `ENV_MapBoxes.asset`, 108 triangles each: edges rounded 2.5 cm in two segments). Glass keeps the plain cube. 50 map materials have tiling surface detail in 15 families (`ST_Map<Family>`, `T_Map<Family>_Normal` / `_Mask`, 1024 px over 4 m = 256 px/m), laid on in world space by the toon shader's new `_DETAIL_WORLD` mode (doors in object space). Backup of the shader, profiles, materials and the three scenes: scratchpad/hd_backup_m7.

Scenes: only the 2,096 mesh references changed (git diff shows no other line). BoxColliders keep their own size, so every collision is unchanged.

Found and fixed:
- Unity's cube has no UV7, and the toon shader reads its smoothed normal from UV7: the old map pieces were shaded with whatever the GPU bound there. The rounded boxes carry zeros ("use the vertex normal"). A cube given zeros renders the same as the rounded box (mean difference -0.03 of 255); the plain cube was 5.9 darker on the test wall.
- Asphalt came out nearly flat and the roof read as bricks in the first bake; both redrawn.
- The boxes were first named `MAP_`, which is the menu-picture prefix; moved to `Art/Models/Environment/ENV_MapBoxes.asset` (scene references kept).

Fairness, Hider beside each surface family, four sides, new / old. Medical Plaza (brick east, brick west, plaster, corridor, tile, wood, carpet, grass, terrace, asphalt, tunnel): 100.1 / 100.6, 106.6 / 107.4, 100.3 / 100.8, 61.9 / 61.9, 61.6 / 61.6, 109.9 / 109.9, 79.5 / 80.6, 54.4 / 54.9, 79.5 / 79.5, 54.2 / 54.4, 69.7 / 70.0. Spiral Park (brick, bank wall, stone, hedge, sidewalk, marble, gravel, grass, asphalt, concrete, carpet): 52.7 / 53.2, 80.1 / 80.1, 78.4 / 78.4, 70.0 / 69.7, 66.7 / 66.7, 47.2 / 47.2, 79.4 / 79.4, 77.4 / 77.4, 77.4 / 77.4, 113.5 / 110.0, 55.0 / 55.0. Within 1.4% at 21 of 22 spots; at the concrete spot (in the open on grass) the Hider is 3.2% brighter, and the same with the new shapes and the old flat surfaces (109.9), so it comes from the rounded shapes, most likely a shadow edge moved by the rounding. Around the Hider: within 2.5% in Medical Plaza, within 4% in Spiral Park (beside the brick pump house 76.3 / 73.4: the wall itself now has brick texture).

Performance, play mode, each map loaded old, then new, then new again (static batching merges the map at load, so the meshes cannot be swapped during play). Main thread frame (CPU):

| View | Vertices | SetPass | Main thread frame |
|---|---|---|---|
| Medical: brick | 743k / 857k | 43 / 51 | 1.41 / 1.57 ms |
| Medical: corridor | 519k / 595k | 41 / 52 | 1.34 / 1.61 ms |
| Medical: tile, upstairs | 2,551k / 2,810k | 82 / 91 | 1.99 / 2.18 ms |
| Medical: wood, upstairs | 1,873k / 2,122k | 63 / 73 | 1.68 / 1.90 ms |
| Medical: carpet | 385k / 433k | 35 / 44 | 1.28 / 1.53 ms |
| Medical: grass | 2,901k / 3,264k | 105 / 114 | 2.12 / 2.33 ms |
| Medical: street | 1,694k / 1,822k | 57 / 66 | 1.60 / 1.83 ms |
| Medical: west brick | 2,329k / 2,527k | 76 / 84 | 1.76 / 2.02 ms |
| Park: pump house | 2,987k / 3,092k | 81 / 92 | 1.65 / 1.72 ms |
| Park: bank | 1,838k / 1,922k | 57 / 63 | 1.48 / 1.51 ms |
| Park: pond | 2,999k / 3,077k | 69 / 74 | 1.59 / 1.61 ms |
| Park: hedge | 2,049k / 2,091k | 43 / 53 | 1.30 / 1.41 ms |
| Park: sidewalk | 2,394k / 2,490k | 63 / 72 | 1.58 / 1.66 ms |
| Park: lawn | 2,153k / 2,238k | 70 / 77 | 1.48 / 1.55 ms |

The second new run matched the first within 0.05 ms, so the cost is real: up to 0.27 ms of main-thread time in Medical Plaza, up to 0.13 ms in Spiral Park, from more vertices to batch and cull and from the extra shader variant (detail and plain map materials). GPU time not measured. GC 0 bytes, SRP Batcher compatible (`MP_BrickEast`, `MP_Door`: code 0), character models untouched.

Edit-mode tests 28/28. Medical Plaza and Spiral Park player builds: 0 errors, 0 warnings; the Medical Plaza build starts with a clean log (37 lines).

Not tested: by a person playing; online; a match inside a player build; GPU time; a door or trapdoor swinging (doors use object space, trapdoors world space: a trapdoor's surface slides while it opens).

## Lobby, Hider shove and bhop stamina (2026-12-21)

**Lobby.** Main menu wording: Create lobby, Lobby on my network, Join lobby. After the map loads, a host or friend in a session sees the lobby until the host presses Start: a full-screen cover hides the map, the title reads LOBBY, the player list shows people only (bots are the Bots button), marked (host) and (you), and there is no Back to game button. F2 and any close request are refused while in the lobby, and player input stays blocked. A friend sees "In the lobby. Waiting for the host to start..." and IN LOBBY. Start closes it for everyone (cover included). Pressing Start alone with bots off says why it did not start. A friend joining a match already running skips the lobby, as before. Patch tool: Tools > Hide and Seek > Add Lobby And Stamina Bar To Open Scene (run on all three maps and the main menu).

**Shove.** A Hider's left click on another Hider within the catch range (catchRangeMeters, 2.5 m) shoves them straight away from the clicker. Strength: hiderPushSpeedMetersPerSecond in hideseek_config.json (default 6, allowed 0 to 30; 0 turns it off). The host checks roles (both Hiders, neither caught) and distance (range + 1.5 m lag allowance); the shoved player's own PC moves them. Network protocol version 6 (older builds are refused). Seekers cannot shove or be shoved; the Seeker's click still only catches. Measured: 0.92 m slide for a person, 1.13 m for a bot Hider.

**Bhop stamina.** On the movement settings asset (Assets/Settings/Movement/CS2_Default, Bhop Stamina header): speed gained by air strafing above running speed (250) drains the bar (a full bar = 250 u/s gained); an optional cost per jump (0 by default); when empty, the player is held to walking speed (130 u/s) for 1 s (adjustable), then the bar refills at 0.35/s after 0.75 s without strafing gains. (Since 2026-12-24, keeping bhop speed also drains it: see the last section.) Plain hopping at running speed costs nothing. The bar sits under the crosshair, shows while not full, turns orange below 30% and red while exhausted, and fades 1.2 s after filling. A teleport (new round) refills it.

Two-player test (editor host + built friend, Medical Plaza, same PC): 21 of 22 checks passed. Lobby on both sides, names, refusing to close, Start closing both lobbies, friend shoves host 0.92 m away, host shoves friend 0.92 m, nothing beyond 2.5 m, host shoves a bot Hider 1.13 m, the Seeker cannot be shoved, the stamina bar half/empty/red/exhausted for 1 s. The miss was the test reading the refilled bar 0.5 s into its fade (alpha 0.10, fill 1.00). Edit-mode tests 32/32 (4 new: hopping at running speed costs nothing; strafing empties the bar in 2.67 s of perfect strafing, peak 500 u/s, then walking speed for exactly 1 s and a full refill; stamina off never limits; a 6 m/s shove slides 0.92 m and stays on the ground). Console clean.

Found and fixed: Medical Plaza's Ground_7 is zero thick (scale x 0); its rounded box from model 7 divided by zero, so its vertices were NaN and the editor logged "Invalid AABB" every frame (the released build-2026-12-21-maps has this; the piece is invisible either way). The box builder now divides by at least 1 mm; all 749 boxes checked valid.

Not tested: online through a join code (direct IP only), a person playing, the main menu path into a lobby in a full build, two friends at once.

## Models remade to the art pipeline rules (2026-12-24)

Sections above this one use the old names. `PRP_<Set>.fbx` is now one GLB per prop in `Assets/Models/<Category>/`, `CHR_Hider` is `Character_Hider_01`, and materials are `Material_Theme_Letter` (`M_PropsToon` and the like are gone). Names, pipeline and budgets: `ArtSource/README.md`.

**Audit.** No model passed `check_model.py` as it was (names, origins, sets of props in one FBX, 800 triangles). All 111 props were rebuilt from the same scripts, the two characters renamed and set on the ground, and 79 materials renamed with their GUIDs kept.

**Files** (`ArtSource/Scripts/check_glb.py`, which opens every exported file again and runs `check_model.py` on it): 159 files: 111 props and 48 collision shapes, no unexpected failures. The 82 small props pass the script as it is. The other 29 props are large (3 m3 or more, or 8 m or longer): they pass everything but the 800-triangle limit and keep the Style Bible's budgets, 1,326 to 9,624 triangles. 17 collision shapes pass; the other 31 fail only the origin test, because they share their model's origin so the two line up.

**In Unity.** All 111 import at the size in the manifest, origin at the bottom centre, with LODs. Compared with the maps before the change:

| | Medical Plaza | Spiral Park | Arena |
|---|---|---|---|
| Colliders compared | 1,349 | 707 | 95 |
| Largest difference | 0.1 mm | 0.4 mm | 0 |
| Props, moved over 3 cm | 354, none | 496, none | - |
| Prop triangles before | 618,154 | 748,580 | - |
| Prop triangles after | 398,726 | 518,466 | - |

- 131 pairs of before and after pictures, looked at side by side. Mean brightness change -0.12% (Medical Plaza) and -0.09% (Spiral Park); largest -2.4% (the wooden gate). Smallest details are gone: some bolts, flowers in the planters.
- Characters: 13 of 13 animations find all their bones. No missing mesh, material, collider or script in the four scenes.
- Building each scene from its menu works. Rooms are now fitted with the collision box instead of the visible mesh: the plaza builder had been dropping and moving furniture since the high detail pass made props a few cm larger. A rebuilt plaza matches the scene except for 6 props, 0.4 to 0.75 m away; Spiral Park matches fully. The scenes in the project were patched in place, not rebuilt.

**Exceptions to the rules:** large props over 800 triangles; characters (15,994 and 15,038 triangles, centre up to 2.1 cm off because of the pose); 31 collision shapes, as above; `ENV_MapBoxes` is generated inside Unity, never exported, and keeps its names.

Edit-mode tests 32/32, no compiler warnings. Full Windows build: 0 errors, 2 warnings that come from building on the command line, not signed in to Unity (the project ID and the online services file match the released build). The build starts with a clean log (37 lines) and shows Spiral Park, the characters and the first-person arms correctly.

Not tested: by a person playing; online; frame time (fewer triangles, the same number of objects and materials).

## Version check when joining (2026-12-24)

A friend can only join with exactly the host's game version (Player Settings > Version, now 0.2.0). Otherwise the friend sees, in the multiplayer menu, "You need to update the game" or, when the host is the older one, "The host needs to update the game", with both versions. The host writes the message, so builds released before this one show it too. A new copy joining one of those old hosts corrects the old host's answer, which blamed the friend.

Also fixed: online, the host opened only 3 connections, so with a full lobby Unity Relay cut off the next friend before the host could answer. They saw a raw network message instead of "The game is full" or the update message. The host now opens 4 more connections, used only to answer. Raw network messages are no longer shown at all.

Tested with real builds on one PC, online through join codes:
- Lobby full, 5 tries each: the released 2026-12-24 build, a 0.1.9 copy and a 0.3.0 copy were refused 15 of 15 times with the right message. A fourth friend with the right version saw "The game is full." Before the fix, 8 of 24 tries lost the message.
- 0.2.0 joining a host on the released build: refused 8 of 8 times, told the host must update.
- Same version: joins, also when the friend first loads another map. Friends are told at once when the host quits.
- After shortening the text, the final build again: 6 of 6 refusals right, same version joins. Edit-mode tests 41/41 (9 new).

The 0.1.9 and 0.3.0 copies were the 0.2.0 build with only its version number changed.

Known, not new: when the host quits with two or more friends in the lobby, its log gets a NullReferenceException from `HostReplicator.Broadcast`. The game is closing and the friends are still told. (Fixed with the lobby below.)

Not tested: two different houses; joining by IP address with different versions (same check); a person playing.

## Lobby before the map (2026-12-24)

Players now meet in a lobby in the main menu, and only then load the map. How to use it: "Playing with a friend" above. The host no longer picks a map before hosting, and Start match and Bots left the F2 menu, because the lobby does both. Copies from before this change cannot join and are told to update. Released as version 0.3.0.

Tested with real builds on one PC, online through invite codes, with a script pressing the game's own buttons and reading what every copy shows:
- Four players: names, ready lights, settings, map name and picture were the same on all four. Only the host has MATCH SETTINGS and PICK MAP. Everyone ready without a map does not start. A friend cancelled the countdown and nobody loaded; ready again started it from 5. All four opened Spiral Park, and with the hiding time set to 0:30 it took 30 s. Back to lobby kept the code and map; a second match on Testing Grounds worked.
- Edge cases, 35 of 35: wrong code, two players with one name, a newcomer stopping the countdown, a late joiner, a friend leaving, a friend's game being killed, the host closing the lobby, hosting again, cancelling while the code is fetched, solo, hosting from the F2 menu, alone with bots off.
- Fifth player: "The game is full." The released 0.2.0 build joining 0.3.0: told to update.
- By IP address (the editor hosting, a build joining): joins, and is refused with another version.
- The released 0.3.0 zip, unzipped: the four-player run 41 of 41 checks, the full lobby and old version 18 of 18.
- Edit-mode tests 52/52. No missing scripts or empty references in the four scenes. No errors in the console.

Also fixed: the exception in the host's log when the host quits with friends (checked twice with three friends, once with a friend as Seeker).

Not tested: two different houses; a person playing; a PC that takes very long to open a map.

## Caught players stay visible, and free bhop speed (2026-12-24)

**Caught players.** Each bot and friend body kept a saved list of what to hide. Renaming the character models (0.2.0) emptied that list in all three maps, so caught players stayed on screen. The same error skipped a round after a catch and drew a random Seeker instead of the first caught player. A body now finds its own model, so there is no list to break.

**Bhop.** Holding only jump (or jump and W) kept strafing speed forever while the stamina bar refilled. Now being faster than running speed in the air drains the bar: a full bar lasts 3 s (Stamina Hold Seconds on the movement settings asset). It never refills before the player is back at running speed. Strafing costs what it did before; a tick costs either the gain or the time, whichever is more. Hopping at running speed is still free. A Hider shoved while in the air above running speed also loses a little.

Tested with the same script on the released 0.3.0 and on a build with the fixes, on one PC:

| | 0.3.0 | Fixed |
|---|---|---|
| Caught friend, seen by host, Seeker and a late joiner | visible | gone |
| Caught host, seen by three friends | visible | gone |
| Caught bot, solo | visible | gone |
| Next round | round 2 skipped, random Seeker | round 2, first caught seeks, everyone visible |
| Strafe to 310 u/s, then only jump | 311 u/s for all 6 s, bar refills to full | walking speed after 2.2 s, bar never rises before that |

Released as version 0.4.0. The unzipped release: four-player lobby 41 of 41 checks, catching online 27 of 27, solo 18 of 18, no exceptions in any log. Edit-mode tests 57/57 (5 new: every bot and friend body in each map disappears and comes back; coasting with and without W).

Not tested: a person playing; two houses.


## Ten picture features on every map (2026-12-25)

Every map must have these. `MapVisualsTests` opens every scene in `Assets/HideSeek/Scenes` except the main menu and fails if one is missing, so a new map is checked by itself.

| Feature | What it is here |
|---|---|
| 1 Displacement mapping | Hedges, stone edging and sand are really uneven near the camera (shader HideSeek/Toon Displaced). Other surfaces get depth from their height map (relief). |
| 2 Instanced foliage | Grass, clover, daisies and poppies, 9 to 17 cm at normal size: nobody can hide in them. |
| 3 Procedural architecture | Plinths, pilasters, cornices, window and door surrounds and arches fitted to the walls by rule; the skyline has windows and setbacks. |
| 4 Procedural textures | Colour patches, streaks, moss, puddles and the sky's clouds come from noise in the shaders. |
| 5 Image-based lighting | Reflection probes and ambient light photographed from the map and its sky. |
| 6 Soft shadows | Sun, plus the three nearest lamps. |
| 7 Planar reflection | Water, puddles and polished floors. One mirror picture at half size, for the nearest surface. |
| 8 Flow map + particles | Fountain, pond and a new pool in the Testing Grounds; leaves ride the same current. Spray, mist, pollen. |
| 9 Volumetric lighting | Faint sun shafts and a glow round lamps. The blinded Seeker's camera gets none. |
| 10 Emissive + bloom | Lamps, signals, lit windows. |

**Adding them to a map:** open it, Tools > Hide and Seek > Add Map Visuals To Open Scene. It can be run again at any time. A new map first needs a plan in `PlanFor` (HideSeekArenaBuilder.Visuals.cs). The three map builders end with this step. Afterwards: Retake Map Previews.

Nothing it adds has a collider (also tested), so hiding, catching and bots work as before.

Tested on a build, on one PC:
- Edit-mode tests 64/64 (7 new).
- Online: four-player run 41/41, catching 27/27. Solo 18/18. No exceptions in any log. The first run found one in the mirror while the Seeker is blinded; fixed.
- The blinded Seeker's screen is fully black.
- Average frame time at 1920x1080 on an RX 7900 XT, 0.4.0 to new: Medical Plaza 1.5-2.0 to 3.3-3.9 ms, Spiral Park 1.1-1.5 to 2.4-3.1 ms, Testing Grounds 0.9 to 2.0-2.1 ms.

Known, also in 0.4.0: when hiding starts online, a player's camera can be inside another player's head for a moment (about 0.2 s of dark picture).

Released as version 0.5.0. The unzipped release: four-player lobby 41 of 41 checks, catching online 27 of 27, solo 18 of 18, no exceptions in any log.

Not tested: a weaker PC (the map drawing takes about twice as long as before); a person playing. Online copies must all be the same version, as always.
