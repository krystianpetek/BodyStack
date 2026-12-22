using BodyStack.Server.Domain.Services;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>The made-up person in the demo, who trains for a mountain half marathon.</summary>
internal static class DemoPerson
{
    public const double RestingHeartRate = 48;
    public const double MaxHeartRate = 188;

    /// <summary>The most energy this person can use while running, as a multiple of resting energy.</summary>
    public const double MaxEffort = 15.2;

    public static readonly BodyProfile Body = new(WeightKg: 74, HeightCm: 178, new DateOnly(1992, 4, 18), "MALE");

    /// <summary>How much more energy the watch reports than the body really uses.</summary>
    public const double WatchOverstatement = 1.06;

    private const double KilocaloriesPerKilogram = 7700;

    /// <summary>Weight goes up and down this much around the average over a year. It is highest at the end of winter.</summary>
    private const double SeasonalKilograms = 0.9;
    private const double HeaviestDay = 60;

    /// <summary>What the body weighs, without the daily ups and downs of a scale.</summary>
    public static double WeightOn(DateOnly date)
        => Body.WeightKg + (SeasonalKilograms * DemoRhythm.Season(date, HeaviestDay));

    /// <summary>What has to be eaten beyond the energy really used for the weight to change as it does.</summary>
    public static double SurplusOn(DateOnly date)
        => -KilocaloriesPerKilogram * SeasonalKilograms * DemoRhythm.YearlyTurn
            * Math.Sin((date.DayNumber - HeaviestDay) * DemoRhythm.YearlyTurn);

    /// <returns>What the scale shows in the morning. Null when nobody stepped on it.</returns>
    public static decimal? ScaleOn(DateOnly date)
        => new DemoDice(date, DemoPurpose.Weight).Chance(0.14)
            ? null
            : Math.Round((decimal)(WeightOn(date) + (0.9 * DemoRhythm.Scale(date))), 1);

    public static double RestingPerDay(DateOnly date)
        => BmrCalculator.CalculateBmr(Body.WeightKg, Body.HeightCm, Body.GetAge(date), Body.Gender);
}
