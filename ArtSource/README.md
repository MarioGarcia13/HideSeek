# Hide and Seek: 3D model files

Blender files live here. Only finished exports go into Unity's `Assets` folder, so Unity never tries to import works in progress.

| What | Where |
|---|---|
| Blender files (`.blend`) | `ArtSource/Characters`, `Props` or `Environment` |
| Animations (`.blend`) | `ArtSource/Animations` |
| Reference pictures | `ArtSource/References` |
| Preview renders | `ArtSource/Previews` |
| Blender scripts | `ArtSource/Scripts` |
| Exported models (`.fbx`) | `Assets/HideSeek/Art/Models/` + the same category |
| Exported animations, animator | `Assets/HideSeek/Art/Animations` |
| Textures | `Assets/HideSeek/Art/Textures` |
| Unity materials | `Assets/HideSeek/Art/Materials` |
| Shaders | `Assets/HideSeek/Art/Shaders` |
| Toon look profiles | `Assets/HideSeek/Art/Styles` |
| Ready-to-place prefabs | `Assets/HideSeek/Art/Prefabs` |

**Categories:** Characters = players and bots. Props = things that can be moved or placed, like a lamp or crate. Environment = parts of the building or map, like walls and doors.

`Sounds/` holds the uncut Mirelo recordings (take 2 replaces some of take 1). `Scripts/sounds.py` cuts and levels them. `Scripts/feel_sounds.py` synthesises the six game-feel sounds (heartbeat, catch hit, denied, breath, cloth, hurt) straight into the Audio folder. The finished files are in `Assets/HideSeek/Audio`, which has its own README.

`Scripts/glass_sounds.py` synthesises the window-breaking sound (`SFX_GlassBreak_01`, `_02`) into the Audio folder.

`Scripts/ui_art.py` draws the main menu's cartoon UI pieces (button, panel, shadow, jagged divider, stripes, floor shadow) into `Assets/HideSeek/UI/Art`. Run it again after changing a shape, then use Tools > Hide and Seek > Build Main Menu. The map pictures in `Assets/HideSeek/UI/MapPreviews` are photographed from each map by that same menu item.

## Names

`Prefix_Name_Variant`, with no spaces. Use the same name in every folder.

| Prefix | For | Example |
|---|---|---|
| `CHR_` | Characters | `CHR_Hider.blend` and `CHR_Hider.fbx` |
| `PRP_` | Props | `PRP_Crate_Large.fbx` |
| `ENV_` | Environment | `ENV_Door_Front.fbx` |
| `ANM_` | Animations | `ANM_Characters.blend` |
| `PF_` | Prefabs | `PF_Character.prefab` |
| `T_` | Textures | `T_Crate_Large_BaseColor.png` |
| `UI_` | Menu pieces | `UI_Button.png` |
| `MAP_` | Map pictures for the menu | `MAP_MedicalPlaza.png` |
| `M_` | Materials | `M_Wood.mat` |
| `ST_` | Toon look profiles, one per model | `ST_Hider.asset` |

## Rules

- One model (or one matching set) per `.blend` file.
- Real-world size: 1 Blender unit = 1 metre = 1 Unity unit.
- Origin at the bottom centre, so models sit on the floor. Doors and hatches have it at the hinge.
- Apply scale and rotation before exporting.
- Don't make `_v2` or `_final` copies. Blender keeps the previous save as `.blend1`.
- Existing game objects are swapped only after Mario approves the model.

## Exporting to Unity

1. Save the `.blend` file in its category folder.
2. In Blender's Scripting tab, open `ArtSource/Scripts/export_to_unity.py` and click Run. It writes the FBX to the matching Unity folder.
3. In Unity's import settings:
   - **Characters:** tick **Bake Axis Conversion** and **Preserve Hierarchy**, and set Rig > Animation Type to Generic.
   - **Props:** leave **Bake Axis Conversion** off, tick **Read/Write**, and set Materials and Animation to none. Without Read/Write, players walk through the prop in a built game.

Models face Blender's front view (-Y). The script turns them so they face forward in Unity. Lights, camera and floor live in a `_Preview` collection and aren't exported.

Don't use Humanoid for these characters. It was tried, and it bent the feet away from the Blender poses.

## Characters

