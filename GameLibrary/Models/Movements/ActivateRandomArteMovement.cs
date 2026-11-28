using System.Collections.ObjectModel;

namespace GameLibrary.Models.Movements;

/// <summary>
/// Arte projectiles only: one of the listed artes goes off where the projectile is, drawn at random each time the step
/// runs (a card drawn from a deck, a wild surge), and the projectile keeps going. Like Activate Arte, the drawn arte is
/// owned by whoever fired the projectile and costs nothing. The drawing and the activation are handled by the game engine.
/// </summary>
public partial class ActivateRandomArteMovement : Movement
{
    public ActivateRandomArteMovement() => Watch(ArteIds);

    // ticking an arte on or off changes the count the route list shows
    public ObservableCollection<Guid> ArteIds
    {
        get;
        init
        {
            field = value;
            Watch(value);
        }
    } = [];

    // it always acts on the projectile itself
    public override bool HasEntityTarget => false;

    public override string ToString() => $"Activate Random Arte ({ArteIds.Count} {(ArteIds.Count == 1 ? "arte" : "artes")})";

    private void Watch(ObservableCollection<Guid> ids) => ids.CollectionChanged += (_, _) => OnPropertyChanged(nameof(DisplayText));
}
