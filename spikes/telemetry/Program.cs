using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;

// Runs many tests in parallel against one app on TestServer and checks whether an ActivityListener
// and a MeterListener can tell which test caused each span and each measurement.
//
// Each test sets CurrentTest and starts a root span with a "test.id" tag. Two strategies attribute what the
// listeners see:
//   async-local: the value of CurrentTest on the thread that starts the span or records the measurement.
//   trace-id:    the test whose root span has the same trace id as the span, or as Activity.Current
//                when the measurement is recorded.
// The app tags every span and measurement it makes for a request with "truth.test", read from a request
// header, so each attribution can be checked against the test that really caused it.

var testCount = args.Length > 0 ? int.Parse(args[0]) : 200;
var modes =
    from preserve in new[] { false, true }
    from propagate in new[] { false, true }
    from suppress in new[] { false, true }
    select new Mode(preserve, propagate, suppress);

var results = new Dictionary<Mode, Observation[]>();
foreach (var mode in modes)
{
    var collector = new Collector();
    await using (var harness = new Harness(mode))
    {
        await Parallel.ForEachAsync(
            Enumerable.Range(1, testCount),
            new ParallelOptions { MaxDegreeOfParallelism = 32 },
            async (id, _) => await Tests.Run(id, harness));
    }

    collector.Dispose();
    results[mode] = collector.Observations.ToArray();
    Report.Print(mode, results[mode]);
}

return Checks.Run(results, testCount);

sealed record Mode(bool Preserve, bool Propagate, bool SuppressHostStart)
{
    public override string ToString() =>
        $"PreserveExecutionContext={Preserve}, traceparent header={Propagate}, host started {(SuppressHostStart ? "with flow suppressed" : "inside a test")}";
}

sealed record Observation(string Kind, string Name, int? Truth, int? ByLocal, int? ByTrace);

static class Telemetry
{
    public static readonly ActivitySource Tests = new("Spike.Tests");
    public static readonly ActivitySource Shop = new("Spike.Shop");
    public static readonly Meter ShopMeter = new("Spike.Shop");
    public static readonly Counter<long> Orders = ShopMeter.CreateCounter<long>("shop.orders");
    public static readonly Counter<long> Ticks = ShopMeter.CreateCounter<long>("shop.background.ticks");
}

static class CurrentTest
{
    static readonly AsyncLocal<int?> id = new();

    public static int? Id
    {
        get => id.Value;
        set => id.Value = value;
    }
}

sealed class Collector : IDisposable
{
    const string AttributionKey = "spike.attribution";

    readonly ConcurrentDictionary<ActivityTraceId, int> traces = new();
    readonly ActivityListener activities;
    readonly MeterListener meters;

    public ConcurrentQueue<Observation> Observations { get; } = new();

    public Collector()
    {
        activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Spike.Tests" or "Spike.Shop" or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = OnStarted,
            ActivityStopped = OnStopped,
        };
        ActivitySource.AddActivityListener(activities);

        meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == "Spike.Shop" || instrument.Name == "http.server.request.duration")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meters.SetMeasurementEventCallback<long>((instrument, _, tags, _) => OnMeasurement(instrument, tags));
        meters.SetMeasurementEventCallback<double>((instrument, _, tags, _) => OnMeasurement(instrument, tags));
        meters.Start();
    }

    void OnStarted(Activity activity)
    {
        if (activity.Source == Telemetry.Tests && activity.GetTagItem("test.id") is string id)
        {
            traces[activity.TraceId] = int.Parse(id);
        }

        activity.SetCustomProperty(AttributionKey, (CurrentTest.Id, Lookup(activity.TraceId)));
    }

    void OnStopped(Activity activity)
    {
        var (byLocal, byTrace) = ((int?, int?))activity.GetCustomProperty(AttributionKey)!;
        Observations.Enqueue(new("span", activity.OperationName, Parse(activity.GetTagItem("truth.test")), byLocal, byTrace));
    }

    void OnMeasurement(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        int? truth = null;
        foreach (var tag in tags)
        {
            if (tag.Key == "truth.test")
            {
                truth = Parse(tag.Value);
            }
        }

        var current = Activity.Current;
        Observations.Enqueue(new("metric", instrument.Name, truth, CurrentTest.Id, current is null ? null : Lookup(current.TraceId)));
    }

    int? Lookup(ActivityTraceId traceId) => traces.TryGetValue(traceId, out var id) ? id : null;

    static int? Parse(object? value) => value is string { Length: > 0 } s ? int.Parse(s) : null;

    public void Dispose()
    {
        activities.Dispose();
        meters.Dispose();
    }
}