- About 1.8 m tall, like the player's box in the game. Keep every character close to that so hiding stays fair.
- Colours come from one shared picture, `T_Characters_Palette.png`, and one material, `M_Characters`.
- Both have exactly the same skeleton, so they share one set of animations. Keep bone names, positions and parents the same in any new character. The exporter names the skeleton `Rig` in every FBX for this reason.
- `PF_Character` holds both models. `CharacterModel.cs` shows the one for the player's role and picks the animation from how they move.

## Animations

All in `ArtSource/Animations/ANM_Characters.blend`, 30 frames per second. Each action becomes a clip with the same name: `Idle`, `Walk`, `Run`, `CrouchIdle`, `CrouchWalk`, `Air`, `Catch`. The `FP_` ones (`FP_Idle`, `FP_Walk`, `FP_Run`, `FP_Air`, `FP_Catch`, `FP_Use`) move the player's own hands in first person, through `AC_FirstPersonArms`.

To change one: pick the action in Blender's Action Editor, edit, save, run `export_to_unity.py`. Unity updates by itself if the name and length stay the same. A new action also has to be added to the clip list in the FBX's import settings and to `AC_Character`. Walk and run are drawn on the spot, so the game does the moving.

## Props

- Four sets, one `.blend` and one FBX each. Every object inside is its own mesh, named `PRP_Thing`.
- All props use one palette picture, `T_Props_Palette.png`, and one material, `M_Props`.
- Wall pieces (pictures, whiteboard, X-ray screen, eye chart) have their origin at the back. The surgery lamp's origin is at the ceiling.
- `props.py` and `pb.py` in `ArtSource/Scripts` are the scripts that modelled them (they run after `kit.py`). Running them again overwrites the three `.blend` files, including changes made by hand.
- `street.py` modelled `PRP_Street` (it borrows the helpers from `kit.py` and the top of `props.py`). Run it headless: `blender.exe -b --factory-startup --python ArtSource/Scripts/street.py`. It overwrites `PRP_Street.blend`, the FBX and the preview.
- Colours added to the palette for the street set: sand, sign green, paper, bronze (two shades), light gold, navy, rust, concrete, lens grey, brick. The old cells did not move.
- The traffic light's arm points to the viewer's right; the map builder mirrors it so the arm reaches over the lane from the right-hand kerb.

## Toon look

Models are being moved one at a time to the `HideSeek/Toon` shader: two tones with cool shadows, a soft shading inside the lit side, a thin outline in a darker shade of the colour under it, and a rim that only shows in sunlight. Each styled character has:
- its imported material remapped to a toon material (`M_CharactersToon` for characters), so every copy in every scene changes at once;
- a profile `ST_<Model>.asset` in `Art/Styles` with all its values (edit it while the game runs and the model updates);
- a `ToonModel` component on its copies that puts the profile on with a MaterialPropertyBlock;
- smoothed normals baked into UV channel 7 at import (`ToonModelImport`), so the outline has no gaps at hard edges.

Prop sets work differently, because a map places hundreds of copies and they must stay batched (a property block takes a renderer out of the SRP Batcher). A styled set:
- is drawn with the shared `M_PropsToon` material instead of `M_Props`; `HideSeekArenaBuilder.ToonPropSets` lists the sets, and the map builders pick the material from it;
- shares one profile, `ST_Props`, which writes its values onto `M_PropsToon` whenever it changes (its Styled Materials list);
- gets the same smoothed-normal bake.

Outlines are drawn by a Render Objects feature named "HideSeek Toon Outlines" on `PC_Renderer` and `Mobile_Renderer` (pass tag `HideSeekOutline`), all in one list after the opaques. Don't move the outline back into the opaque list: each object would switch shaders twice and batching stops (with the 406 street props, SetPass calls went from 150 to 661).

To add the next character: add it to `ToonModelImport.Models` and `HideSeekArenaBuilder.ToonModels`, and make its `ST_` profile. To add a prop set: add its FBX to `ToonModelImport.Models` and its name to `ToonPropSets`. Then run Tools > Hide and Seek > Apply Toon Look, and Apply Toon Look In Open Scene on each map.

Glow: a palette cell glows when its alpha is below 1, scaled by the profile's Glow value. Characters: `GLOW` in `kit.py` (only `lamp`, the Seeker's head torch). Props: `PGLOW` in `props.py` (only `lamp`, the street light glass). Everything else in both palettes is opaque.

