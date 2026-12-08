namespace BusTicket.Web.Map;

/// <summary>A point on the screen, in the SVG's user units (y down).</summary>
public readonly record struct ScreenPoint(double X, double Y);

/// <summary>
/// How the flat map is seen from a camera south of it, tilted back by <see cref="TiltDegrees"/> (0 would be straight
/// down) at <see cref="CameraDistance"/> units, so the north edge is farther away and a little narrower than the south
/// edge. Map coordinates: x east, y south, z up (0 is the map's surface). The map's centre stays where it is.
/// </summary>
public sealed class TiltedProjection
{
    private readonly double _cos;
    private readonly double _sin;

    public TiltedProjection(double mapWidth, double mapHeight, double tiltDegrees, double cameraDistance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tiltDegrees);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tiltDegrees, 90);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cameraDistance);

        CenterX = mapWidth / 2;
        CenterY = mapHeight / 2;
        TiltDegrees = tiltDegrees;
        CameraDistance = cameraDistance;
        _cos = Math.Cos(tiltDegrees * Math.PI / 180);
        _sin = Math.Sin(tiltDegrees * Math.PI / 180);
    }

    public double CenterX { get; }

    public double CenterY { get; }

    public double TiltDegrees { get; }

    public double CameraDistance { get; }

    /// <summary>How much a circle on the map is squashed vertically on screen (cosine of the tilt).</summary>
    public double Squash => _cos;

    public ScreenPoint Project(double x, double y, double z = 0)
    {
        var south = y - CenterY;
        var down = south * _cos - z * _sin;
        var depth = -south * _sin - z * _cos; // positive: farther from the camera
        var scale = CameraDistance / (CameraDistance + depth);
        return new ScreenPoint(CenterX + (x - CenterX) * scale, CenterY + down * scale);
    }
}