static class Tests
{
    public const int RequestsPerTest = 3;

    public static async Task Run(int id, Harness harness)
    {
        CurrentTest.Id = id;
        using var root = Telemetry.Tests.StartActivity(
            ActivityKind.Internal,
            tags: [new("test.id", id.ToString()), new("truth.test", id.ToString())],
            name: "test");
        var client = await harness.Client();
        await Task.WhenAll(Enumerable.Range(0, RequestsPerTest).Select(_ => Send(client, id)));
    }

    static async Task Send(HttpClient client, int id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/order");
        request.Headers.Add("x-test-id", id.ToString());
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }
}

sealed class Harness(Mode mode) : IAsyncDisposable
{
    // The first test to ask for a client starts the host, in that test's execution context.
    readonly Lazy<Task<(WebApplication App, HttpClient Client)>> host = new(() => Start(mode));

    public async Task<HttpClient> Client() => (await host.Value).Client;

    static Task<(WebApplication, HttpClient)> Start(Mode mode)
    {
        if (!mode.SuppressHostStart)
        {
            return ShopApp.Start(mode);
        }

        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(() => ShopApp.Start(mode));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (host is { IsValueCreated: true })
        {
            var (app, client) = await host.Value;
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}

static class ShopApp
{
    public static async Task<(WebApplication, HttpClient)> Start(Mode mode)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer(options => options.PreserveExecutionContext = mode.Preserve);
        builder.Logging.ClearProviders();
        builder.Services.AddHostedService<Background>();

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            var truth = context.Request.Headers["x-test-id"].ToString();
            Activity.Current?.SetTag("truth.test", truth);
            context.Features.Get<IHttpMetricsTagsFeature>()?.Tags.Add(new("truth.test", truth));
            await next(context);
        });
        app.MapGet("/order", (Delegate)Order);
        await app.StartAsync();

        HttpMessageHandler handler = app.GetTestServer().CreateHandler();
        if (mode.Propagate)
        {
            handler = new TraceParentHandler { InnerHandler = handler };
        }

        return (app, new HttpClient(handler) { BaseAddress = new("http://localhost") });
    }

    static async Task<string> Order(HttpContext context)
    {
        var truth = context.Request.Headers["x-test-id"].ToString();

        using (Telemetry.Shop.StartActivity("shop.order")?.SetTag("truth.test", truth))
        {
            Telemetry.Orders.Add(1, new KeyValuePair<string, object?>("truth.test", truth));
        }

        await Task.Delay(Random.Shared.Next(1, 5));
        using (Telemetry.Shop.StartActivity("shop.after-await")?.SetTag("truth.test", truth))
        {
        }

        await Task.Run(() =>
        {
            using (Telemetry.Shop.StartActivity("shop.task-run")?.SetTag("truth.test", truth))
            {
            }
        });

        var done = new TaskCompletionSource();
        ThreadPool.UnsafeQueueUserWorkItem(
            _ =>
            {
                using (Telemetry.Shop.StartActivity("shop.unsafe-queue")?.SetTag("truth.test", truth))
                {
                }

                done.SetResult();
            },
            null);
        await done.Task;
        return "ok";
    }
}

sealed class Background : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using (Telemetry.Shop.StartActivity("shop.background"))
            {
                Telemetry.Ticks.Add(1);
            }

            try
            {
                await Task.Delay(2, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

sealed class TraceParentHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        DistributedContextPropagator.Current.Inject(
            Activity.Current,
            request,
            static (carrier, name, value) => ((HttpRequestMessage)carrier!).Headers.TryAddWithoutValidation(name, value));
        return base.SendAsync(request, cancellationToken);
    }
}

