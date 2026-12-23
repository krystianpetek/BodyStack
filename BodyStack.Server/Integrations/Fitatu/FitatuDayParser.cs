using System.Globalization;
using System.Text.Json;
using BodyStack.Server.Domain.Meals;

namespace BodyStack.Server.Integrations.Fitatu;

/// <summary>Reads the meals out of Fitatu's day plan.</summary>
/// <remarks>The "eaten" flag on items is ignored on purpose: an entry counts as eaten as soon as it exists.</remarks>
public static class FitatuDayParser
{
    public static IReadOnlyList<Meal> Parse(JsonElement root)
    {
        if (!root.TryGetProperty("dietPlan", out var dietPlan) || dietPlan.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The Fitatu day has no 'dietPlan' object.");
        }

        return dietPlan.EnumerateObject()
            .Where(meal => meal.Value.ValueKind == JsonValueKind.Object)
            .Select(meal => new Meal(WithoutNul(meal.Name), GetString(meal.Value, "mealName") ?? WithoutNul(meal.Name), ParseItems(meal.Value)))
            .ToList();
    }

    private static List<MealItem> ParseItems(JsonElement meal)
    {
        if (!meal.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return items.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object)
            .Select(item => new MealItem(
                GetString(item, "name") ?? "",
                new Nutrients(
                    GetDecimal(item, "energy"),
                    GetDecimal(item, "protein"),
                    GetDecimal(item, "fat"),
                    GetDecimal(item, "carbohydrate"),
                    GetDecimal(item, "fiber"),
                    GetDecimal(item, "sugars"),
                    GetDecimal(item, "salt"))))
            .ToList();
    }

    private static decimal GetDecimal(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return 0;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDecimal(out var number) ? number : (decimal)value.GetDouble(),
            JsonValueKind.String => decimal.TryParse(value.GetString(), CultureInfo.InvariantCulture, out var number) ? number : 0,
            _ => 0,
        };
    }

    private static string? GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? WithoutNul(value.GetString()!) : null;

    /// <summary>PostgreSQL cannot store this character, and it means nothing in a name.</summary>
    private static string WithoutNul(string text) => text.Replace("\0", "");
}
