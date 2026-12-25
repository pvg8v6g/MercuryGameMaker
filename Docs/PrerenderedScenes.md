# Pre-rendered Scenes (draft, 2026-12-14)

An optional system. Map art, buildings and props are rendered from 3D, so each picture can carry the shape of what it shows, not just its colour. The engine uses that shape to hide characters behind things, to fill water, to cast shadows and to light the scenery. This is the modern form of the pre-rendered backgrounds of the late 90s (Pillars of Eternity is a recent example): the art stays a finished picture, and the world still reacts to light, water and characters.

Nothing here touches gameplay. Collisions, levels, areas, doors and passability stay in the editor, which is always the source of truth. The scene data only decides how things look.

## The four images

Every rendered picture (a map screen, a building layer, a prop) can have up to three data images next to its colour, the same size and lined up pixel for pixel.

- **Colour:** what you see, as today.
- **Height:** how high each pixel's surface is, in world units, from one zero shared by the whole island. Water uses it (is this pixel under the level, and how deep), and so does anything that rests on surfaces (rain splashes, snow on tops).
- **Ground row:** the map row (in map pixels) where each pixel's surface stands. For map art it is worked out from the height image (see "Who is in front" under Decided); props have their own. This is a per-pixel version of a prop's foot line (`SortY`). A character whose feet are on row F is hidden by every pixel whose ground row is below F (nearer the camera), and covers every pixel above it. Using the ground row instead of camera depth is a deliberate choice: the terrain renders at 40 degrees, buildings and props at 30 and characters at 12, and the ground row means the same thing in all of them.
- **Normals:** which way each pixel's surface faces. Lights (torches, lamps, the day and night sun, spell effects) shade the scenery from the right side.

A picture with none of them behaves exactly as pictures do today.

## How the pipeline makes them

All three come from the Blender renders we already do, as extra passes of the same render with the same camera. No new art tools and no Meshy credits.

- **Props:** `bl_prop_render.py` writes them next to `col.png`; `prop_post.py` crops them the same way as the colour.
- **Buildings:** `bl_building_render.py` writes them for the below, above and shadow layers.
- **Terrain:** `bl_terrain_render.py` already builds a height field (it carves the river beds below the water surface). It saves it, with the ground row and normals.

## Photoshop and the island file

The user finishes the island in Photoshop (`Cordova.psd`): masks, feathering, painted edits. Colour edits don't change the shape of anything, so the data stays valid.

- Each art layer that has data gets matching data layers in the PSD, kept together (a group, or linked layers), so moving a building moves its data with it.
- The data layers are hidden while painting. An export script slices them into 1008 screens next to the colour, like the colour export.
- Anything painted by hand with no data counts as flat ground at the height and row around it, so it never pops in front of a character.

Open: how a hand edit that does change a shape (a rock painted bigger) gets its data. The likely answer is to re-render that piece instead of painting it.

## What the engine does with it

- **Walking behind things:** characters are hidden pixel by pixel by anything nearer the camera. This replaces the hand-cut above-player layers (building roofs, balcony railings, canopy splits) and most Sort Offsets. Foot-line sorting stays for sprites that have no data.
- **Water:** a body of water is a level. Every pixel whose height is below it is under water, and its depth is the level minus the height. Shores, shallows and underwater walls follow the real terrain, and a drained Dam pulls back down the real slopes and leaves a wet band that dries. This replaces the floor, bank and shore approximation of water areas; the area still says where the body is and what it looks like.
- **Props and water:**
  - **Holds water** (trough, barrel, well, fountain): the prop's own picture draws a patch of water in its opening at a fill level from 0 (empty) to 1 (full). The trough stays one sprite with one foot line, so walking behind it works like any prop. Its height and ground row put the water under the front rim and over the floor and back wall at every level.
  - **Stands in water** (posts, rocks, reeds, drowned trees): drawn twice like a wading character, the part below the waterline before the water and the rest above it. The waterline is wherever the prop's height crosses the water level, so it follows the shape. The thin rim of light hugs it. Wet parts dry slowly after the water drops.
  - **Floats** (barrels, logs, leaves): rides the surface with a draft (how deep it sits), bobs a pixel or so and drifts with `Water.FlowAt`. Subtle, never bouncy.
- **Shadows:** cliffs and buildings cast shadows from their heights instead of a painted Shadow layer.
- **Lighting:** torches and lamps light the scenery by its normals and stop at walls. The day and night tint stays as it is.
- **Characters on slopes and stairs:** feet sit at the right height, so waterlines and shadows on them are right on a ramp.

## Editor

- Props: a **Water** setting with None, Holds Water (fill level), Stands in Water (the default when the data says it is in water) or Floats (draft). Each shows only what it needs.
- Maps: nothing new to set. Pictures with data use it.

## Build steps

Each step is useful on its own and shown before the next.

