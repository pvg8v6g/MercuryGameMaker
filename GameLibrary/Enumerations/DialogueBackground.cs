using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

// what is drawn behind the dialogue text
public enum DialogueBackground
{
    // the shared dark panel with the gold edge
    [Display(Name = "Window")]
    Window = 0,

    // a dark strip across the screen, for scenes over the map
    [Display(Name = "Dim")]
    Dim = 1,

    // the text alone, for narration over black
    [Display(Name = "None")]
    None = 2
}
