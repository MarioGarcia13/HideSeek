# Hide and Seek: 3D model files

Blender files live here. The rules every model follows are Mario's, in `D:\ClaudeData\ART_RULES.md`; they win over anything older in this file. Only finished exports go into Unity's `Assets` folder, so Unity never tries to import works in progress.

| What | Where |
|---|---|
| Blender files (`.blend`) | `ArtSource/Characters`, `Props` or `Environment` |
| Animations (`.blend`) | `ArtSource/Animations` |
| Reference pictures | `ArtSource/References` |
| Preview renders | `ArtSource/Previews` |
| Blender scripts | `ArtSource/Scripts` |
| Exported models | `Assets/Models/<Category>/<Category_Theme_NN>`: `.glb` for props, `.fbx` for the rigged characters |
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
| `Category_Theme_NN` | Every model: file, object and mesh | `Chair_Dental_01.glb`, `Character_Hider_01.fbx` |
| `<Category>Collision_<Theme>_NN` | The invisible low-poly shape a prop collides with | `ChairCollision_Dental_01.glb` |
| `ENV_` | Generated level geometry, made inside Unity and never exported | `ENV_MapBoxes.asset` |
| `ANM_` | Animations | `ANM_Characters.blend` |
| `PF_` | Prefabs | `PF_Character.prefab` |
| `T_` | Textures | `T_Crate_Large_BaseColor.png` |
| `UI_` | Menu pieces | `UI_Button.png` |
| `MAP_` | Map pictures for the menu | `MAP_MedicalPlaza.png` |
| `Material_Theme_Letter` | Materials | `Toon_Street_A.mat`, `Brick_Plaza_A.mat` |
| `ST_` | Toon look profiles, one per model | `ST_Hider.asset` |

## Rules

- One matching set per `.blend` file, one object per exported file.
- Real-world size: 1 Blender unit = 1 metre = 1 Unity unit.
- Origin at the bottom centre, resting on Z = 0. No exceptions for props: gates, wall pieces and ceiling lamps too. The map code still places them by the hinge, the wall or the ceiling; `PropInfo.Pivot` in `HideSeekArenaBuilder.PropCatalog.cs` converts.
- Apply location, rotation and scale before exporting.
- Small props (under 3 m³ and under 8 m long) have at most 800 triangles, wall and floor modules at most 600. Large props keep the budgets in the Style Bible below.
- One material per object.
- Every exported file passes `D:\ClaudeData\check_model.py`: run `Scripts/check_glb.py`, which opens all of them again and runs it.
- Don't make `_v2` or `_final` copies. Blender keeps the previous save as `.blend1`.

## Exporting to Unity

**Props (GLB).** `Scripts/props_glb.py` builds, bakes and exports a whole set; nothing is done by hand:

```
blender.exe -b --factory-startup --python ArtSource/Scripts/props_glb.py -- medical
blender.exe -b --factory-startup --python ArtSource/Scripts/check_glb.py
```

(also `office`, `outdoor`, `street`; `--report` only prints the triangle counts, `--nobake` keeps the baked maps.) The two large sets take the longest, because of their 4096 maps. It writes:
- `Assets/Models/<Category>/<Name>.glb`, with the palette material (`Palette_<Set>_A`) and picture inside;
- `Assets/Models/Collision/*.glb`, for the props listed in `Scripts/collision_used.json` (the others collide with a box);
- `Assets/Models/props_<set>.json`: key, name, set, triangles, size, origin and collision box of every prop. Unity reads it;
- `Textures/T_<Set>_Normal.png` and `T_<Set>_Mask.png`, `Props/Props_<Set>.blend` and two preview sheets.

After adding a new file, run Tools > Hide and Seek > Set Up Prop Models once. It hands the GLB to `PropGlbImporter`, which reads it with glTFast (`com.unity.cloud.gltfast` 6.14.1) and adds the smoothed normals for the toon outline and the Mesh LODs. It also corrects the tangents: glTFast 6.14.1 mirrors them along the wrong axis, which would light the baked detail wrongly.

Names are in `Scripts/prop_names.py`. Map code uses the short key (`DentalChair`), and placed objects keep it as their name.

**Characters (FBX).** `Scripts/hd.py` exports them through `export_to_unity.py` to `Assets/Models/Character`. In Unity: tick **Bake Axis Conversion** and **Preserve Hierarchy**, Rig > Animation Type Generic. The script turns them so they face forward in Unity. Lights, camera and floor live in a `_Preview` collection and aren't exported.