1. **Props.** The prop pipeline writes height, ground row and normals. The library gets the shader pieces, and the trough holds water. Wave 1's props are re-rendered with the data.
2. **Terrain water.** The island's height field drives water depth and shores.
3. **Walking behind map art.** Buildings and terrain get ground row data in the PSD; characters are hidden pixel by pixel. The hand-cut above-player layers retire one map at a time.
4. **Lighting and shadows** from normals and heights.

## Decided (2026-12-16)

- **Height zero and steps.** 0 is ordinary ground, the same as Level 0 in the editor. One Level step is one 5 m wall, the same step as the heights painting. A prop measures from its own base, then adds the Level of the tile it stands on.
- **Where the data lives.** The exact data is its own files, made by the renders. The hidden "Scene data" group in `Cordova.psd` is only for looking at. Painting (dirt, paths, sand, colour) changes no heights and needs no data. Buildings and props bring their own data from their renders, so moving or editing them never touches the island's data. Height maps are never repainted by hand: a change to the terrain's own shape (a cliff, a rock outcrop that is part of the ground) is a change to the heights painting and a re-render of that section from the kept `.blend`.
- **Who is in front (2026-12-18).** Everything is compared by where it stands on the ground: each pixel of map art and each character gets the map row of the spot on the ground directly under it, and whichever is nearer the camera (lower on the map) is drawn in front.
  - **Map art:** the pixel's row plus its height times a fixed amount (the renders use an orthographic camera and the ground is not squashed, so this is exact). It comes from the height image, so terrain, buildings and rooms need a height pass only, not a separate ground-row render.
  - **Characters:** their feet's row plus the height of the surface they stand on. The editor's Level decides WHICH surface that is (Level Change areas at the top and bottom of stairs and ramps set it, as they do today); the height image only fills in the in-between heights on slopes and stairs.
    - **How the game follows it (`GameLibrary\Utilities\MapDepth.cs`):** on arriving (a new map, a Level change, a jump across the map such as Set Position) the character takes the ground under their feet if it's walkable and near their Level, otherwise their Level itself. After that, step by step, they take the ground under their feet when they walked onto it (flat, up a slope, over a bump), came out from behind something, stepped up or down a little (about 60 cm), or when it is the surface of their Level (within a quarter Level). Otherwise their feet are behind a wall or a ledge: they keep their height and the art hides them. Ground that isn't on their Level never takes them while they're behind something, so walking along the low ground behind a raised area never pops them on top of it.
    - **The editor's Level must match the height image's numbers.** Height 0 is ordinary ground and 1 is one 5 m wall up, the same numbers as the editor's Level. Grass on a Level 1 plateau (grey 96 in the heights painting) is Level 1 in the editor; a gorge cut into it is lower. A map whose Levels don't match its heights hides characters in the wrong places.
  - **Under and over:** walking under an arch, a castle wall or a bridge deck, the character is still on the lower Level, so the higher surface covers them. Walking on top, their Level matches that surface and they are drawn over it. Ties go to the character. Bridges that are props work the same way (the prop's own ground-row image against the character's Level).
  - **Props** keep their own ground-row images from their renders, since a prop isn't part of the map's height image. Among themselves, sprites still sort by foot line.
  - **Overhangs in terrain:** the heights painting holds one height per point, so it can't make a natural rock bridge or arch. Those are modelled pieces rendered with a height pass and placed into the island art, like buildings.
- **Interiors.** Rooms get the same data images as outside (passes added to `bl_room_render.py`) and follow the same rules: torchlight on the floor and walls, the black around a room counts as nothing there, and water props work as they do outside. Dungeons are mostly indoors, so nothing outside is ever off limits inside: water, levels, lighting, everything.

## The path (written 2026-12-18)

This is the order the work is done in, one step at a time. Each step is built in small pieces, shown to the user, and committed (straight to master, when the user says so) before the next one starts. Update this section as steps finish.

### Where things stand

