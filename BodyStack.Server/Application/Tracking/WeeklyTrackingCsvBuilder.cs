using System.Globalization;
using System.Text;

namespace BodyStack.Server.Application.Tracking;

public static class WeeklyTrackingCsvBuilder
{
    public static string BuildCsv(IEnumerable<WeeklyTrackingEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("week_start,week_end,iso_year,iso_week,days_with_data,total_steps,avg_steps,total_calories_eaten,avg_calories_eaten,total_calories_burned,avg_calories_burned,total_sleep_hours,avg_sleep_hours");

        static string Fi(int? value)
            => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

        static string Fd1(double? value)
            => value.HasValue
                ? Math.Round(value.Value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture)
                : string.Empty;

        static string Fd2(double? value)
            => value.HasValue
                ? Math.Round(value.Value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture)
                : string.Empty;

        static string Fm1(decimal? value)
            => value.HasValue
                ? decimal.Round(value.Value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture)
                : string.Empty;

        foreach (var e in entries)
        {
            sb.Append(e.WeekStart);
            sb.Append(',');
            sb.Append(e.WeekEnd);
            sb.Append(',');
            sb.Append(e.IsoYear.ToString(CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(e.IsoWeek.ToString(CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(e.DaysWithData.ToString(CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(Fi(e.TotalSteps));
            sb.Append(',');
            sb.Append(Fd1(e.AvgSteps));
            sb.Append(',');
            sb.Append(Fm1(e.TotalCaloriesEaten));
            sb.Append(',');
            sb.Append(Fm1(e.AvgCaloriesEaten));
            sb.Append(',');
            sb.Append(Fd2(e.TotalCaloriesBurned));
            sb.Append(',');
            sb.Append(Fd2(e.AvgCaloriesBurned));
            sb.Append(',');
            sb.Append(Fd2(e.TotalSleepHours));
            sb.Append(',');
            sb.Append(Fd2(e.AvgSleepHours));
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
