# Save System

Saving and loading games in Mercury Game Maker. Built 2026-12-04.

## Decisions

- **Save points only.** The player saves with the Save Game page action (a save crystal, an inn bed). There is no
  saving from a menu.
- **A title screen** opens a real game: the game's title, then Continue, New Game and Quit. Continue is greyed out
  until a save exists. Test launches from the editor skip it and go straight to their map.
- **A few slots.** The game sets how many (Terms page, "Save slots", 3 by default). Each slot is one file.

## The save file

`Documents\Mercury Game Maker\Saves\<game folder>\Slot<n>.save`, JSON (`SaveFile`). Things from the game data are kept
by Guid; only what the game changed is kept in full.

| Part | What's kept |
|---|---|
| Slot list | When it was saved, play time, the leader's name and level, the map's name |
| Where | The map (Guid), the player's exact spot (unscaled pixels) and the way they face |
| Party | Active and owned party, each actor as it is now (level, life, equipment, artes, renames), states carried outside battle |
| Belongings | Items (Guid and count), money |
| World | Switches, variables, self switches, where remembering entities were left on every map (the current one included), entities pages sent away and where they went, the weather, inspected enemies |
| Dialogue | Seen conversations, the talk log, influence, location tags pages turned on, and the talk board's pacing |

A save is written next to the old one and swapped in, so a slot is never half written. `SaveFile.Version` is there so
an older save can be brought up to date if the layout changes.

## How it works

- **Save Game action:** recovers the party when set, plays its animation on the player and lets it finish, then opens
  the save slots. Picking a slot writes it at once ("Saved."); Escape backs out. The page waits either way.
- **Loading:** the title screen's Continue opens the same slots in load mode (an empty slot can't be picked). The save
  is put back in place of the game state, then its map loads with the player on the saved spot. Entities that remember
  their position stand where they were; the others start where they were placed, the same as leaving and coming back
  to a map. A save whose map was deleted from the game data loads at the game start instead.
- **Play time** counts while a map is up.
- **Actor data is preserved (decided 2026-12-04).** Each actor is saved whole, exactly as the game changed it: a
  graphic or face changed by Change Actor Image, a rename, level, life, equipment, artes. Loading never refreshes an
  actor from the game data, because that would undo those changes. An actor no page has touched yet isn't in the save
  and starts from the game data, as in a new game.

## Code

| Piece | Where | Does |
|---|---|---|
| `SaveFile` and its records | GameEngine/Models/Save | The file's layout |
| `SaveService` | GameEngine/Services/Save | Slot paths, reading, writing (Capture) and putting a save back (Restore) |
| `SaveSlotScreen`, `SaveSlotScreenView` | GameEngine/Interface, UX/Views | The slot list, for saving and loading |
| `TitleScreen`, `TitleScreenView` | GameEngine/Interface, UX/Views | The title screen; the game loop drives it until the player picks |
| `MenuKeys` | GameEngine/Interface | Key presses for menus (once per press, held arrows repeat) |
| `SaveHandler` | GameEngine/Pages/Handlers | The Save Game action |
| `GameSettings.GameTitle`, `SaveSlots` | GameLibrary | Set on the Terms page |

## Not done yet

- **Game over** doesn't go back to the title screen yet: that needs the map and battle torn down first.
- **What isn't kept:** a page that was running when the game was saved (the save point's own page), entities erased
  for this visit to the map, and timers (the engine doesn't keep them yet).
