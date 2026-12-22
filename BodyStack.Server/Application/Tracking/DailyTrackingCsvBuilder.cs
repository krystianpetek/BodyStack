using System.Globalization;
using System.Text;

namespace BodyStack.Server.Application.Tracking;

internal static class DailyTrackingCsvBuilder
{
    internal static string BuildCsv(IEnumerable<DailyTrackingEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("date,steps,calories,burned,sleep,bodyweight,note");

        static string F(decimal value)
            => decimal.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);

        static string Fd(double value)
            => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);

        foreach (var e in entries)
        {
            sb.Append(e.Date);
            sb.Append(',');
            sb.Append(e.Steps.HasValue ? e.Steps.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);
            sb.Append(',');
            sb.Append(e.Calories.HasValue ? F(e.Calories.Value) : string.Empty);
            sb.Append(',');
            sb.Append(e.Burned.HasValue ? Fd(e.Burned.Value) : string.Empty);
            sb.Append(',');
            sb.Append(e.SleepHours.HasValue ? Fd(e.SleepHours.Value) : string.Empty);
            sb.Append(',');
            sb.Append(e.Bodyweight.HasValue ? F(e.Bodyweight.Value) : string.Empty);
            sb.Append(',');
            sb.Append(e.Note != null ? $"\"{e.Note.Replace("\"", "\"\"")}\"" : string.Empty);
            sb.AppendLine();
        }

        return sb.ToString();
    }
}