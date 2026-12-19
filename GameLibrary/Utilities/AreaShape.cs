namespace GameLibrary.Utilities;

/// <summary>
/// Tests on an area's shape: a polygon given corner by corner, in any order round its edge.
/// </summary>
public static class AreaShape
{
    #region Methods

    // whether a point is inside the polygon (a ray to the right crosses its edge an odd number of times)
    public static bool Inside(IReadOnlyList<(double X, double Y)> polygon, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var (ax, ay) = polygon[i];
            var (bx, by) = polygon[j];
            if ((ay > y) != (by > y) && x < ((bx - ax) * (y - ay) / (by - ay)) + ax) inside = !inside;
        }

        return inside;
    }

    // whether a box overlaps the polygon by more than touching it: one holds a corner of the other, or their edges cross
    public static bool Overlaps(IReadOnlyList<(double X, double Y)> polygon, double x, double y, double width, double height)
    {
        var right = x + width;
        var bottom = y + height;
        if (polygon.Any(p => p.X > x && p.X < right && p.Y > y && p.Y < bottom)) return true;

        // a box corner nudged inwards, so a box sitting against the edge doesn't count
        const double In = 0.001;
        if (Inside(polygon, x + In, y + In) || Inside(polygon, right - In, y + In) || Inside(polygon, right - In, bottom - In) ||
            Inside(polygon, x + In, bottom - In)) return true;

        (double X, double Y)[] box = [(x, y), (right, y), (right, bottom), (x, bottom)];
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            for (var k = 0; k < 4; k++)
            {
                if (Cross(polygon[j], polygon[i], box[k], box[(k + 1) % 4])) return true;
            }
        }

        return false;
    }

    // the edges of a collision area that are walled off: each edge facing a side the area blocks (moving up onto it comes in
    // through an edge facing down), with the way it faces out of the area. Map pixels
    public static IEnumerable<(double X1, double Y1, double X2, double Y2, double NormalX, double NormalY)> WalledEdges(Models.Areas.MapArea area)
    {
        var outline = area.Outline();
        var turn = Math.Sign(SignedArea(outline));
        for (var i = 0; i < outline.Length; i++)
        {
            var (ax, ay) = outline[i];
            var (bx, by) = outline[(i + 1) % outline.Length];
            var length = Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay)));
            if (length <= 0) continue;

            var nx = turn * (by - ay) / length;
            var ny = turn * -(bx - ax) / length;
            var walled = (ny < -0.3 && area.BlocksDown) || (ny > 0.3 && area.BlocksUp) || (nx < -0.3 && area.BlocksRight) || (nx > 0.3 && area.BlocksLeft);
            if (walled) yield return (ax, ay, bx, by, nx, ny);
        }
    }

    // twice the polygon's area, positive when its corners go clockwise on the screen
    public static double SignedArea(IReadOnlyList<(double X, double Y)> polygon)
    {
        var sum = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (ax, ay) = polygon[i];
            var (bx, by) = polygon[(i + 1) % polygon.Count];
            sum += (ax * by) - (bx * ay);
        }

        return sum;
    }

    // how far a point is from the segment a-b
    public static double Distance((double X, double Y) a, (double X, double Y) b, double x, double y)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var length = (dx * dx) + (dy * dy);
        var t = length <= 0 ? 0 : Math.Clamp((((x - a.X) * dx) + ((y - a.Y) * dy)) / length, 0, 1);
        var px = a.X + (t * dx) - x;
        var py = a.Y + (t * dy) - y;
        return Math.Sqrt((px * px) + (py * py));
    }

    #endregion

    #region Private Methods

    // whether two segments properly cross (touching ends don't count)
    private static bool Cross((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d)
    {
        var d1 = Side(c, d, a);
        var d2 = Side(c, d, b);
        var d3 = Side(a, b, c);
        var d4 = Side(a, b, d);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    private static double Side((double X, double Y) a, (double X, double Y) b, (double X, double Y) p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));

    #endregion
}
