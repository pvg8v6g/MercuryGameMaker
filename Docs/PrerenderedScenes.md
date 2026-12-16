# Pre-rendered Scenes (draft, 2026-12-14)

An optional system. Map art, buildings and props are rendered from 3D, so each picture can carry the shape of what it shows, not just its colour. The engine uses that shape to hide characters behind things, to fill water, to cast shadows and to light the scenery. This is the modern form of the pre-rendered backgrounds of the late 90s (Pillars of Eternity is a recent example): the art stays a finished picture, and the world still reacts to light, water and characters.

Nothing here touches gameplay. Collisions, levels, areas, doors and passability stay in the editor, which is always the source of truth. The scene data only decides how things look.

## The four images

Every rendered picture (a map screen, a building layer, a prop) can have up to three data images next to its colour, the same size and lined up pixel for pixel.

- **Colour:** what you see, as today.
- **Height:** how high each pixel's surface is, in world units, from one zero shared by the whole island. Water uses it (is this pixel under the level, and how deep), and so does anything that rests on surfaces (rain splashes, snow on tops).
- **Ground row:** the map row (in map pixels) where each pixel's surface stands. This is a per-pixel version of a prop's foot line (`SortY`). A character whose feet are on row F is hidden by every pixel whose ground row is below F (nearer the camera), and covers every pixel above it. Using the ground row instead of camera depth is a deliberate choice: the terrain renders at 40 degrees, buildings and props at 30 and characters at 12, and the ground row means the same thing in all of them.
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
- **Interiors.** Rooms get the same data images as outside (passes added to `bl_room_render.py`) and follow the same rules: torchlight on the floor and walls, the black around a room counts as nothing there, and water props work as they do outside. Dungeons are mostly indoors, so nothing outside is ever off limits inside: water, levels, lighting, everything.
