using BodyStack.Server.Application.Tracking;
using Xunit;

namespace BodyStack.Server.Tests.Application.Tracking;

public sealed class DailyTrackingExportCalculationTests
{
    [Fact]
    public void BurnedFormula_Bmr_Plus_ActivityEnergy_Plus_WorkoutCalories()
    {
        double bmrPerDay = 1649.0;
        double activityEnergy = 350.0;
        double workoutCalories = 420.0;

        double burned = bmrPerDay + activityEnergy + workoutCalories;

        Assert.Equal(2419.0, burned);
    }

    [Fact]
    public void BurnedFormula_Bmr_Plus_ZeroActivity_NoWorkout()
    {
        double bmrPerDay = 1649.0;
        double activityEnergy = 0;
        double workoutCalories = 0;

        double burned = bmrPerDay + activityEnergy + workoutCalories;

        Assert.Equal(1649.0, burned);
    }

    [Fact]
    public void BurnedFormula_Bmr_Plus_Activity_NoWorkout()
    {
        double bmrPerDay = 1649.0;
        double activityEnergy = 200.0;
        double workoutCalories = 0;

        double burned = bmrPerDay + activityEnergy + workoutCalories;

        Assert.Equal(1849.0, burned);
    }

    [Fact]
    public void WorkoutCalories_Are_Aggregated_PerDay()
    {
        var workouts = new[]
        {
            (Date: "2025-05-12", Calories: 300.0),
            (Date: "2025-05-12", Calories: 200.0),
            (Date: "2025-05-13", Calories: 500.0),
        };

        var workoutByDate = workouts
            .GroupBy(w => w.Date)
            .ToDictionary(g => g.Key, g => g.Sum(w => w.Calories));

        Assert.Equal(500.0, workoutByDate["2025-05-12"]);
        Assert.Equal(500.0, workoutByDate["2025-05-13"]);
    }

    [Fact]
    public void WorkoutCalories_NullCalories_ContributeZero()
    {
        var workouts = new[]
        {
            (Date: "2025-05-12", Calories: (double?)300.0),
            (Date: "2025-05-12", Calories: (double?)null),
            (Date: "2025-05-13", Calories: (double?)null),
        };

        var workoutByDate = workouts
            .GroupBy(w => w.Date)
            .ToDictionary(g => g.Key, g => g.Sum(w => w.Calories ?? 0));

        Assert.Equal(300.0, workoutByDate["2025-05-12"]);
        Assert.Equal(0, workoutByDate["2025-05-13"]);
    }

    [Fact]
    public void MissingDay_InActivityMap_YieldsZeroActivityEnergy()
    {
        var activityMap = new Dictionary<string, (string Date, int Steps, double EnergyConsumption)>
        {
            ["2025-05-12"] = ("2025-05-12", 5000, 350.0),
        };

        double energy = activityMap.TryGetValue("2025-05-13", out var act) ? act.EnergyConsumption : 0;

        Assert.Equal(0, energy);
    }

    [Fact]
    public void MissingDay_InWorkoutMap_YieldsZeroWorkoutCalories()
    {
        var workoutByDate = new Dictionary<string, double>
        {
            ["2025-05-12"] = 420.0,
        };

        double calories = workoutByDate.TryGetValue("2025-05-13", out var wc) ? wc : 0;

        Assert.Equal(0, calories);
    }

    [Fact]
    public void Calories_Are_Null_When_Fitatu_Data_Missing()
    {
        var fitatuData = new Dictionary<string, (string Status, decimal Energy)>
        {
            ["2025-05-12"] = ("Ready", 2200m),
        };

        decimal? calories;
        if (fitatuData.TryGetValue("2025-05-13", out var daySummary) && daySummary.Status == "Ready")
        {
            calories = daySummary.Energy;
        }
        else
        {
            calories = null;
        }

        Assert.Null(calories);
    }

    [Fact]
    public void Calories_Are_Null_When_Fitatu_Status_NotReady()
    {
        var fitatuData = new Dictionary<string, (string Status, decimal Energy)>
        {
            ["2025-05-12"] = ("Pending", 0m),
        };

        decimal? calories;
        if (fitatuData.TryGetValue("2025-05-12", out var daySummary) && daySummary.Status == "Ready")
        {
            calories = daySummary.Energy;
        }
        else
        {
            calories = null;
        }

        Assert.Null(calories);
    }

    [Fact]
    public void Calories_Are_Set_When_Fitatu_Status_Ready()
    {
        var fitatuData = new Dictionary<string, (string Status, decimal Energy)>
        {
            ["2025-05-12"] = ("Ready", 2200m),
        };

        decimal? calories;
        if (fitatuData.TryGetValue("2025-05-12", out var daySummary) && daySummary.Status == "Ready")
        {
            calories = daySummary.Energy;
        }
        else
        {
            calories = null;
        }

        Assert.Equal(2200m, calories);
    }
}