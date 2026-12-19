using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Import;

public static class TrailClassMapper
{
    public const double ExposedRidgeElevationMeters = 1800.0;

    public static TrailClass Classify(
        string? highway,
        string? surface,
        string? sacScale,
        string? trackType,
        double meanElevationMeters)
    {
        string? hw = Normalize(highway);
        string? surf = Normalize(surface);
        string? sac = Normalize(sacScale);
        string? track = Normalize(trackType);

        if (sac is "demanding_mountain_hiking" or "alpine_hiking" or "demanding_alpine_hiking" or "difficult_alpine_hiking")
        {
            return TrailClass.DemandingAlpine;
        }

        if (sac == "mountain_hiking" ||
            surf is "rock" or "scree" or "boulders" or "stone" or "pebblestone" or "unhewn_cobblestone" or "roots")
        {
            return TrailClass.RockyOrRidgeAbove1800m;
        }

        if (hw is "tertiary" or "unclassified" or "residential" or "service" or "pedestrian" or "living_street" or "cycleway")
        {
            return TrailClass.TrackOrPaved;
        }

        if (hw != "steps" &&
            surf is "asphalt" or "paved" or "concrete" or "concrete:plates" or "paving_stones" or "sett" or "cobblestone")
        {
            return TrailClass.TrackOrPaved;
        }

        if (hw is "track" or "footway" &&
            (surf is "gravel" or "fine_gravel" or "compacted" || track is "grade1" or "grade2"))
        {
            return TrailClass.TrackOrPaved;
        }

        if (IsExposedRidge(meanElevationMeters))
        {
            return TrailClass.RockyOrRidgeAbove1800m;
        }

        return TrailClass.ForestPathBelow1800m;
    }

    public static bool IsExposedRidge(double meanElevationMeters) =>
        meanElevationMeters > ExposedRidgeElevationMeters;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
}