- **Step 1, props: DONE.** Prop render passes (height, ground row, normals, held water), library 1.0.36 (`HeldWater`), the game maker's Prop Water setting (None, Holds Water, Stands in Water, Floats), Set Prop Water, per-copy fill. Commit a249c4c.
- **Terrain render passes:** the island render (`Reference\Island\make_island_terrain.py`, `Reference\3d_pipeline\bl_island_scene.py` + `bl_terrain_scene.py`) writes a 16-bit height pass and a water pass for every screen. `py make_island_terrain.py data` joins them into `Reference\Island\terrain\cordova\height.png` and `water.png` (10080 x 13104, metres/40; ordinary ground = 9.0 m, sea surface = 6.5 m, one Level = 5 m). Terrain does NOT yet write ground-row or normal passes. There is no building render script yet (`bl_building_render.py` doesn't exist).
- **Map art in the game:** `Tale Of Betrayal 1\Graphics\Maps\` has Underlayment, Ground, Parallax (drawn over the player), Environment and Light. Draw order: Underlayment, engine water, Ground, Parallax.

### Step 2: terrain water from the heights (in progress)

Done so far (2026-12-18): library 1.0.37 (`SceneHeights`, `Water.Heights`, published), the height export (`Reference\SceneData\export_scene_data.py`: Height and Ground per screen; since 2026-12-18 there is no Parallax export, and the island render makes one Cliffs layer with no over-the-player split), the game maker reading `Graphics\Maps\Height\map{id}.png` in the editor and the game with the water drawn over the ground, test maps 045 to 047 (H5 to H7), Water.md updated. Item 5 is done too: the Waterfall area has an Approach box. Left: the wading cut checked by walking in, a waterfall area on H7, and height slices for the rest of the island (only maps 045 to 047 have one).

Goal: a water area's level fills every pixel whose height is below it, depth = level minus height. Raising the level climbs the real banks; lowering it pulls back down the real slopes and leaves a wet band that dries.

1. Read what exists first: water areas (level, style, ripples), Set Water Level, wading, rapids, Waterfall areas, `Water.FlowAt`. Build on it; don't rebuild it.
2. Propose to the user how each map gets its slice of the height data (an export next to the map art, per 1008 screen, like the colour), and the file format the engine reads. Build only after they agree.
3. Library: the water shader reads the height slice and draws depth, shallows and shoreline from it. A water area with no height data works exactly as today (the engine is for sale: data is optional).
4. Game maker: the editor and the game load the slice and draw the same thing (the editor is the source of truth). Level changes (editor value, Set Water Level) move the water over the terrain; the wet band dries over time.
5. Waterfall area: show the library's Approach setting, so the falling sheet reaches back across the lip into the river.
6. Test on Cordova's east river (H5 to H7: spring, gorge, falls, pond; surface 12.12 m in the data, banks a full step above the bed).
7. Update Water.md sections 1 and 6 and this doc.

Gameplay doesn't change: passability, levels and areas stay in the editor. The one exception is a water area with "Deep water stops walking" ticked (2026-12-24, off by default): the height image and the current water level then decide where walking stops (`GameEngine\Scenes\DeepWater.cs`, called from `HitboxSystem.HitsCollisionArea`). An entity's Level is a whole number and only says whether they're up on a bridge; the in-between heights on slopes are already in the depth.

### Step 3: walking behind map art (retires the Parallax layer)

In progress (2026-12-18): library 1.0.37 (`SceneDepth`, `PictureBox.GroundRow`). Game maker piece 1 done: the Rows Per Level game setting (System page, 185 for Cordova), `MapDepth` (GameLibrary) shared by the editor and the game: the depth sprite just after the ground (Z -95), props stand at their base, characters follow the ground step by step (`MapDepth.Follow`: they take the ground under their feet when the way from their last footing is walkable, when it's no longer in front of them, or on a step of 0.12 level or less onto flat ground; or when it's the surface of their Level, within a quarter Level; otherwise they're behind something and keep their height). Simulated on H5 and a synthetic stream, user-tested on H5. Piece 2: the old 48 px settle-after-walking rule is replaced by the Level rule above (it could lift someone on top of a raised area they were walking behind), and a jump across the map (over 32 px in one update) starts the height afresh. Wading on maps with heights sinks characters by Rows Per Level per level of depth (the art's scale); the water area's Depth box shows only on maps without heights. Left: the hard-terrain walk test (item 3), a debug view, sorting sprites by ground row (bridges), and retiring Parallax map by map.

Goal: characters are hidden pixel by pixel by anything nearer the camera, by the rule in "Who is in front" under Decided. One picture per map; no hand-cut above-player layer for anything that has data. Parallax stays as an optional fallback for art with no data.

1. Terrain needs no new render pass: the map's ground row comes from the height slices step 2 already exports.
2. Engine: per-pixel occlusion of characters and props against the map art, using the character's Level and the height under their feet. Foot-line sorting stays for sprites without data. The editor draws the same thing.
3. Test on hard terrain (Poria's terraces, the east river gorge, walking behind a cliff and along a plateau edge).
4. Retire the hand-cut above-player layers one map at a time, user approving each.

### Step 4: lighting and shadows

In progress (2026-12-20): placed, prop, carried, lantern and arte lights are built (library 1.0.40 `PointLight`; they stop at walls using the heights). Map Darkness and Set Light are built too. See `Docs\Lighting.md`. Character shadows were built 2026-12-21 (library 1.0.41). Library 1.0.42 (2026-12-21): lights shade by the way surfaces face, worked out from the heights (no normal pass needed for that), walls are found on a floor plan made from the heights, and the land throws its own sun shadows (`SunShadow`, in the game on outdoor maps with heights). Still to do: trying it on Cordova's maps with heights, height slices for the rest of the island, the editor drawing the land's shadows, retiring the painted Shadow layer map by map, and a normal pass only if the heights' facing isn't enough (characters' normals).

Goal: torches, lamps, the day and night sun and spell effects shade the scenery by its normals and stop at walls; cliffs and buildings cast shadows from their heights instead of a painted Shadow layer.

1. Pipeline: a normal pass for terrain, buildings and rooms. Characters get `$Name_normal.png` rebuilt from the user's hand-edited sheets (never ask the user to edit normal maps).
2. Engine: lights that use the normals; shadows from heights. The day and night tint stays as it is.
