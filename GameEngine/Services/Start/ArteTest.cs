namespace GameEngine.Services.Start;

/// <summary>
/// The editor's Test in Battle on the Artes page: the arte to try, the troop whose enemies stand in as dummies (and whose
/// battle map it's fought on), and the actor who uses it. The actor leads with the arte on its first key, at least at the
/// level it learns it. Everyone else in the battle is a dummy that does nothing, and nobody can fall: a fighter whose Life
/// runs out is back to full instead, so the arte can be tried over and over.
/// </summary>
public sealed record ArteTest(Guid ArteId, Guid TroopId, Guid ActorId);
