namespace BodyStack.Server.Domain.Services;

/// <summary>Estimates resting energy with the Mifflin-St Jeor equation.</summary>
public static class BmrCalculator
{
    /// <returns>Resting energy in kcal for 24 hours.</returns>
    public static double CalculateBmr(double weightKg, double heightCm, int age, string? gender)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weightKg);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightCm);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(age);

        var bmr = (10 * weightKg) + (6.25 * heightCm) - (5 * age);

        return string.Equals(gender, "female", StringComparison.OrdinalIgnoreCase) ? bmr - 161 : bmr + 5;
    }
}
