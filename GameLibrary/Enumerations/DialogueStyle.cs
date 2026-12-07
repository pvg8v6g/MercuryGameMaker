using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

public enum DialogueStyle
{
    // the dialogue window with the bust on top
    [Display(Name = "Window")]
    Window = 0,

    // speech bubbles over the speaker's head (second pass)
    [Display(Name = "Bubble")]
    Bubble = 1,

    // a skit (DialogueSystem.md 11.5): a dim strip at the bottom with the skit's busts standing across the screen, each
    // page moving on by itself. Every block of a playing skit shows this way whatever its style; outside a skit it
    // shows as Window
    [Display(Name = "Skit")]
    Skit = 2
}