Maps (walls, floors, ground, roads, backdrops): the one-colour materials the map builders make in `Assets/HideSeek/Materials` are switched to the toon shader in place by Tools > Hide and Seek > Apply Toon Look To Maps (Apply Toon Look runs it too). Each keeps its own colour (profile `ST_World` has Keep Material Colour on), its glow colour and every scene reference. No outline, no rim and no palette glow. Glass, water and the hidden-side veil are see-through and stay on URP Lit. Run the menu again after rebuilding a map, because the builders create any new material on URP Lit. The toon shader always adds a material's emission colour, so lamps and traffic signals glow without URP's `_EMISSION` keyword.

Neutral Shadow Under Lamps (1 on every profile): every lamp in these maps is indoors, so where lamps reach, the cool shadow colour turns to a grey of the same brightness. Rooms keep their own colours instead of all going lavender, and brightness doesn't change. Keep it the same on every profile so characters match the rooms. If a map gets outdoor lamps, they will neutralise the shade around them too.

Smooth Shading: characters 0.6, props 0.25. Props have faces several metres wide (the tank's tracks, the fountain rim), and much smoothing bends the light across them into a smeared gradient.

Shadow tone is matched to the old look by measurement, so hiding in shadow is not easier or harder: keep `Shadow Colour` near (0.30, 0.32, 0.48). Indoors the same goes for `Additional Light Strength` (0.5 on characters and props, 0.62 on `ST_World`, which keeps rooms as bright as they were): the toon ramp keeps faces lit that the old material let fade, so at 1.0 indoor hiders were about 20% brighter.

| Order | Model | Status |
|---|---|---|
| 1 | `CHR_Hider` | Done 2026-12-20. Reference standard for the rest. |
| 2 | `CHR_Seeker` | Done 2026-12-20. Same values as the Hider except saturation 1.05 (red runs hotter than teal) and the head torch glow. |
| 3 | `PRP_Street` | Done 2026-12-20. `ST_Props`: the Hider's values plus glow 1.2 on the street lights. 406 copies in Spiral Park. |
| 4 | `PRP_Outdoor` | Done 2026-12-20. Same `ST_Props`. 55 copies in Medical Plaza, 60 in Spiral Park (FountainWater keeps its water material). Lamp posts, car and ambulance lights glow. Smooth Shading for all props lowered to 0.25. |
| 5 | `PRP_Office` | Done 2026-12-20. Same `ST_Props`. 233 copies in Medical Plaza, 30 in Spiral Park's bank. Indoor brightness matched: point lights now get the same soft form as the sun, and Additional Light Strength is 0.5 on every profile. |
| 6 | `PRP_Medical` | Done 2026-12-20. Same `ST_Props`. 65 copies in Medical Plaza. Dental and surgery lamps glow. Every prop set is now styled. |
| 7 | Maps: walls, floors, ground | Done 2026-12-20. `ST_World`, 66 materials across the Arena, Spiral Park and Medical Plaza. Neutral shadow under lamps on every profile, which removes model 6's indoor cast. Traffic signals glow. |
| next | See-through materials and sky (glass, water, the hidden-side veil, skybox) | Optional. Not started. |

## Models

| Name | Category | Status |
|---|---|---|
| `CHR_Hider` | Characters | Approved 2026-12-15. In the game. |
| `CHR_Seeker` | Characters | Approved 2026-12-15. In the game. |
| `ANM_Characters` | Animations | 13 clips: 7 for the body, 6 for first-person hands. In the game. |
| `PRP_Medical` | Props | 15 objects. In the Medical Plaza map. |
| `PRP_Office` | Props | 23 objects. In the Medical Plaza map. |
| `PRP_Outdoor` | Props | 15 objects: cars, tank, fountain, porta-potty (2.2 m wide since 2026-12-16), trees. In the Medical Plaza map. |
| `PRP_Street` | Props | 58 objects: dumpsters, bins, 7 kinds of litter, stop and street signs, traffic and street lights, hydrant, mailbox, bus stop, fences and gates (iron, picket, wood), gazebo, playground, statue, pond pieces, trees, bank furniture and vault door. In the Spiral Park map. |
