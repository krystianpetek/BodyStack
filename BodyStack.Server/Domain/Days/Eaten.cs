using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Domain.Days;

public sealed record EatenItem(string Name, int Kilocalories);

public sealed record EatenMeal(string Key, string Name, IReadOnlyList<EatenItem> Items)
{
    public int Kilocalories => Items.Sum(item => item.Kilocalories);
}

/// <summary>Where the energy of a day comes from. A day has only one source, and never a part from each.</summary>
public enum EatenSource
{
    Fitatu,

    /// <summary>One total for the day, without meals. Used only when there is nothing from Fitatu (ADR 0008).</summary>
    Intervals,
}

/// <summary>What intervals.icu says was eaten during a day. In grams, and null when it does not say.</summary>
public sealed record EatenTotal(int Kilocalories, decimal? Protein, decimal? Fat, decimal? Carbohydrate);

/// <summary>
/// Everything eaten during a day. Energy is in whole kcal and the total is worked out from the products, so an
/// explanation that shows them always adds up.
/// </summary>
public sealed record Eaten(Nutrients Nutrients, IReadOnlyList<EatenMeal> Meals)
{
    /// <summary>Set instead of the meals when the day comes from intervals.icu.</summary>
    public EatenTotal? Total { get; private init; }

    public EatenSource Source => Total is null ? EatenSource.Fitatu : EatenSource.Intervals;

    public int Kilocalories => Total?.Kilocalories ?? Meals.Sum(meal => meal.Kilocalories);

    public decimal? Protein => Total is null ? Nutrients.Protein : Total.Protein;

    public decimal? Fat => Total is null ? Nutrients.Fat : Total.Fat;

    public decimal? Carbohydrate => Total is null ? Nutrients.Carbohydrate : Total.Carbohydrate;

    public static Eaten FromTotal(EatenTotal total) => new(Nutrients.Zero, []) { Total = total };
}
