using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

/// <summary>Adds up resting energy, daily movement and workouts so that no calorie is counted twice.</summary>
/// <remarks>
/// Suunto reports a workout's calories including resting energy, and its activity samples also cover the time of
/// workouts. So while a workout lasts only the workout counts; resting energy and samples count for the rest of the time.
/// </remarks>
public static class BurnedCalculator
{
    /// <param name="period">The day, or the part of it that has already passed.</param>
    /// <param name="restingPerDay">Resting energy for 24 hours.</param>
    /// <returns>Null when the watch recorded nothing in the period.</returns>
    public static Burned? Calculate(
        TimeRange period,
        double restingPerDay,
        IReadOnlyList<ActivitySample> activity,
        IReadOnlyList<Workout> workouts)
    {
        var samplesInPeriod = activity.Where(s => s.Time.Overlaps(period)).ToList();
        var workoutsInPeriod = workouts.Where(w => w.Time.Overlaps(period)).OrderBy(w => w.Start).ToList();

        if (samplesInPeriod.Count == 0 && workoutsInPeriod.Count == 0)
        {
            return null;
        }

        var workoutTime = AssignWorkoutTime(period, workoutsInPeriod);

        var restingBasis = new RestingBasis(restingPerDay, period.Length - Sum(workoutTime.Select(t => t.Time.Length)));
        var resting = restingPerDay * restingBasis.Time.TotalDays;

        var samples = samplesInPeriod.Select(sample =>
        {
            var insidePeriod = sample.Time.Intersect(period);
            var duringWorkouts = Sum(workoutTime.Select(t => t.Time.Intersect(insidePeriod).Length));
            return new BurnedSample(
                insidePeriod,
                sample.Kilocalories * (insidePeriod.Length / ActivitySample.Length),
                sample.Kilocalories * (duringWorkouts / ActivitySample.Length));
        }).ToList();

        // Rounding the sum and what stays of it keeps the overlap whole, and daily movement as exact as it can be.
        var inSamples = Round(samples.Sum(s => s.Kilocalories));
        var dailyMovement = Round(samples.Sum(s => s.Kilocalories - s.DuringWorkouts));

        var burnedWorkouts = workoutsInPeriod
            .Select(workout => new BurnedWorkout(
                workout,
                Round(workoutTime.Where(t => t.Workout == workout).Sum(t => EnergyPerHour(workout) * t.Time.Length.TotalHours))))
            .ToList();

        return new Burned(inSamples, inSamples - dailyMovement, Round(resting), burnedWorkouts, period, restingBasis, samples);
    }

    /// <summary>
    /// Splits the period at every workout's start and end, and gives each piece to one workout. Where workouts overlap,
    /// the one using more energy per hour wins. A workout without calories gets no time, so the samples and resting
    /// energy for that time still count.
    /// </summary>
    private static List<(TimeRange Time, Workout Workout)> AssignWorkoutTime(TimeRange period, IEnumerable<Workout> workouts)
    {
        var withCalories = workouts.Where(w => w.Kilocalories > 0).ToList();

        var edges = withCalories
            .Select(w => w.Time.Intersect(period))
            .SelectMany(time => new[] { time.Start, time.End })
            .Distinct()
            .Order()
            .ToList();

        var assigned = new List<(TimeRange, Workout)>();
        foreach (var (start, end) in edges.Zip(edges.Skip(1)))
        {
            var piece = new TimeRange(start, end);
            var workout = withCalories.Where(w => w.Time.Overlaps(piece)).MaxBy(EnergyPerHour);
            if (workout is not null)
            {
                assigned.Add((piece, workout));
            }
        }

        return assigned;
    }

    private static double EnergyPerHour(Workout workout) => (workout.Kilocalories ?? 0) / workout.Duration.TotalHours;

    private static TimeSpan Sum(IEnumerable<TimeSpan> lengths) => lengths.Aggregate(TimeSpan.Zero, (a, b) => a + b);

    private static int Round(double kilocalories) => (int)Math.Round(kilocalories, MidpointRounding.AwayFromZero);
}
