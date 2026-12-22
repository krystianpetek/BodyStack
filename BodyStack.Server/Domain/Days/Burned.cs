using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

/// <summary>A workout and the energy it adds to one particular day.</summary>
public sealed record BurnedWorkout(Workout Workout, int Kilocalories);

/// <summary>Energy used during a day, in whole kcal, so the parts always add up to the total.</summary>
public sealed record Burned(int Resting, int DailyMovement, IReadOnlyList<BurnedWorkout> Workouts)
{
    public int Kilocalories => Resting + DailyMovement + Workouts.Sum(w => w.Kilocalories);
}
