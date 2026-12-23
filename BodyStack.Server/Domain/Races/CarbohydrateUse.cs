namespace BodyStack.Server.Domain.Races;

/// <summary>How much of the energy comes from carbohydrate, and how much of it there is to begin with.</summary>
/// <remarks>Every number is explained, with its source, in docs/RACE-MODEL.md.</remarks>
public static class CarbohydrateUse
{
    /// <summary>Energy of a gram of glycogen, in kcal.</summary>
    public const double KilocaloriesPerGram = 4.15;

    private const double KilocaloriesPerGramOfFat = 9.75;

    /// <summary>The studies behind the regression rarely went on for longer.</summary>
    private const double LongestMinutes = 180;

    /// <summary>What one kind of sugar gives at most, in grams a minute.</summary>
    public const double MaxFromGelsPerMinute = 1;

    /// <summary>Regression over 99 studies: Rothschild et al. 2022, model II, doi:10.1007/s40279-022-01727-7.</summary>
    /// <returns>The respiratory exchange ratio: 1 when only carbohydrate is used, about 0.7 when only fat is.</returns>
    public static double ExchangeRatio(FuelHabits habits, double maxOxygen, double intensity, double minutes, double gelGramsPerHour)
    {
        var duration = Math.Min(minutes, LongestMinutes);
        return 0.912
            + (0.0058 * habits.CarbohydratePerKilogram)
            - (0.0129 * habits.FatPerKilogram)
            + (0.0002 * habits.BreakfastCarbohydrate)
            + (0.0007 * gelGramsPerHour)
            - (0.0004 * duration)
            + (0.0008 * 100 * intensity)
            + (0.0328 * habits.MaleShare)
            - (0.0012 * habits.Age)
            - (0.0013 * maxOxygen)
            + (6.0e-7 * duration * gelGramsPerHour)
            - (0.0004 * habits.MaleShare * gelGramsPerHour);
    }

    /// <summary>Jeukendrup and Wallis 2005, for moderate to high intensity, doi:10.1055/s-2004-830512.</summary>
    /// <returns>The share of energy that comes from carbohydrate, from 0 to 1.</returns>
    public static double ShareOfEnergy(double exchangeRatio)
    {
        var carbohydrate = Math.Max(0, (4.210 * exchangeRatio) - 2.962) * KilocaloriesPerGram;
        var fat = Math.Max(0, 1.695 - (1.701 * exchangeRatio)) * KilocaloriesPerGramOfFat;
        return carbohydrate / (carbohydrate + fat);
    }
}

/// <summary>What the share of carbohydrate depends on besides the running itself.</summary>
/// <param name="CarbohydratePerKilogram">Eaten the day before, in grams per kilogram of body mass.</param>
/// <param name="FatPerKilogram">Eaten in a day, in grams per kilogram of body mass.</param>
/// <param name="BreakfastCarbohydrate">Eaten in the last four hours before the start, in grams.</param>
/// <param name="MaleShare">1 for men, 0 for women, 0.5 when it is not known.</param>
public sealed record FuelHabits(
    double CarbohydratePerKilogram, double FatPerKilogram, double BreakfastCarbohydrate, double Age, double MaleShare);

/// <summary>The carbohydrate stored in the liver and in the muscles of the legs.</summary>
public static class CarbohydrateStore
{
    /// <summary>In mmol per kilogram of dry muscle: the average between people in Jones et al. 2026, table of results.</summary>
    public const double GlycogenDeviation = 101;

    /// <summary>Leg muscle as a share of body mass, and how much it differs between runners (Rapoport 2010).</summary>
    public const double LegMuscleShare = 0.214;
    public const double LegMuscleDeviation = 0.025;

    /// <summary>Areta and Hopkins 2018: after emptying the muscles and eating little carbohydrate.</summary>
    private const double LowestGlycogen = 209;

    private const double MostUsefulIntake = 10;

    /// <summary>
    /// A unit of glycogen. It is glucose without a molecule of water, so it weighs less than glucose (180.16). What is
    /// used is counted in grams of glycogen as well, see <see cref="CarbohydrateUse.KilocaloriesPerGram"/>.
    /// </summary>
    private const double GramsPerMillimole = 0.16214;
    private const double DryShareOfMuscle = 0.23;

    // Rapoport 2010: after normal meals the liver holds 270 mmol per kilogram, and it weighs 2.5 percent of the body.
    private const double LiverGramsPerKilogram = 0.025 * 270 * GramsPerMillimole;

    /// <summary>
    /// Jones et al. 2026, doi:10.1111/sms.70312: 460.9, 506.1 and 635.5 mmol after 6, 8 and 10 g of carbohydrate per
    /// kilogram a day. This is the straight line through them, which below 6 g is an extension of what was measured.
    /// </summary>
    /// <returns>In mmol per kilogram of dry muscle.</returns>
    public static double MuscleGlycogen(double carbohydratePerKilogram)
        => Math.Max(LowestGlycogen, 534.2 + (43.65 * (Math.Min(carbohydratePerKilogram, MostUsefulIntake) - 8)));

    /// <returns>In grams, for the whole body.</returns>
    public static double Grams(double bodyKilograms, double muscleGlycogen, double legMuscleShare)
        => bodyKilograms * (LiverGramsPerKilogram + (muscleGlycogen * GramsPerMillimole * DryShareOfMuscle * legMuscleShare));
}
