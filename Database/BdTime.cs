namespace Database;

public static class BdTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    public static DateOnly ToBdDate(DateTime utc) =>
        DateOnly.FromDateTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Offset));

    public static (DateTime StartUtc, DateTime EndUtc) DayRangeUtc(DateOnly bdDate)
    {
        var start = DateTime.SpecifyKind(bdDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc) - Offset;
        return (start, start.AddDays(1));
    }
}
