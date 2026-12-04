namespace SignalSpotter.Core.Radar;

/// <summary>
/// Geometry of the radar view. Only the distance from the center is meaningful: a single antenna
/// cannot measure direction, so each emitter gets a stable pseudo-random angle (from its id) just
/// to keep blips from piling up.
/// </summary>
public static class RadarMath
{
    public const double DefaultMinMeters = 1;
    public const double DefaultMaxMeters = 60;

    /// <summary>Maps a distance to a normalized radius 0..1 on a log scale between min and max.</summary>
    public static double NormalizedRadius(double meters, double minMeters = DefaultMinMeters, double maxMeters = DefaultMaxMeters)
    {
        if (minMeters <= 0 || maxMeters <= minMeters) throw new ArgumentOutOfRangeException(nameof(maxMeters));
        if (meters <= minMeters) return 0;
        if (meters >= maxMeters) return 1;
        return Math.Log(meters / minMeters) / Math.Log(maxMeters / minMeters);
    }

    /// <summary>Stable angle in radians [0, 2π) derived from an id (FNV-1a hash).</summary>
    public static double StableAngle(string id)
    {
        var hash = 2166136261u;
        foreach (var ch in id)
        {
            hash ^= ch;
            hash *= 16777619u;
        }
        return hash / (double)uint.MaxValue * 2 * Math.PI;
    }

    /// <summary>Radar ranges (outer ring, meters) the mouse wheel steps through.</summary>
    public static IReadOnlyList<double> ZoomLevels { get; } = [3, 5, 10, 20, 40, 60, 100, 200];

    /// <summary>
    /// The zoom level <paramref name="steps"/> away from the one nearest to <paramref name="current"/>
    /// (negative = zoom in, i.e. a smaller range), clamped to <see cref="ZoomLevels"/>.
    /// </summary>
    public static double Zoom(double current, int steps)
    {
        var nearest = 0;
        for (var i = 1; i < ZoomLevels.Count; i++)
            if (Math.Abs(Math.Log(ZoomLevels[i] / current)) < Math.Abs(Math.Log(ZoomLevels[nearest] / current)))
                nearest = i;
        return ZoomLevels[Math.Clamp(nearest + steps, 0, ZoomLevels.Count - 1)];
    }

    /// <summary>The distances at which reference rings are drawn: round values within [min, max], plus max itself.</summary>
    public static IEnumerable<double> RingDistances(double minMeters = DefaultMinMeters, double maxMeters = DefaultMaxMeters)
    {
        double[] candidates = [1, 2, 5, 10, 20, 40, 100, 200];
        var rings = candidates.Where(d => d >= minMeters && d < maxMeters * 0.85).ToList();
        rings.Add(maxMeters);
        return rings;
    }
}
