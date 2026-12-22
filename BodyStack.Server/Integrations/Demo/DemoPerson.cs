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

    public static double RestingPerDay(DateOnly date)
        => BmrCalculator.CalculateBmr(Body.WeightKg, Body.HeightCm, Body.GetAge(date), Body.Gender);
}
