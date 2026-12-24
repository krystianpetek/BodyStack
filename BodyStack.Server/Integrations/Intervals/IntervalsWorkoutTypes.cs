using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Integrations.Intervals;

/// <summary>The names intervals.icu uses for kinds of sport, in the app's own words.</summary>
public static class IntervalsWorkoutTypes
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Run"] = "running",
        ["VirtualRun"] = "treadmill",
        ["TrailRun"] = "trail_running",
        ["Walk"] = "walking",
        ["Hike"] = "hiking",
        ["Ride"] = "cycling",
        ["EBikeRide"] = "cycling",
        ["GravelRide"] = "cycling",
        ["TrackRide"] = "cycling",
        ["Velomobile"] = "cycling",
        ["Handcycle"] = "cycling",
        ["Cyclocross"] = "cycling",
        ["VirtualRide"] = "indoor_cycling",
        ["MountainBikeRide"] = "mountain_biking",
        ["EMountainBikeRide"] = "mountain_biking",
        ["Swim"] = "swimming",
        ["OpenWaterSwim"] = "open_water_swimming",
        ["WeightTraining"] = "gym",
        ["Workout"] = "fitness_class",
        ["HighIntensityIntervalTraining"] = "circuit_training",
        ["Crossfit"] = "crossfit",
        ["Yoga"] = "yoga",
        ["Pilates"] = "stretching",
        ["Elliptical"] = "cross_trainer",
        ["Rowing"] = "rowing",
        ["VirtualRow"] = "indoor_rowing",
        ["Kayaking"] = "kayaking",
        ["Canoeing"] = "canoeing",
        ["StandUpPaddling"] = "stand_up_paddling",
        ["Sail"] = "sailing",
        ["NordicSki"] = "cross_country_skiing",
        ["RollerSki"] = "roller_skating",
        ["InlineSkate"] = "roller_skating",
        ["BackcountrySki"] = "ski_touring",
        ["AlpineSki"] = "downhill_skiing",
        ["Snowboard"] = "snowboarding",
        ["Snowshoe"] = "snowshoeing",
        ["IceSkate"] = "ice_skating",
        ["Hockey"] = "ice_hockey",
        ["RockClimbing"] = "climbing",
        ["Golf"] = "golf",
        ["Soccer"] = "soccer",
        ["Tennis"] = "tennis",
        ["TableTennis"] = "table_tennis",
        ["Badminton"] = "badminton",
        ["Squash"] = "squash",
        ["Padel"] = "padel",
    };

    public static string GetKey(string? type) => type is null ? SuuntoWorkoutTypes.Other : Keys.GetValueOrDefault(type, SuuntoWorkoutTypes.Other);

    /// <summary>The race page plans only runs. A race without a kind of sport may well be one.</summary>
    public static bool MayBeRun(string? type) => string.IsNullOrEmpty(type) || GetKey(type) is "running" or "trail_running" or "treadmill";
}
