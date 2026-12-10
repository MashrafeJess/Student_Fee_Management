using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

// Load test for the Student Fee & Due Ledger API.
//
// It does not only measure throughput. Under load it checks the rules the brief calls
// mandatory, because a fee ledger that is fast and wrong is worthless:
//
//   * no receipt number is skipped or issued twice, per branch
//   * no student is ever paid beyond their payable
//   * every student's recorded paid total equals the sum of their live payments
//
// Everything goes through the public API, so no database credentials are needed.
//
//   dotnet run --project LoadTest -- --students 20 --concurrency 64 --payments 1000

var options = LoadOptions.Parse(args);

Console.WriteLine($"Target        : {options.BaseUrl}");
Console.WriteLine($"Students      : {options.Students}");
Console.WriteLine($"Concurrency   : {options.Concurrency}");
Console.WriteLine($"Payments      : {options.Payments} x {options.Amount} taka");
Console.WriteLine();

var handler = new SocketsHttpHandler { MaxConnectionsPerServer = options.Concurrency * 2 };
using var http = new HttpClient(handler) { BaseAddress = new Uri(options.BaseUrl), Timeout = TimeSpan.FromSeconds(60) };

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);

// ---------------------------------------------------------------- setup
Console.WriteLine("Setting up test data...");

var stamp = DateTime.UtcNow.Ticks;

var branch = await PostAsync<Branch>("/branches", new { name = $"LoadTest Branch {stamp}" });
var program = await PostAsync<Program2>("/programs", new
{
    name = $"LoadTest Program {stamp}",
    courses = new[] { new { name = "Course A", fee = 500_000L } }
});

var courseId = program.Courses[0].Id;
var students = new List<long>();

for (var i = 0; i < options.Students; i++)
{
    var student = await PostAsync<Student>("/students", new
    {
        branchId = branch.Id,
        programId = program.Id,
        name = $"Load Student {i:D4}",
        mobile = $"0199{i:D7}",
        courseIds = new[] { courseId },
        discountPercent = 0
    });

    students.Add(student.Id);
}

Console.WriteLine($"Branch {branch.Code:D3} ({branch.Id}), {students.Count} students, payable 500000 each.");
Console.WriteLine();

// ---------------------------------------------------------------- load
Console.WriteLine($"Firing {options.Payments} payments at {options.Concurrency} concurrent...");

var latencies = new long[options.Payments];
var statuses = new int[options.Payments];
var queue = new SemaphoreSlim(options.Concurrency);
var overall = Stopwatch.StartNew();

var work = Enumerable.Range(0, options.Payments).Select(async i =>
{
    await queue.WaitAsync();

    try
    {
        // Spread across students so several ledgers are contended at once.
        var studentId = students[i % students.Count];
        var clock = Stopwatch.StartNew();

        using var response = await http.PostAsJsonAsync(
            $"/students/{studentId}/payments",
            new { branchId = branch.Id, amount = options.Amount, cashierName = "loadtest" },
            json);

        clock.Stop();
        latencies[i] = clock.ElapsedMilliseconds;
        statuses[i] = (int)response.StatusCode;
    }
    finally
    {
        queue.Release();
    }
});

await Task.WhenAll(work);
overall.Stop();

// ---------------------------------------------------------------- results
var created = statuses.Count(s => s == 201);
var rejected = statuses.Count(s => s == 422);
var failed = statuses.Length - created - rejected;
var sorted = latencies.Order().ToArray();
var seconds = overall.Elapsed.TotalSeconds;

Console.WriteLine();
Console.WriteLine("RESULTS");
Console.WriteLine("-------");
Console.WriteLine($"Duration        : {seconds:F2} s");
Console.WriteLine($"Throughput      : {options.Payments / seconds:F1} payments/sec");
Console.WriteLine($"201 Created     : {created}");
Console.WriteLine($"422 Over due    : {rejected}");
Console.WriteLine($"Other/failed    : {failed}");
Console.WriteLine($"Latency min     : {sorted.First()} ms");
Console.WriteLine($"Latency p50     : {Percentile(sorted, 50)} ms");
Console.WriteLine($"Latency p95     : {Percentile(sorted, 95)} ms");
Console.WriteLine($"Latency p99     : {Percentile(sorted, 99)} ms");
Console.WriteLine($"Latency max     : {sorted.Last()} ms");

// ---------------------------------------------------------------- correctness
Console.WriteLine();
Console.WriteLine("CORRECTNESS UNDER LOAD");
Console.WriteLine("----------------------");

var failures = 0;

var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6));
var collection = await GetAsync<Collection>($"/branches/{branch.Id}/collections?date={today:yyyy-MM-dd}");
var receipts = collection.Payments.Select(p => p.ReceiptNo).ToList();

failures += Check(
    "receipt numbers unique",
    receipts.Count == receipts.Distinct().Count(),
    $"{receipts.Count} issued, {receipts.Distinct().Count()} distinct");

var serials = receipts.Select(r => long.Parse(r[3..])).Order().ToList();
var gapless = serials.Count == 0 || serials.Last() - serials.First() + 1 == serials.Count;

failures += Check(
    "receipt series gapless",
    gapless,
    serials.Count == 0 ? "none issued" : $"{serials.First():D7}..{serials.Last():D7}, {serials.Count} issued");

