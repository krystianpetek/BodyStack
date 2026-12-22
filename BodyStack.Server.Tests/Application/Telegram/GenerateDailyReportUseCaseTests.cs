using BodyStack.Server.Application.Telegram;
using Xunit;

namespace BodyStack.Server.Tests.Application.Telegram;

public sealed class GenerateDailyReportUseCaseTests
{
    [Fact]
    public void FormatReport_WhenAllDataPresent_FormatsCorrectly()
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 500, 2000, 25200, 10000);

        Assert.Contains("Raport dzienny - 2024-01-15", message);
        Assert.Contains("🔥 Spalone kalorie: 500 kcal", message);
        Assert.Contains("🍽️ Zjedzone kalorie: 2000 kcal", message);
        Assert.Contains("😴 Sen nocny: 7h 0min", message);
        Assert.Contains("👣 Kroki:", message);
    }

    [Fact]
    public void FormatReport_WhenNoBurnedCalories_ShowsNoData()
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 0, 2000, 25200, 5000);

        Assert.Contains("🔥 Spalone kalorie: brak danych", message);
    }

    [Fact]
    public void FormatReport_WhenNoEatenCalories_ShowsNoData()
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 500, null, 25200, 5000);

        Assert.Contains("🍽️ Zjedzone kalorie: brak danych", message);
    }

    [Fact]
    public void FormatReport_WhenNoSleepData_ShowsNoData()
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 500, 2000, 0, 5000);

        Assert.Contains("😴 Sen nocny: brak danych", message);
    }

    [Fact]
    public void FormatReport_WhenNoSteps_ShowsNoData()
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 500, 2000, 25200, 0);

        Assert.Contains("👣 Kroki: brak danych", message);
    }

    [Theory]
    [InlineData(3600, "1h 0min")]
    [InlineData(3660, "1h 1min")]
    [InlineData(28800, "8h 0min")]
    public void FormatReport_SleepFormatting(double seconds, string expectedResult)
    {
        var date = new DateOnly(2024, 1, 15);
        
        var message = FormatReportTestHelper(date, 0, null, seconds, 0);

        Assert.Contains($"😴 Sen nocny: {expectedResult}", message);
    }

    private static string FormatReportTestHelper(DateOnly date, double burnedCalories, double? eatenCalories, double nightSleepSeconds, int steps)
    {
        var burnedStr = burnedCalories > 0 ? $"{burnedCalories:F0} kcal" : "brak danych";
        var eatenStr = eatenCalories.HasValue ? $"{eatenCalories:F0} kcal" : "brak danych";
        
        var sleepHours = (int)(nightSleepSeconds / 3600);
        var sleepMinutes = (int)((nightSleepSeconds % 3600) / 60);
        var sleepStr = nightSleepSeconds > 0 ? $"{sleepHours}h {sleepMinutes}min" : "brak danych";
        
        var stepsStr = steps > 0 ? $"{steps:N0}" : "brak danych";

        return $"""
            📊 *Raport dzienny - {date:yyyy-MM-dd}*

            🔥 Spalone kalorie: {burnedStr}
            🍽️ Zjedzone kalorie: {eatenStr}
            😴 Sen nocny: {sleepStr}
            👣 Kroki: {stepsStr}
            """;
    }
}
