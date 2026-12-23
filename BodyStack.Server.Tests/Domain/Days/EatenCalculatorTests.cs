using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Meals;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Days;

public sealed class EatenCalculatorTests
{
    [Fact]
    public void Products_add_up_to_meals_and_meals_to_the_day()
    {
        var eaten = EatenCalculator.Calculate([Meal("breakfast", 300, 120), Meal("dinner", 800)])!;

        Assert.Equal(1220, eaten.Kilocalories);
        Assert.Equal([420, 800], eaten.Meals.Select(meal => meal.Kilocalories));
        Assert.Equal([300, 120], eaten.Meals[0].Items.Select(item => item.Kilocalories));
    }

    [Fact]
    public void Decimals_are_rounded_once_for_the_whole_day()
    {
        // Rounded one by one, the four products would give 400 kcal instead of 402.
        var eaten = EatenCalculator.Calculate([Meal("breakfast", 100.4m, 100.4m), Meal("dinner", 100.4m, 100.4m)])!;

        Assert.Equal(402, eaten.Kilocalories);
        Assert.Equal(402, eaten.Meals.Sum(meal => meal.Kilocalories));
        Assert.All(eaten.Meals, meal => Assert.Equal(meal.Kilocalories, meal.Items.Sum(item => item.Kilocalories)));
        Assert.All(eaten.Meals.SelectMany(meal => meal.Items), item => Assert.InRange(item.Kilocalories, 100, 101));
    }

    [Fact]
    public void Meals_without_products_are_left_out()
    {
        var eaten = EatenCalculator.Calculate([Meal("breakfast", 300), Meal("lunch")])!;

        Assert.Equal("breakfast", Assert.Single(eaten.Meals).Key);
    }

    [Fact]
    public void A_day_without_products_has_no_number_rather_than_zero()
    {
        Assert.Null(EatenCalculator.Calculate([Meal("breakfast"), Meal("lunch")]));
    }

    private static Meal Meal(string key, params decimal[] energy)
        => new(key, key, energy.Select(kilocalories => new MealItem("Product", new(kilocalories, 0, 0, 0, 0, 0, 0))).ToList());
}
