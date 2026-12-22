using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Domain.Days;

/// <summary>Adds up the products of a day.</summary>
/// <remarks>
/// Fitatu gives energy with decimals. The day's total is rounded once, and then shared out between meals and products
/// in whole kcal. So the total stays as exact as it can be, and every product stays within 1 kcal of Fitatu.
/// </remarks>
public static class EatenCalculator
{
    /// <returns>Null when nothing was entered. Meals without products are left out.</returns>
    public static Eaten? Calculate(IEnumerable<Meal> meals)
    {
        var entered = meals.Where(meal => meal.Items.Count > 0).ToList();
        if (entered.Count == 0)
        {
            return null;
        }

        var totals = entered.Select(meal => meal.GetTotals()).ToList();
        var day = Nutrients.Sum(totals);
        var energyByMeal = WholeNumbers.Split(WholeNumbers.Round(day.Energy), totals.Select(total => total.Energy).ToList());

        return new Eaten(day, entered.Zip(energyByMeal, ShareOut).ToList());
    }

    private static EatenMeal ShareOut(Meal meal, int kilocalories)
    {
        var energyByItem = WholeNumbers.Split(kilocalories, meal.Items.Select(item => item.Nutrients.Energy).ToList());
        return new EatenMeal(meal.Key, meal.Name, meal.Items.Zip(energyByItem, (item, energy) => new EatenItem(item.Name, energy)).ToList());
    }
}
