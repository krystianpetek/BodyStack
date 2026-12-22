namespace BodyStack.Server.Integrations.Demo;

/// <summary>
/// Numbers that look like chance but are spread evenly over any few weeks and any day of the week. A comparison of two
/// groups of days then shows the relations the story really has, and none that came about by accident.
/// </summary>
/// <remarks>Multiples of an irrational number, without their whole part, never bunch up.</remarks>
internal static class DemoRhythm
{
    private const double GoldenRatio = 0.6180339887498949;
    private const double RootOfTwo = 0.4142135623730951;
    private const double RootOfThree = 0.7320508075688772;
    private const double RootOfFive = 0.2360679774997897;
    private const double RootOfSeven = 0.6457513110645906;
    private const double RootOfEleven = 0.3166247903553998;
    private const double RootOfThirteen = 0.6055512754639891;

    public static bool IsLateSession(DateOnly date) => Position(date, RootOfTwo) < 0.3;

    public static bool IsLateLongRun(DateOnly date) => date.Month is >= 6 and <= 8 && Position(date, RootOfTwo) < 0.5;

    public static bool HasNap(DateOnly date) => Position(date, RootOfThree) < 0.2;

    /// <summary>Whether the person makes up for a long run at once, instead of over the next days.</summary>
    public static bool IsRefuelled(DateOnly date) => Position(date, RootOfFive) < 0.5;

    public static bool IsLightEatingDay(DateOnly date) => Position(date, RootOfSeven) < 0.075;

    /// <returns>From -1 to 1, most often near 0.</returns>
    public static double HeartRateVariability(DateOnly date) => Bell(Position(date, GoldenRatio));

    /// <inheritdoc cref="HeartRateVariability"/>
    public static double LowestHeartRate(DateOnly date) => Bell(Position(date, RootOfEleven));

    /// <inheritdoc cref="HeartRateVariability"/>
    public static double DeepSleep(DateOnly date) => Bell(Position(date, RootOfThirteen));

    /// <inheritdoc cref="HeartRateVariability"/>
    public static double SleepLength(DateOnly date) => Bell(Position(date, RootOfSeven));

    /// <inheritdoc cref="HeartRateVariability"/>
    public static double Scale(DateOnly date) => Bell(Position(date, RootOfFive));

    /// <summary>A wave that comes back every year. Its top is <paramref name="topDay"/> days after new year.</summary>
    public static double Season(DateOnly date, double topDay) => Math.Cos((date.DayNumber - topDay) * YearlyTurn);

    /// <summary>In radians per day.</summary>
    public const double YearlyTurn = Math.Tau / 365.2425;

    private static double Position(DateOnly date, double step) => date.DayNumber * step % 1;

    /// <summary>Turns an even spread into one that is dense in the middle.</summary>
    private static double Bell(double position)
    {
        var fromMiddle = (2 * position) - 1;
        return Math.Sign(fromMiddle) * (1 - Math.Sqrt(1 - Math.Abs(fromMiddle)));
    }
}
