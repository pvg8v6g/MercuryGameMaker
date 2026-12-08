# Day and Night

An optional system, off by default. Turned on in the editor's System page, Day and Night card.

## The clock

- Time is kept in hours (0 to 24) in the game state and saved (`SaveFile.Clock`, `SaveFile.ClockStopped`). A new game starts at the start hour.
- It runs only while the player is free on a story map. It stands still in menus, cutscenes (a page that blocks the player), skits, map transfers and battles.
- Battles never move the clock (decided 2026-12-07). It is frozen from the moment a fight starts, through its transition, the fight, the victory screen and any retry, until the story map has faded back in. The battle map shows the time it started at.
- Real minutes per day sets the speed (24 means one in-game hour per real minute).
- **Set Time** (Media / Screen actions) sets the clock to an hour, or moves it forward (a night at the inn). Its Clock option can **Stop** the clock there, so a story beat always happens at the time it was written for, and a later Set Time with **Run** starts it again. The tint and lights fade over the fade time.
- The **Time of Day** condition checks the phase (Is / Is not). It works in event pages, conversations and random lines. With the system off it is always Day.

## The look

- Four phases, Dawn, Day, Dusk and Night, each with a start hour, a tint colour and a Lights level from 0 to 1. Each one blends into the next over the Blend hours, ending at the next one's start.
- The tint is a light map (MercuryLibrary `LightMap`) at z 150. It darkens the map, its parallax and everyone on it, and the Still and Light layers (z 200) push the darkness back instead of being added on top. A solid white pixel in a light image shows the ground as it looks by day, a coloured one in its colour, a transparent one leaves the night; nothing can get brighter than day. 20% of each light is also added on top as a glow so flames look hot. On untinted maps (interiors) the light layers draw additively as before.
- Fog is part of the weather (Fog kind, or a Fog amount on rain, snow or ash) and is drawn at z 120, under the light map, so the night darkens it and lamps light it. The world's fog stays outside on interior maps.
- Map Settings has a **Day and night tint** option: Auto (outdoor maps are tinted, interiors are not), On or Off. Battle maps follow the same rule and the same clock.
- Every map layer and environment has a **Shows** option in the Layers popup. **AtNight** shows at the Lights level (lamps, lit windows). **ByDay** shows at 1 minus Lights (sunbeams). **Always** ignores the time. This applies indoors too, so candles can be lit at night in an untinted room.

## Still to come

- Enemies and encounters by time of day.
- A battle that starts indoors uses the battle map's own tint rule, not the room's.