Blender's front (-Y) faces forward (+Z) in Unity, and 1 metre stays 1 metre.

Don't use Humanoid for these characters. It was tried, and it bent the feet away from the Blender poses.

## Characters

- About 1.8 m tall, like the player's box in the game. Keep every character close to that so hiding stays fair.
- Colours come from one shared picture, `T_Characters_Palette.png`, and one material, `Palette_Character_A`.
- Both have exactly the same skeleton, so they share one set of animations. Keep bone names, positions and parents the same in any new character. The exporter names the skeleton `Rig` in every FBX for this reason.
- `PF_Character` holds both models. `CharacterModel.cs` shows the one for the player's role and picks the animation from how they move.

## Animations

All in `ArtSource/Animations/ANM_Characters.blend`, 30 frames per second. Each action becomes a clip with the same name: `Idle`, `Walk`, `Run`, `CrouchIdle`, `CrouchWalk`, `Air`, `Catch`. The `FP_` ones (`FP_Idle`, `FP_Walk`, `FP_Run`, `FP_Air`, `FP_Catch`, `FP_Use`) move the player's own hands in first person, through `AC_FirstPersonArms`.

To change one: pick the action in Blender's Action Editor, edit, save, run `export_to_unity.py`. Unity updates by itself if the name and length stay the same. A new action also has to be added to the clip list in the FBX's import settings and to `AC_Character`. Walk and run are drawn on the spot, so the game does the moving.

## Props

- Four sets, one `.blend` and one detail atlas each; one GLB per prop.
- All props use one palette picture, `T_Props_Palette.png`.
- `props.py`, `street.py` (shapes) and `hd_props.py` (details, surfaces, baking) are used by `props_glb.py`. Don't run them on their own any more: they would write the old set files.
- Colours added to the palette for the street set: sand, sign green, paper, bronze (two shades), light gold, navy, rust, concrete, lens grey, brick. The old cells did not move.
- The traffic light's arm points to the viewer's right; the map builder mirrors it so the arm reaches over the lane from the right-hand kerb.

## Toon look

Models are being moved one at a time to the `HideSeek/Toon` shader: two tones with cool shadows, a soft shading inside the lit side, a thin outline in a darker shade of the colour under it, and a rim that only shows in sunlight. Each styled character has:
- its imported material remapped to a toon material (`Toon_Character_A` for characters), so every copy in every scene changes at once;
- a profile `ST_<Model>.asset` in `Art/Styles` with all its values (edit it while the game runs and the model updates);
- a `ToonModel` component on its copies that puts the profile on with a MaterialPropertyBlock;
- smoothed normals baked into UV channel 7 at import (`ToonModelImport`), so the outline has no gaps at hard edges.

Prop sets work differently, because a map places hundreds of copies and they must stay batched (a property block takes a renderer out of the SRP Batcher). A styled set:
- is drawn with its own toon material (`Toon_Street_A`, `Toon_Outdoor_A`, `Toon_Office_A`, `Toon_Medical_A`), listed in `HideSeekArenaBuilder.DetailPropSets` with its profile, which writes its values onto it;
- gets the same smoothed-normal bake.

Outlines are drawn by a Render Objects feature named "HideSeek Toon Outlines" on `PC_Renderer` and `Mobile_Renderer` (pass tag `HideSeekOutline`), all in one list after the opaques. Don't move the outline back into the opaque list: each object would switch shaders twice and batching stops (with the 406 street props, SetPass calls went from 150 to 661).

To add the next character: add it to `ToonModelImport.Models` and `HideSeekArenaBuilder.ToonModels`, and make its `ST_` profile. To add a prop set: add it to `SETS` in `hd_props.py`, `prop_names.py` and `DetailPropSets`. Then run Tools > Hide and Seek > Apply Toon Look, and Apply Toon Look In Open Scene on each map.

Glow: a palette cell glows when its alpha is below 1, scaled by the profile's Glow value. Characters: `GLOW` in `kit.py` (only `lamp`, the Seeker's head torch). Props: `PGLOW` in `props.py` (only `lamp`, the street light glass). Everything else in both palettes is opaque.