static class Report
{
    public static void Print(Mode mode, Observation[] observations)
    {
        Console.WriteLine(mode);
        Console.WriteLine($"  {"kind",-6} {"name",-44} {"count",6}   {"async-local ok/wrong/missed",-28} {"trace-id ok/wrong/missed",-28}");
        foreach (var group in observations.GroupBy(o => (o.Kind, o.Name)).OrderBy(g => g.Key))
        {
            var local = Tally(group, o => o.ByLocal);
            var trace = Tally(group, o => o.ByTrace);
            Console.WriteLine($"  {group.Key.Kind,-6} {group.Key.Name,-44} {group.Count(),6}   {local,-28} {trace,-28}");
        }

        Console.WriteLine();
    }

    public static string Tally(IEnumerable<Observation> observations, Func<Observation, int?> attribution)
    {
        var outcomes = observations.Select(o => Classify(o.Truth, attribution(o))).ToArray();
        return $"{outcomes.Count(o => o == Outcome.Ok)}/{outcomes.Count(o => o == Outcome.Wrong)}/{outcomes.Count(o => o == Outcome.Missed)}";
    }

    public static Outcome Classify(int? truth, int? attributed) =>
        attributed == truth ? Outcome.Ok : attributed is null ? Outcome.Missed : Outcome.Wrong;
}

enum Outcome
{
    Ok,
    Wrong,
    Missed,
}

// Each check states the outcome the README records for one span or metric in one mode.
// Every observation must have that outcome, so one misattributed span fails the run.
static class Checks
{
    static readonly string[] RequestScoped =
    [
        "span:Microsoft.AspNetCore.Hosting.HttpRequestIn",
        "span:shop.order",
        "span:shop.after-await",
        "span:shop.task-run",
        "metric:shop.orders",
        "metric:http.server.request.duration",
    ];

    public static int Run(Dictionary<Mode, Observation[]> results, int testCount)
    {
        var failures = 0;
        foreach (var (mode, observations) in results)
        {
            failures += Expect(mode, observations, "span:test", testCount, Outcome.Ok, Outcome.Ok);

            foreach (var name in RequestScoped)
            {
                failures += Expect(
                    mode,
                    observations,
                    name,
                    testCount * Tests.RequestsPerTest,
                    mode.Preserve ? Outcome.Ok : Outcome.Missed,
                    mode.Preserve || mode.Propagate ? Outcome.Ok : Outcome.Missed);
            }

            failures += Expect(mode, observations, "span:shop.unsafe-queue", testCount * Tests.RequestsPerTest, Outcome.Missed, Outcome.Missed);

            var background = mode.SuppressHostStart ? Outcome.Ok : Outcome.Wrong;
            failures += Expect(mode, observations, "span:shop.background", null, background, background);
            failures += Expect(mode, observations, "metric:shop.background.ticks", null, background, background);
        }

        Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} checks failed.");
        return failures == 0 ? 0 : 1;
    }

    static int Expect(Mode mode, Observation[] observations, string key, int? count, Outcome local, Outcome trace)
    {
        var matching = observations.Where(o => $"{o.Kind}:{o.Name}" == key).ToArray();
        var badCount = count is { } expected ? matching.Length != expected : matching.Length == 0;
        var badLocal = matching.Count(o => Report.Classify(o.Truth, o.ByLocal) != local);
        var badTrace = matching.Count(o => Report.Classify(o.Truth, o.ByTrace) != trace);
        if (!badCount && badLocal == 0 && badTrace == 0)
        {
            return 0;
        }

        Console.WriteLine(
            $"FAIL {key} in [{mode}]: count {matching.Length} (expected {count?.ToString() ?? "> 0"}), " +
            $"{badLocal} not {local} by async-local, {badTrace} not {trace} by trace-id");
        return 1;
    }
}