failures += Check(
    "every receipt is 10 digits",
    receipts.All(r => r.Length == 10 && r.All(char.IsDigit)),
    $"{receipts.Count} checked");

failures += Check(
    "collection total matches accepted payments",
    collection.PaymentTotal == created * options.Amount,
    $"reported {collection.PaymentTotal}, expected {created * options.Amount}");

var overpaid = 0;
var mismatched = 0;

foreach (var studentId in students)
{
    var detail = await GetAsync<StudentDetail>($"/students/{studentId}");

    if (detail.TotalPaid > detail.TotalPayable)
    {
        overpaid++;
    }

    var live = detail.Payments.Where(p => !p.IsReversed).Sum(p => p.Amount);

    if (live != detail.TotalPaid)
    {
        mismatched++;
    }
}

failures += Check("no student overpaid", overpaid == 0, $"{overpaid} of {students.Count} over their payable");
failures += Check("paid total matches ledger", mismatched == 0, $"{mismatched} of {students.Count} disagree");

// ---------------------------------------------------------------- read load
// Reads are what a cashier actually does all day, and the only place the cache can help, so
// they are measured against the branch that was just loaded with payments.
if (options.Reads > 0)
{
    Console.WriteLine();
    Console.WriteLine($"READ LOAD ({options.Reads} requests each, {options.Concurrency} concurrent)");
    Console.WriteLine("---------");

    string[] readPaths =
    [
        $"/branches/{branch.Id}/collections?date={today:yyyy-MM-dd}",
        $"/branches/{branch.Id}/dues",
        "/programs",
        "/branches"
    ];

    foreach (var path in readPaths)
    {
        var (perSecond, p50, p99) = await MeasureReadsAsync(path, options.Reads, options.Concurrency);
        var label = path.Length > 40 ? path[..40] + "..." : path;

        Console.WriteLine($"  {label,-44}{perSecond,7:F0} req/s   p50 {p50,4} ms   p99 {p99,5} ms");
    }
}

Console.WriteLine();
Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");

return failures == 0 ? 0 : 1;

// ---------------------------------------------------------------- helpers
async Task<(double PerSecond, long P50, long P99)> MeasureReadsAsync(string path, int count, int concurrency)
{
    for (var i = 0; i < 3; i++)
    {
        using var warm = await http.GetAsync(path);
    }

    var times = new long[count];
    var gate = new SemaphoreSlim(concurrency);
    var clock = Stopwatch.StartNew();

    await Task.WhenAll(Enumerable.Range(0, count).Select(async i =>
    {
        await gate.WaitAsync();

        try
        {
            var one = Stopwatch.StartNew();
            using var response = await http.GetAsync(path);
            await response.Content.ReadAsByteArrayAsync();
            one.Stop();
            times[i] = one.ElapsedMilliseconds;
        }
        finally
        {
            gate.Release();
        }
    }));

    clock.Stop();

    var ordered = times.Order().ToArray();

    return (count / clock.Elapsed.TotalSeconds, Percentile(ordered, 50), Percentile(ordered, 99));
}

int Check(string label, bool ok, string detail)
{
    Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {label,-38} {detail}");
    return ok ? 0 : 1;
}

static long Percentile(long[] sorted, int percentile)
{
    if (sorted.Length == 0)
    {
        return 0;
    }

    var index = (int)Math.Ceiling(percentile / 100.0 * sorted.Length) - 1;
    return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
}

async Task<T> PostAsync<T>(string path, object body)
{
    using var response = await http.PostAsJsonAsync(path, body, json);

    if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
    {
        throw new InvalidOperationException(
            $"POST {path} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    return (await response.Content.ReadFromJsonAsync<T>(json))!;
}

async Task<T> GetAsync<T>(string path)
{
    using var response = await http.GetAsync(path);

    if (!response.IsSuccessStatusCode)
    {
        throw new InvalidOperationException(
            $"GET {path} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    return (await response.Content.ReadFromJsonAsync<T>(json))!;
}

internal sealed record LoadOptions(string BaseUrl, int Students, int Concurrency, int Payments, long Amount, int Reads)
{
    public static LoadOptions Parse(string[] args)
    {
        var baseUrl = Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://localhost:8080";
        var students = 20;
        var concurrency = 64;
        var payments = 1000;
        var amount = 100L;
        var reads = 500;

        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--url": baseUrl = args[i + 1]; break;
                case "--students": students = int.Parse(args[i + 1]); break;
                case "--concurrency": concurrency = int.Parse(args[i + 1]); break;
                case "--payments": payments = int.Parse(args[i + 1]); break;
                case "--amount": amount = long.Parse(args[i + 1]); break;
                case "--reads": reads = int.Parse(args[i + 1]); break;
            }
        }

        return new LoadOptions(baseUrl, students, concurrency, payments, amount, reads);
    }
}

internal sealed record Branch(long Id, int Code, string Name);
internal sealed record Course(long Id, string Name, long Fee);
internal sealed record Program2(long Id, string Name, [property: JsonPropertyName("courses")] List<Course> Courses);
internal sealed record Student(long Id, string Name, long TotalPayable);
internal sealed record PaymentLine(long Id, string ReceiptNo, long Amount, bool IsReversed);
internal sealed record Collection(long PaymentTotal, List<PaymentLine> Payments);
internal sealed record StudentDetail(long Id, long TotalPayable, long TotalPaid, long Due, List<PaymentLine> Payments);
