using BodyStack.Server.Application.Days;
using BodyStack.Server.Domain.Meals;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class MealsCsvTests
{
    [Fact]
    public void A_day_without_food_has_empty_values_instead_of_zeros()
    {
        var meal = new Meal("breakfast", "Breakfast", [new("Porridge", new(520, 20, 10, 80, 9, 12, 0.4m))]);

        var csv = MealsCsv.Build([(new(2026, 12, 1), [meal]), (new(2026, 12, 2), []), (new(2026, 12, 3), [meal with { Items = [] }])]);

        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToList();
        Assert.Equal("2026-12-01,520.0,20.0,10.0,80.0,9.0,12.0,0.4", lines[1]);
        Assert.Equal("2026-12-02,,,,,,,", lines[2]);
        Assert.Equal("2026-12-03,,,,,,,", lines[3]);
        Assert.All(lines, line => Assert.Equal(lines[0].Count(c => c == ','), line.Count(c => c == ',')));
    }
}
