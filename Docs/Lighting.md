# Lighting

Lights drawn from code (MercuryLibrary 1.0.40 `PointLight`), with no picture to paint. Part A of the lights and shadows plan, built 2026-12-20. Character shadows (Part B) were built 2026-12-21 on MercuryLibrary 1.0.41 `CharacterShadow`, at the bottom.

## Kinds of light

- **Placed lights:** on a map with the Lights tool. Saved in `GameMap.Lights` (`MapLight`).
- **Prop lights:** a prop on the Props page carries lights at spots in its picture, so every copy placed lights itself (`Prop.Lights`).
- **Carried lights:** an entity page's Light module (`LightModule`): a guard's torch, a wisp. The light follows the entity while that page is active.
- **The leader's lantern:** given or taken away by Set Light, carried by whoever leads the party (`IGameStateService.LeaderLight`, saved).
- **Arte lights:** an animation's Light layer (`Animation.Lights`, `AnimationLight`): starts on a frame, lasts its frames, fades in and out, and moves and turns with the animation.

## Rules

- Every light has a Kind preset (Torch, Candle, Lamp, Campfire, Brazier, Moonlight, Magic, Crystal, Lit Window, Custom, in `LightPresets`). Picking a kind sets the colour, reach, height and flicker, and all of them can still be changed.
- A light stands on a spot on the ground (X/Y in unscaled map pixels) at a height in levels (Elevation). On a map with heights it lights in 3D and stops at walls (Casts Shadows). Without heights it's a soft circle.
- A prop's light is lifted from the bottom row of the prop's picture, so it shows exactly where it was put in the picture. A carried light stands over the middle of the carrier's feet, at its Held Up height.
- **Shows** works like a layer's: At Night fades in with the time of day's Lights level, By Day is the opposite, Always is lit at any hour. On a map with Darkness, it is always night for its lights.
- **Darkness** (Map Settings) makes a map that dark at any hour, in the Darkness colour. It applies with day and night on or off, and the darker of the darkness and the clock's tint shows.
- Characters are lit by the light that falls on the ground behind them, so someone standing in a wall's shadow stays dark.

## Set Light

- **Named Lights:** every placed light on the map with the name, plus the lights of every placed prop with that name. The map is the page's own unless another one is picked.
- **Leader's Lantern:** lit as a chosen kind, or put out.
- **Switch** is Turn On, Turn Off, Toggle, or Leave As Is (only change the colour). **Change Colour** fades to a new colour. On the current map the change fades over the fade time; on another map it's kept for later.
- What it sets is kept by "map/name" in `LightStates` and saved in `SaveFile`. A light starts as the editor made it (Starts Lit) until a Set Light changes it.

## Code

- `GameLibrary\Utilities\LightBuilder.cs`: builds a PointLight from a placed light or a prop's light, the same for the editor and the game. It also gives a light's level for its Shows setting, a map's darkness colour, and the tint and light constants.
- `GameEngine\Scenes\MapLights.cs`: every runtime light. It handles Set Light fades, saved states, carried lights and the lantern.
- `GameEngine\Scenes\MapDayNight.cs`: the tint (a LightMap). `LightsLevel` tells MapLights how far each light shows.
- `GameEngine\Systems\AnimationSystem.cs`: `ShowLights` draws arte lights.
- Editor: `LightTool` (Lights mode), `LightEditorPopup`, Night in the View menu (midnight, as the game shows it), the entity editor's Light module, the Animations page's Light button, and Set Light in Media / Screen.

## Character shadows (Part B)

Every character throws shadows drawn from their own picture (MercuryLibrary 1.0.41 `CharacterShadow`), with nothing to paint. Built 2026-12-21, not yet tested in the game.

- **Under the feet:** a soft oval, always (System page, Shadows, Under the feet). Every shadow is blurred by Blur (screen pixels, 1.5 by default; 0 is sharp).
- **Sun and moon:** on outdoor maps only (not Interior, not a map with Darkness). The sun is up from the start of Dawn to the start of Night. Its shadow falls west in the morning, north (behind them) at midday and east in the evening. It's long near the horizon (1.5 of their height), short at midday (0.3), and fades in and out at sunrise and sunset. The moon can do the same through the night at its own strength (Moon at night, off by default: next to a torch's shadow, two shadows read as too much), and the night's tint darkens it. With day and night off, the sun stands at the Sun's hour setting (15 by default). Weather (rain, snow, ash, fog) dulls it, and standing in a cliff's painted cast shadow (MapShadow) takes it away.
- **From lights:** the lights drawn from code (placed, prop, carried, the leader's lantern) throw a shadow straight away from themselves, but only as far as night has fallen (all day on a dark map). `PointLight.ReachAt` works out on the CPU how much of the light reaches the character's chest, including walls, so a light behind a wall throws nothing. A light held higher than the character throws a shorter shadow, and a low one a long one. Each character takes the brightest few (Lights per character, 2 by default). Nobody gets a shadow from their own light.
- **Walls and art:** a shadow lies flat, so each of its pixels is judged by the ground it lies on (Shaders\ShadowOcclusion.hlsl): it shows on ground at the character's level in front of them, and a rock or wall rising nearer the camera hides it.
- **None** while a character is erased, invisible or wading, or when the page's Light settings untick Casts a Shadow (`CharacterImageModule.CastsShadow`).

Code: `GameEngine\Scenes\MapCharacterShadows.cs` works out each character's shadows every update (called from `CharacterImageSystem` after the character is placed); `CharacterImageState.Shadow` is drawn just before the character. Settings are `GameSettings.Shadows` (`ShadowSettings`), on the System page.

Later: normals and height shadows on cliffs and buildings (see PrerenderedScenes.md, step 4).

## The land's own light and shadow (library 1.0.42, 2026-12-21)

- **Lights by the way surfaces face:** on maps with heights, every light darkens the surfaces turned away from it (the far side of a rock or pillar, a wall facing away). Facing never adds light: anything facing the light keeps what its distance gives it, floors included. It comes from the heights file; nothing new to render.
- **Walls found on the floor plan:** a light's wall test walks the line to the light across a floor plan made from the heights (for each spot on the ground, the tallest art standing on it), so a pillar drawn up the picture never shadows the floor it is only drawn over. Wall shadows have soft edges that spread a little.
- **The land's sun shadows:** on outdoor maps with heights (not Interior, no Darkness), cliffs, walls, buildings and rocks throw their own shadows from the sun, from the same floor plan, turning and lengthening with the clock the same way the characters' sun shadows do (same direction and length rule). Drawn over the ground art and under the water (Z -97). A character standing in one is darkened (one stop in full shadow, like the painted Shadow layer, whichever is deeper) and loses their own sun shadow. System page, Shadows: **Land casts shadows** (on) and **Land** (0.35); it needs **Sun and moon** on. They are worked out again only when the sun turns a quarter of a degree. Code: `MapCharacterShadows` (`Sprites`, `SunExposure`), the library's `SunShadow`.
- The editor doesn't draw them yet.
