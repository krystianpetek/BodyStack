using System.Text.Json;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Integrations.Fitatu;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>Answers with the demo's meals in Fitatu's own format, so they go through the real parser. Never uses the network.</summary>
internal sealed class DemoFitatuClient(DemoStory story) : IFitatuClient
{
    public Task<FitatuLogin> LoginAsync(string username, string password, CancellationToken cancellationToken)
        => throw new NotSupportedException("The demo cannot be connected to Fitatu.");

    public Task<FitatuLogin> RefreshTokenAsync(string userId, string refreshToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("The demo cannot be connected to Fitatu.");

    public Task<IReadOnlyList<Meal>> GetMealsAsync(
        string userId, DateOnly date, string token, CancellationToken cancellationToken)
    {
        var answer = new
        {
            dietPlan = story.GetMeals(date).ToDictionary(
                meal => meal.Key,
                meal => new { mealName = meal.Name.Localized, items = meal.Items.Select(ToJson) }),
        };

        return Task.FromResult(FitatuDayParser.Parse(JsonSerializer.SerializeToElement(answer)));
    }

    private static object ToJson(DemoMealItem item)
    {
        var nutrients = item.Food.NutrientsIn(item.Grams);
        return new
        {
            name = item.Food.Name.Localized,
            energy = nutrients.Energy,
            protein = nutrients.Protein,
            fat = nutrients.Fat,
            carbohydrate = nutrients.Carbohydrate,
            fiber = nutrients.Fiber,
            sugars = nutrients.Sugars,
            salt = nutrients.Salt,
            eaten = true,
        };
    }
}
