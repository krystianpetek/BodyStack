using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Domain.Days;

public sealed record EatenItem(string Name, int Kilocalories);

public sealed record EatenMeal(string Key, string Name, IReadOnlyList<EatenItem> Items)
{
    public int Kilocalories => Items.Sum(item => item.Kilocalories);
}

/// <summary>
/// Everything eaten during a day. Energy is in whole kcal and the total is worked out from the products, so an
/// explanation that shows them always adds up.
/// </summary>
public sealed record Eaten(Nutrients Nutrients, IReadOnlyList<EatenMeal> Meals)
{
    public int Kilocalories => Meals.Sum(meal => meal.Kilocalories);
}
