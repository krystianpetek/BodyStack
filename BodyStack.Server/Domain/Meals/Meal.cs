namespace BodyStack.Server.Domain.Meals;

public sealed record MealItem(string Name, Nutrients Nutrients);

/// <param name="Key">Stable key from Fitatu, such as "second_breakfast".</param>
public sealed record Meal(string Key, string Name, IReadOnlyList<MealItem> Items)
{
    public Nutrients GetTotals() => Nutrients.Sum(Items.Select(item => item.Nutrients));
}
