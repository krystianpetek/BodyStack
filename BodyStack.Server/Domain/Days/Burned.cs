using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

/// <summary>A workout and the energy it adds to one particular day.</summary>
public sealed record BurnedWorkout(Workout Workout, int Kilocalories);

/// <summary>The energy above rest of one activity sample.</summary>
/// <param name="Time">The part of the sample that lies within the day.</param>
/// <param name="Kilocalories">Everything the sample recorded in that time.</param>
/// <param name="DuringWorkouts">The part of it that a workout already covers.</param>
public sealed record BurnedSample(TimeRange Time, double Kilocalories, double DuringWorkouts);

/// <summary>How much resting energy a day has room for.</summary>
/// <param name="PerDay">Resting energy for 24 hours, in kcal.</param>
/// <param name="Time">The time outside workouts.</param>
public sealed record RestingBasis(double PerDay, TimeSpan Time);

/// <summary>
/// Energy used during a day, in whole kcal, with every step that leads to it. The total is worked out from the steps,
/// so an explanation that shows them always adds up.
/// </summary>
/// <param name="InSamples">What the activity samples recorded, including the time of workouts.</param>
/// <param name="Overlap">The part of <paramref name="InSamples"/> that would count twice, because workouts cover it.</param>
/// <param name="Period">The day, or the part of it that has already passed.</param>
public sealed record Burned(
    int InSamples,
    int Overlap,
    int Resting,
    IReadOnlyList<BurnedWorkout> Workouts,
    TimeRange Period,
    RestingBasis RestingBasis,
    IReadOnlyList<BurnedSample> Samples)
{
    public int DailyMovement => InSamples - Overlap;

    public int InWorkouts => Workouts.Sum(w => w.Kilocalories);

    public int Kilocalories => InSamples + InWorkouts - Overlap + Resting;
}
