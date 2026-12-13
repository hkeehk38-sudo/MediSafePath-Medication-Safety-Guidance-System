using MediCare.Data.Constants;

namespace MediCare.Services.Common;

internal static class ClinicTime
{
    public static bool TryFindTimeZone(string? id, out TimeZoneInfo timeZone)
    {
        timeZone = TimeZoneInfo.Utc;

        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        foreach (var candidate in Candidates(id.Trim()))
        {
            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(candidate);
                return true;
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return false;
    }

    private static IEnumerable<string> Candidates(string id)
    {
        yield return id;

        if (id == "Africa/Cairo")
        {
            yield return "Egypt Standard Time";
        }
        else if (id == "Egypt Standard Time")
        {
            yield return "Africa/Cairo";
        }
    }

    public static TimeZoneInfo Resolve(IReadOnlyDictionary<string, string> settings)
    {
        settings.TryGetValue(ClinicSettingKeys.TimeZoneId, out var id);

        return TryFindTimeZone(id ?? "Africa/Cairo", out var timeZone)
            ? timeZone
            : TimeZoneInfo.Utc;
    }

    public static DateTime StartOfLocalDayUtc(DateOnly date, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        if (timeZone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
    }

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo timeZone)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            timeZone);
    }
}
