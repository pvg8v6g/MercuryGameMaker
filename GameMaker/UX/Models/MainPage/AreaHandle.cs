namespace GameMaker.UX.Models.MainPage;

/// <summary>
/// A corner of the selected area, drawn as a dot that can be dragged. Left and Top are from the area's top left.
/// </summary>
public sealed record AreaHandle(double Left, double Top, double Size, int Index);
