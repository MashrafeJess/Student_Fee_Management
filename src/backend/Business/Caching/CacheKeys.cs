namespace Business.Caching;

// Reports are grouped one Redis hash per branch, keyed by date or filter inside it. Dropping a
// branch's reports is then a single DEL rather than a scan of the keyspace, which matters because
// every payment invalidates them.
public static class CacheKeys
{
    public const string Branches = "fee:branches";
    public const string Programs = "fee:programs";

    public static readonly TimeSpan ReferenceDataTtl = TimeSpan.FromHours(1);
    public static readonly TimeSpan ReportTtl = TimeSpan.FromMinutes(2);

    public static string CollectionGroup(long branchId) => $"fee:collection:{branchId}";

    public static string CollectionField(DateOnly date) => date.ToString("yyyy-MM-dd");

    public static string DuesGroup(long branchId) => $"fee:dues:{branchId}";

    public static string DuesField(bool onlyWithDue) => onlyWithDue ? "with-due" : "all";
}