Maps (walls, floors, ground, roads, backdrops): the one-colour materials the map builders make in `Assets/HideSeek/Materials` are switched to the toon shader in place by Tools > Hide and Seek > Apply Toon Look To Maps (Apply Toon Look runs it too). Each keeps its own colour (profile `ST_World` has Keep Material Colour on), its glow colour and every scene reference. No outline, no rim and no palette glow. Glass, water and the hidden-side veil are see-through and stay on URP Lit. Run the menu again after rebuilding a map, because the builders create any new material on URP Lit. The toon shader always adds a material's emission colour, so lamps and traffic signals glow without URP's `_EMISSION` keyword.

Neutral Shadow Under Lamps (1 on every profile): every lamp in these maps is indoors, so where lamps reach, the cool shadow colour turns to a grey of the same brightness. Rooms keep their own colours instead of all going lavender, and brightness doesn't change. Keep it the same on every profile so characters match the rooms. If a map gets outdoor lamps, they will neutralise the shade around them too.

Smooth Shading: characters 0.6 (0.2 once a character has had the high detail pass), props 0.25. Props have faces several metres wide (the tank's tracks, the fountain rim), and much smoothing bends the light across them into a smeared gradient.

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

## High detail pass

A second pass, after the toon look: more geometry where the eye goes, baked maps for the fine surface, LODs for distance. One model at a time, each checked against the Style Bible below and against `CHR_Hider`, the reference standard (locked 2026-12-20).

`Scripts/hd.py` rebuilds a character from `chars.py` with finer geometry, adds the secondary details, bakes the maps and exports. Run it headless (about a minute):

```
blender.exe -b --factory-startup --python ArtSource/Scripts/hd.py -- hider
```

Add `--report` after the name to build and print the counts without baking or writing anything. Each model's settings (fabric patterns, roughness, budget) are in `SPEC` in `hd.py`.

It overwrites `Characters/Character_<Name>_01.blend`, the FBX, `Textures/T_<Name>_Normal.png` and `T_<Name>_Mask.png`, and the previews `Previews/Character_<Name>_01_HD.png` and `_HD_Back.png`. It reads the shared palette and never writes it (Blender saves the glowing lamp cell as opaque black, which turns off the Seeker's torch). In Unity, list the FBX in `ToonModelImport.HighDetailModels` and put the two maps on the model's `ST_` profile (Surface detail).

Prop sets go through `Scripts/props_glb.py` (see Exporting to Unity). It takes the shapes, details (`EXTRAS`) and surfaces from `hd_props.py`.

### Written Style Bible

**Mood.** A cheeky party game in small-town streets and a clinic. Characters are chunky toys: big hooded heads, short limbs, soft padded shapes, like vinyl figures dressed in real fabric. Readable before detailed: the silhouette and the two-tone light carry the character, detail rewards a close look and never competes with them.

**Proportions and silhouette.** 1.8 m tall, head and hood about a third of that. Every character keeps one signature silhouette feature (Hider: bear-ear hood and backpack; Seeker: head torch and spiky hair). The high-detail model's silhouette stays within 3% of the screen area of the model it replaces, so hiding stays fair.

**Shape language.** Soft goods (cloth, skin, hair) are lofted capsules and superellipses, never boxes. Hard goods (straps, buckles, soles, handles) are boxes with every edge bevelled: 22% of the smallest side (at least 4 mm), 3 segments, 2 under 5 cm, 1 under 2 cm. Face features are soft capsules. No razor-sharp edge anywhere. Joints: the joint ball is 7% wider than the arm and 3.5% wider than the leg, so the parts meet at an angle in one clean crease instead of a torn line. On a model built coarser to fit its budget, the gap grows in step with the edge length, and joint balls keep the reference density (3.3 cm edges); a coarse ball meeting a sleeve gives a wavy crease. Where a joint bends in the idle pose, the model can leave the crease out of the baked occlusion (`"joint_ao": False`): occlusion baked in the rest pose is a dark line in the wrong place once the elbow bends (Seeker).

**Detail hierarchy.** About 70% of the read is geometry, the rest maps.
1. Primary, in geometry: masses and silhouette.
2. Secondary, in geometry: seams and piping, aglets, laces, toe caps, zip pulls, grab handles, joint creases. Tubes 4.5 to 6.5 mm thick, 3 mm proud of the surface.
3. Tertiary, in the baked normal and mask maps only: fleece, rib knit, twill, ripstop grid, sole tread, skin grain. Pattern size 4 to 30 mm; nothing finer than 2 texels.

**Palette.** The 16 cells of `T_Characters_Palette` (from `kit.py`), flat colour per cell, nothing painted: skin `E8B08A`, teal `2F9E9A`, teal dark `1F6F70`, cream `F3E7CF`, mustard `E9B23C`, brown `6B4A36`, black `1E1E24`, white `FAFAF7`, red `C93A32`, red dark `8E2428`, navy `2B3350`, orange `F08A2C`, grey `6F7680`, lamp `FFF3A0` (the only glowing cell), hair `3A2420`, pink `D97F73`.

**Material finish** (roughness in the mask's blue channel, `ROUGH` in `hd.py`). Cloth is matte and has no highlight: fleece 0.92, rib 0.86, twill and cream 0.8. Skin 0.8. Small canvas parts 0.68: a faint sheen. A large panel stays at 0.8 or more, or it reads as plastic: the Seeker's nylon jacket 0.86, leather gloves 0.82, boots and headband 0.8 to 0.85. Hard trims 0.3 to 0.45: buckle and badge, reflective tape, torch housing. Only small glossy parts sparkle: eyes 0.12 and 0.2, the lamp 0.1. Roughness 0.5 is neutral, so models without maps keep their profile's highlight exactly.

**Light response** (`HideSeek/Toon`). Two tones with a cool shadow (about 0.30, 0.32, 0.48). The shadow edge is read from the smooth normal, without the detail, so it stays one clean line. The detail shades inside each tone: soft form, highlight, rim, sky light. Baked occlusion at 0.6 strength with a floor of 0.45 (contact shadows, never black). Curvature paints edges lighter and creases darker, 0.45 strength. Rim only on the sunny side; outline a darker shade of the colour beneath. Smooth Shading 0.2 on high-detail models, which have real smooth normals.

**Topology.** Triangles and quads only: 0 n-gons, 0 non-manifold edges (`hd.py` prints both). Curves get one edge every 3.3 cm of circumference (at most 3 times the old segment count), face features (small parts on the front of the face) at least twice their old count. A model over its budget at 3.3 cm is rebuilt with edges 2.5% longer at a time until it fits (Seeker: 4.8 cm). Ends close with fans to a pole. Edges sharper than 38° stay hard; everything else is smooth, with face-area weighted normals.

**Texel density.** The baked maps use their own UV map ("Detail", exported first so Unity's MikkTSpace tangents match the bake, then swapped back on import). About 256 px per metre (1024 maps on a character), within 10% across the body. `CHR_Hider`: 271 px/m median, 80% of the surface between 241 and 282. `CHR_Seeker`: 252 px/m median, 80% between 225 and 264 (more parts in the same map).

**Budgets.** Triangles at LOD0, then Unity's Mesh LODs inside the same mesh at about 50% and 25%:

| Kind | LOD0 | LOD1 | LOD2 |
|---|---|---|---|
| Character | 16,000 | 8,500 | 4,300 |
| Huge prop, longest side 8 m or more (tank, the 12 m fountain) | 12,000 | 6,000 | 3,000 |
| Large prop (car, gazebo, bus stop) | 6,000 | 3,000 | 1,500 |
| Small prop: under 3 m³ and under 8 m long, landmarks included | 800 | about half | about a quarter |
| Litter and other things under 60 cm | 400 | about half | none |

Unity cannot thin out small closed parts (laces, straps, zips), so on a model with many of them LOD2 lands nearer 28% than 25% and its budget binds first. `SPEC["budget"]` then holds LOD0 lower until LOD2 fits (Seeker: 15,100).

**Fairness.** After a model changes, its brightness in sun, shade and indoors stays within 3% of the look it replaces (measured on the character's own pixels from four sides). It matters most for Hiders, whose visibility decides the game. To tell shading from shape, measure the new mesh with the old settings too: new dark parts (straps, laces) lower the average on their own.

**Small props at 800 triangles** (`props_glb.py`, 2026-12-24; this replaces the medium, small and landmark tiers and the bevel and side counts below for them):
- Every part is priced at nine levels of detail, and the triangles go where they remove the most visible error. Matching parts (four legs, 85 books) always share a level. What cannot be afforded is left out, smallest first; a detail in its own colour counts three times, and faces are never dropped.
- Faces nobody can see are deleted: undersides on the floor, and faces buried in another part or pressed against one (tried at points every 3 cm; never on foliage, rocks or paper).
- Edges that stay square in the mesh are rounded in the baked normal map and painted lighter in the mask.
- Edges flatter than 75° are smooth-shaded, so 8 to 12 sides still read as round.

**Props** (`hd_props.py`, locked with `PRP_Street`). The same rules, made for hard goods seen from further off:
- Shape: every box bevelled at 22% of its smallest side, at least 4 mm and never rounder than 3 cm (3 segments from 5 cm, 2 from 2 cm, 1 below). Every cylinder, disc and plate gets a rounded rim the same way. Round parts get one edge every 3 cm, at least 8 sides under 3 cm radius, 12 under 8 cm and 16 above, at most 3 times the old count. Shapes that are octagons on purpose (gazebo, stop sign) keep 8 sides with rounded corners. Foliage, rocks and crumpled paper are lumpy (smooth noise along the normal, 1 to 11 cm), so their outline never reads as a perfect ellipsoid. Big crowns get a second, smaller set of lumps, pines get nine drooping boughs round every skirt, and crumpled paper and bags fold along sharp ridges instead of bulging.
- Secondary detail, in geometry: hex bolts (6 mm proud) and flanges at the foot of every pole, collars where parts join, caps on posts, hinges, latches, handles, seams between planks (8 mm strips 2 mm proud), window frames, roof ridge caps, buttons. Silhouettes stay as they were: no detail sticks out more than a few centimetres.
- Tertiary detail, in maps only: wood grain (rings round each part's own long axis, so every plank, post and pole runs its own way), leaves (clumps about 10 cm with 4 cm leaves on them), stone, sand, paper and canvas, rubber, cast iron, painted metal (orange peel), hammered bronze, roof shingles (9 cm rows), dressed masonry (60 cm blocks in 27 cm courses with 1.5 cm joints, wrapped round round walls: the fountain). Patterns 2 cm or larger. Joints, grain and the like are never modelled: 80 modelled fountain joints cost 8,000 triangles.
- Hedges are clipped, not boxes: lumpy masses round a darker core, tufts on top. A painted marking (the tank's star) is a real flat shape a few millimetres proud, never a stack of cubes.
- Finish (roughness): paint 0.5 to 0.6, plastic and rubber 0.45 to 0.9, wood 0.8 to 0.84, foliage and stone 0.9 (the polished bank counter 0.3), steel 0.35, gold 0.25, glass and lenses 0.08 to 0.1. Per palette cell in `CELL`, with per-prop exceptions in `OBJECT_CELL` (a green dumpster is paint, not leaves; an orange crown is leaves, not paint).
- Budgets: the tier comes from the bounding box. Longest side 8 m or more is huge (twice the large budget, the same density per metre as a car), 3 m³ or more is large, longest side under 0.6 m is small, the rest medium; landmarks the map is built around (the statue, the fountain, the dentist's big tooth on its plinth) count as at least large. A prop over its tier is rebuilt coarser until it fits: first fewer bevel segments and fewer sides on small curves, parts under 4 cm without bevels, then longer edges. Small props get one Mesh LOD, not two.
- LOD ratios: Unity cannot thin small closed parts (bolts, nuts, handles, mirrors), so a prop with many of them keeps its LOD1 and LOD2 above half and a quarter. Use one bigger part instead of many tiny ones where it reads the same (a hub cap, not five wheel nuts), and hold LOD0 under the tier where needed (`BUDGET` in `hd_props.py`; the five cars share 5,000) until LOD1 and LOD2 land within 7% of their targets. Holding LOD0 lower only helps once each part is plain enough to thin: on the medical set the sink, cabinet, lamp and X-ray screen landed on target at two levels coarser, and dropping a tap base, an aerator and four small hinges (one long hinge per door instead) did more than lowering the budget.
- Props with their own material (the fountain's water, `NO_DETAIL`) are rebuilt and get LODs, but no atlas space and no detail maps.
- Soft goods (sofa, cushions, chair seats and backs, exam and dental pads, bedding: `SOFT`) round to 30% of their smallest side, up to 7 cm, instead of the 3 cm cap on hard goods. Their surface is the "fabric" pattern (fine weave plus slow lumps); clinic vinyl (dental chair, exam, chiropractic and surgery tables) is smooth rubber at 0.45 to 0.5 instead. A curtain is pleated (both faces follow one wave, so the cloth keeps its thickness) and hangs between round rods that cover its cut ends.
- A prop built from many separate parts (the bookshelf's 85 books, the skeleton's 40 bones: `PACKED`) gets the large tier like a landmark. The books round only their spine edges.
- Where a box stands in for a curved or lettered shape, the extra redraws it and `SKIP` drops the box: curved ribs on the skeleton and the X-ray film, a real E on the eye chart, a round arch wire on the braces sign, a smile on the big tooth.
- Texel density: one 4096 atlas for the whole set, at one density everywhere (`PRP_Street`: 112 px/m median, 80% between 107 and 116; `PRP_Outdoor`: 108, 80% between 99 and 111). A smaller set gets a smaller atlas at a similar or higher density: `PRP_Office` uses 2048 at 143 px/m (80% between 138 and 144); its props are seen from closer, indoors. `PRP_Medical` uses 2048 at 175 px/m (80% between 165 and 179). Faces nobody can see (undersides on the ground, faces buried inside or pressed against another part) get no space.
- Collisions: a box or the low-poly shape in `Assets/Models/Collision`, never the visible mesh. The shapes did not change with the 800-triangle pass.
- LODs: props with Mesh LODs are not marked Batching Static. Static batching merges copies at full detail, so Unity never switches their LOD. The SRP Batcher still draws them together, and frame time measured the same. Leave the LOD threshold at Unity's 1 pixel: pushed further, thin parts (the gazebo's railing) vanish up close, which also changes who can see whom.
- Look: one material per set (`Toon_Street_A`, `Toon_Outdoor_A`, `Toon_Office_A`, `Toon_Medical_A`), written by its profile (`ST_Street`, `ST_Outdoor`, `ST_Office`, `ST_Medical`, the same values): the prop look of `ST_Props` (colours, light, glow 1.2 on street lights) with the Hider's surface detail values.
- Maps (model 7): every map piece is Unity's cube scaled to size. Each becomes a rounded box of its own size (Tools > Hide and Seek > Round Map Edges In Open Scene, `HideSeekArenaBuilder.MapDetail.cs`): edges rounded 2.5 cm in metres whatever the scale (25% of the thinnest side at most, plain under 2 mm), two segments with the round's own normals, 16 vertices and 18 triangles a face. The boxes live in `Art/Models/Environment/ENV_MapBoxes.asset`, one sub-mesh per size (`ENV_Box_<x>x<y>x<z>` in mm). The BoxCollider keeps its own size, so collisions do not change. Glass and water keep the plain cube. Map pieces stay Batching Static and have no Mesh LODs: static batching would turn LODs off, and a box has nothing left to thin.
- Map surfaces: tiling detail maps, not a baked atlas. `Scripts/map_detail.py` (numpy, no Blender: `python ArtSource/Scripts/map_detail.py`) bakes `T_Map<Family>_Normal` and `_Mask` (1024 px over 4 m, 256 px/m for every family) for brick (25 x 8 cm, running bond), plaster, tile (50 cm), wood planks (16 cm, random joints), carpet, concrete (1 m saw cuts), paving (40 x 20 cm), asphalt, grass, gravel, sand, stone (50 x 25 cm), metal, roof shingles (10 cm courses) and hedge, with a preview in `Previews/ENV_MapSurfaces_HD.png`. The shader lays them on in world space (`_DETAIL_WORLD`): from each face's main axis, bricks level on every wall, so courses and joints run on across separate pieces. Doors use object space (the grain moves with the door). Trapdoors use world space, so a closed one matches its floor.
- Map looks: one profile per family (`ST_Map<Family>`: `ST_World`'s values, the props' surface-detail values, the family's maps), listed in `MapSurfaces` with its materials; Tools > Hide and Seek > Apply Map Surface Detail writes them. Lamps, signs, road lines, the city backdrop and pads stay plain on `ST_World`. Highlights stay off on map surfaces (`ST_World`'s highlight strength 0), so no floor turns glossy.
- Every mesh drawn with the toon shader needs UV7 (the smoothed normal; zeros mean "use the vertex normal"). Unity's own cube has no UV7, so the shader read whatever the GPU bound there: the old maps were about 6/255 darker on some walls than the shader intended. The rounded boxes carry zeros.
- Fairness: what matters is how a Hider reads next to and behind props. Prop silhouettes and collisions stay the same, and a Hider's brightness by the props stays within 3%.

The two Progress tables in this file are history: they use the names from before 2026-12-24 (`CHR_Hider` is now `Character_Hider_01`, `PRP_<Set>` is now one GLB per prop).

### Progress

| Order | Model | Status |
|---|---|---|
| 1 | `CHR_Hider` | Locked 2026-12-20 as the reference standard. 15,994 / 8,320 / 4,224 triangles. Brightness within 3% everywhere. |
| 2 | `CHR_Seeker` | Locked 2026-12-20. 15,038 / 7,678 / 3,840 triangles. Brightness within 3% at five of six spots; the clinic's upper floor is 3.7% darker, 2.8% of it from the new dark parts (the shading alone: 0.8%). |
| 3 | `PRP_Street` | Locked 2026-12-21. 58 props, 112,962 triangles (was 33,594), all inside their tier. Hider brightness beside props within 3%, collisions identical. |
| 4 | `PRP_Outdoor` | Locked 2026-12-21. 15 props, 62,186 triangles (was 13,908), all inside their tier, LODs within 7% of target. Hider brightness beside props within 1.5%, collisions identical. |
| 5 | `PRP_Office` | Locked 2026-12-21. 23 props, 30,760 triangles (was 12,672), all inside their tier, LODs within 2.4% of target. Hider brightness beside props within 1.2% at 13 of 14 spots (3.2% darker in a potted plant's leaf shadow), collisions identical. |
| 6 | `PRP_Medical` | Locked 2026-12-21. 15 props, 31,668 triangles (was 9,292), all inside their tier, LODs within 2.4% of target. Hider brightness beside props within 1.3% at 10 of 12 spots (2.3% and 3.9% brighter beside the big tooth and the screen divider, from the props in front of the camera: with the divider seen only by its shadow, 64.2 against 64.3), collisions identical. |
| 7 | Maps: walls, floors, ground | Locked 2026-12-21. 2,096 map pieces in three maps rounded (`ENV_MapBoxes`, 748 sizes, 108 triangles each) and 50 map materials in 15 surface families with tiling detail at 256 px/m. Hider brightness within 1.4% at 21 of 22 spots (3.2% brighter at one open-air spot in Spiral Park, from the rounded shapes, not the surfaces), collisions identical (only mesh references changed in the scenes). Main-thread frame time up to 0.27 ms higher in Medical Plaza. |

## Map visuals

Every map has ten picture features (list in `Assets/HideSeek/TESTING.md`). Files, all generated, none by hand:

- `Scripts/map_visuals.py`: T_Water_Ripples_Normal, T_Flow_Pond / Fountain / Pool, T_Particle_Drop / Mote / Leaf in `Assets/HideSeek/Art/Textures`.
- `Scripts/map_detail.py`: the T_Map masks now hold the height in alpha (relief and displacement).
- Unity's Add Map Visuals step writes ENV_Architecture_<Map> and ENV_Foliage (`Art/Models/Environment`), FD_<Map> (`Art/Foliage`, where plants grow), R_<Map>_<n> (`Art/Reflections`) and the materials Trim, Plinth, Water, Sky, Foliage, Particle and CityWindow.

## Models

| Name | Kind | Status |
|---|---|---|
| `Character_Hider_01`, `Character_Seeker_01` | Rigged FBX | Approved 2026-12-15, high detail pass 2026-12-20, renamed 2026-12-24. In the game. |
| `ANM_Characters` | Animations | 13 clips: 7 for the body, 6 for first-person hands. In the game. |
| 111 props in `Assets/Models` | GLB | Rebuilt to the art pipeline rules 2026-12-24. Names and their old keys: `Scripts/prop_names.py`. Medical 15, Office 23, Outdoor 15, Street 58. |
| 48 collision shapes in `Assets/Models/Collision` | GLB | Same shapes as before the rebuild, on the new origins. |
| `ENV_MapBoxes` | Generated in Unity | Rounded boxes, one per map-piece size, 108 triangles each (`HideSeekArenaBuilder.MapDetail.cs`). Never exported. |

### Known exceptions to `check_model.py`

- The two characters: about 15,000 to 16,000 triangles (the 800 limit is for small props), and their middle is 0 to 2 cm off centre, because the origin has to stay between the feet, on the axis they turn around. Their skeleton is called `Rig` in both files, so the animations fit both.
- 29 large props are over 800 triangles. They pass everything else, and `check_glb.py` holds them to their Style Bible budget.
- 31 collision shapes sit on their model's origin, not their own centre: one object in the game carries both.
