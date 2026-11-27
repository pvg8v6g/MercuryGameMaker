namespace GameLibrary.Enumerations;

// how an arte moves its user. Forward hits along the way first and then dashes; the others move first and then land
public enum ArteMove
{
    None,
    Forward, // dashes up to Move Tiles the way they face, after the hit (a lunge that cuts everything it passes)
    Back, // jumps up to Move Tiles back, then lands the arte (a leaping shot, a blink away)
    BehindTarget, // slips round the nearest opponent within Move Tiles and lands the arte from behind it
    ToTarget, // leaps next to the nearest opponent within Move Tiles, facing it
    ToAlly // leaps next to the most hurt ally within Move Tiles
}
