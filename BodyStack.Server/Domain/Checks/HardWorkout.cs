using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Checks;

public enum LoadMeasure
{
    TrainingStressScore,
    Kilocalories,
}

/// <summary>
/// What counts as a hard workout for one person: one with a load that only the hardest quarter of their own workouts
/// reaches. What is hard for a beginner is easy for somebody else, so there is no fixed limit.
/// </summary>
/// <param name="AtLeast">The load from which a workout is hard.</param>
/// <param name="Workouts">How many workouts it was worked out from.</param>
public sealed record HardWorkout(LoadMeasure Measure, double AtLeast, int Workouts)
{
    private const double HardestShare = 0.25;

    /// <returns>Null when there is nothing to tell hard from easy by.</returns>
    public static HardWorkout? From(IReadOnlyCollection<WorkoutRecord> workouts)
    {
        // The stress score considers both length and effort. Energy stands in for it when most workouts have none.
        var measure = workouts.Count(w => w.TrainingStressScore is not null) >= workouts.Count(w => w.Kilocalories is not null)
            ? LoadMeasure.TrainingStressScore
            : LoadMeasure.Kilocalories;

        var loads = workouts.Select(w => LoadOf(w, measure)).OfType<double>().OrderDescending().ToList();
        return loads.Count == 0 ? null : new HardWorkout(measure, loads[(int)Math.Ceiling(loads.Count * HardestShare) - 1], loads.Count);
    }

    /// <returns>Null when the load of the workout was not measured.</returns>
    public bool? Includes(WorkoutRecord workout) => LoadOf(workout, Measure) is { } load ? load >= AtLeast : null;

    private static double? LoadOf(WorkoutRecord workout, LoadMeasure measure)
        => measure == LoadMeasure.TrainingStressScore ? workout.TrainingStressScore : workout.Kilocalories;
}
