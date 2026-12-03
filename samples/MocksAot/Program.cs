using Microsoft.Extensions.Logging;
using VerificationGlue.Mocks;

[assembly: GenerateMock(typeof(IClock))]

var failures = new List<string>();

void Check(bool condition, string what)
{
    if (!condition)
    {
        failures.Add(what);
    }
}

void Fails<TException>(Action action, string what)
    where TException : Exception
{
    try
    {
        action();
        failures.Add(what + ": nothing was thrown");
    }
    catch (TException)
    {
    }
}

var calc = Mock.Of<ICalculator>();

calc.Add(0, Arg.Any<int>()).Returns(9);
Check(calc.Add(0, 5) == 9, "Returns with Arg.Any in the second argument");
Check(calc.Add(1, 5) == 0, "Arg.Any binds to the argument it is written in");

calc.Add(Arg.Is<int>(a => a > 100), 1).Returns(-1);
Check(calc.Add(101, 1) == -1 && calc.Add(100, 1) == 0, "Arg.Is with a predicate");

calc.Divide(Arg.Any<int>(), 0).Throws(new DivideByZeroException());
Fails<DivideByZeroException>(() => calc.Divide(4, 0), "Throws");

calc.TryParse("7", out Arg.Any<int>()).Returns(call =>
{
    call[1] = 7;
    return true;
});
Check(calc.TryParse("7", out var parsed) && parsed == 7, "Returns with a factory that sets an out argument");

calc.ComputeAsync(5).Returns(25);
Check(await calc.ComputeAsync(5) == 25, "Returns on a Task<int> member");

calc.Add(2, 2).Returns(await LoadAsync());
Check(calc.Add(2, 2) == 40, "Returns(await ...) binds to the call before the await");

var resets = 0;
calc.When(c => c.Reset()).Do(_ => resets++);
calc.Reset();
Check(resets == 1, "When/Do");

var raised = 0;
calc.Changed += (_, value) => raised = value;
calc.Changed += Raise.Event<EventHandler<int>>(calc, 5);
Check(raised == 5, "Raise.Event");

calc.Received().Reset();
calc.Received(1).Add(0, 5);
calc.DidNotReceive().Add(3, 3);
Fails<ReceivedCallsException>(() => calc.Received().Add(7, 7), "Received on a call that was not made");
Fails<ReceivedCallsException>(() => calc.DidNotReceive().Reset(), "DidNotReceive on a call that was made");

var saved = Mock.Of<ICalculator>();
var notified = Mock.Of<ICalculator>();
saved.Add(7, 1);
notified.Reset();
Received.InOrder(() =>
{
    saved.Add(7, 1);
    notified.Reset();
});
Fails<ReceivedCallsException>(
    () => Received.InOrder(() =>
    {
        notified.Reset();
        saved.Add(7, 1);
    }),
    "Received.InOrder on calls received in another order");

var typed = Mock.Of<ICalculator>();
typed.Setup().Add(1, Arg<int>.Any()).Returns(3);
typed.Setup().ComputeAsync(Arg<int>.Is(v => v > 0)).Returns(8);
Check(typed.Add(1, 2) == 3 && typed.Add(2, 2) == 0, "Setup() with Arg<T>.Any()");
Check(await typed.ComputeAsync(1) == 8, "Setup() with Arg<T>.Is on a Task<int> member");
Check(typed.Calls().Add(1, 2) == 1 && typed.Calls().Add(1, Arg<int>.Any()) == 1, "Calls() counts matching calls");
Check(typed.Calls().Add(5, 5).ToString() == "0 (Add received 2 calls: Add(1, 2), Add(2, 2))", "CallCount lists the calls to the member");

#region mocks-any-type-logger
var logger = Mock.Of<ILogger<ICalculator>>();
logger.LogError(new InvalidOperationException("boom"), "Order {Id} failed", 7);
logger.LogInformation("Order {Id} saved", 8);
logger.Received(1).Log<Arg.AnyType>(
    LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
#endregion
Fails<ReceivedCallsException>(
    () => logger.Received().Log<Arg.AnyType>(
        LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()),
    "Received with Arg.AnyType on a log level that was not logged");
Check(
    logger.Calls().Log<Arg.AnyType>(
        LogLevel.Error, Arg<EventId>.Any(), Arg<Arg.AnyType>.Any(), Arg<Exception?>.Any(), Arg<Func<Arg.AnyType, Exception?, string>>.Any()) == 1,
    "Calls() with Arg.AnyType counts the error");

var captured = Mock.Of<ICalculator>();
var seen = new List<int>();
captured.Add(Arg.Do<int>(seen.Add), 1);
captured.Add(4, 1);
captured.Add(5, 2);
captured.Add(6, 1);
Check(seen.SequenceEqual([4, 6]), "Arg.Do captures the argument of each matching call");
captured.Received(2).Add(Arg.Any<int>(), 1);

var catalog = Mock.Of<ICatalog>();
Check(catalog.Ids.Length == 0 && catalog.Many<string>().Length == 0, "An unconfigured array member returns an empty array");
Check(!catalog.Names().Any() && catalog.Tags.Count == 0, "An unconfigured collection member returns an empty collection");
Check(catalog.Stock.Count == 0 && catalog.Set().Count == 0, "An unconfigured dictionary or set member returns an empty one");
Check(ReferenceEquals(catalog.Tags, catalog.Tags), "The same arguments return the same collection");
Check((await catalog.IdsAsync()).Length == 0, "An unconfigured Task<int[]> holds an empty array");
var streamed = 0;
await foreach (var _ in catalog.StreamAsync())
{
    streamed++;
}

Check(streamed == 0, "An unconfigured IAsyncEnumerable<T> member returns an empty sequence");
catalog.Names().Returns(["a"]);
Check(catalog.Names().Single() == "a", "Returns replaces the empty collection");

var clock = Make<IClock>();
clock.Now.Returns(new DateTime(2026, 11, 17));
Check(clock.Now == new DateTime(2026, 11, 17), "Mock.Of<T>() in a generic helper with [assembly: GenerateMock]");
Check(MockRegistry.Create(typeof(ICalculator)) is ICalculator, "MockRegistry.Create(Type)");

var taxes = Mock.Of<TaxTable>(0.2m);
Check(taxes.TaxOn(100m) == 20m && taxes.Gross(100m) == 120m, "A class mock calls the base member when no setup answers");
Check(await taxes.TaxOnAsync(10m) == 2m, "A class mock returns the base task when no setup answers");
taxes.Setup().TaxOn(100m).Returns(5m);
taxes.TaxOn(10m).Returns(1m);
taxes.Setup().TaxOnAsync(1m).Returns(9m);
Check(taxes.Gross(100m) == 105m && taxes.Gross(10m) == 11m && taxes.Gross(50m) == 60m, "A setup replaces the base member for the arguments it matches");
Check(await taxes.TaxOnAsync(1m) == 9m, "Returns on a Task<decimal> member of a class mock");
Check(taxes.Calls().TaxOn(100m) == 3, "Calls() counts the calls on the setup path and the base path");
taxes.Received(1).TaxOn(50m);
Check(taxes.Echo(4) == 4 && taxes.Echo("a") == "a", "A generic virtual member calls the base member");

var report = Mock.Of<Report>("Sales");
Check(report.Heading == "Sales (0 rows)", "A call from the base constructor reaches the mock, and an abstract member returns an auto-value");
report.Received(1).Describe("Sales");
report.Rows().Returns(3);
Check(report.Describe("Sales") == "Sales (3 rows)", "A setup on an abstract member");

var quiet = Mock.Of<Report>(MockOptions.NoBase, "Sales");
Check(quiet.Heading == "", "NoBase applies to the calls the base constructor makes");
quiet.Received(1).Describe("Sales");
quiet.DidNotReceive().Rows();
var noBaseTaxes = Mock.Of<TaxTable>(MockOptions.NoBase, 0.2m);
Check(noBaseTaxes.TaxOn(100m) == 0m && noBaseTaxes.Rate == 0.2m, "NoBase answers with an auto-value and the constructor still runs");

Exception? thrown = null;
try
{
    Mock.Of<Account>(MockOptions.NoBase, "");
}
catch (Exception error)
{
    thrown = error;
}

Check(thrown is ArgumentException { ParamName: "owner" }, "An exception from the base constructor is not wrapped");
Check(Mock.Of<Account>("Ana").Greeting() == "Hello, Ana", "A failed Mock.Of<T>() drops its options");
object?[] wrongArguments = [5];
Fails<ArgumentException>(() => Mock.Of<TaxTable>(wrongArguments), "Arguments that no constructor takes");
Check(MockRegistry.Create(typeof(Account)) is Account { Owner: "nobody" }, "MockRegistry.Create(Type) uses the parameterless constructor of a class");

var pipeline = Mock.Of<Pipeline>();
Check(pipeline.Run(5) == 1, "An unconfigured protected abstract member returns an auto-value and a protected virtual member calls the base member");
pipeline.Setup().Step(5).Returns(10);
pipeline.Setup().Finish().Returns(2);
Check(pipeline.Run(5) == 12 && pipeline.Run(6) == 2, "Setup() on a protected abstract member and a protected virtual member");
Check(pipeline.Calls().Step(5) == 2 && pipeline.Calls().Step(Arg<int>.Any()) == 3 && pipeline.Calls().Finish() == 3, "Calls() counts the calls to protected members");

var handler = Mock.Of<HttpMessageHandler>();
handler.Setup()
    .SendAsync(Arg<HttpRequestMessage>.Is(request => request.RequestUri!.AbsolutePath == "/orders"), Arg<CancellationToken>.Any())
    .Returns(new HttpResponseMessage(System.Net.HttpStatusCode.Created));
using (var client = new HttpClient(handler))
{
    var response = await client.PostAsync("https://shop.test/orders", null);
    Check(response.StatusCode == System.Net.HttpStatusCode.Created, "Setup() on HttpMessageHandler.SendAsync answers an HttpClient");
}

Check(handler.Calls().SendAsync(Arg<HttpRequestMessage>.Any(), Arg<CancellationToken>.Any()) == 1, "Calls() counts the calls to HttpMessageHandler.SendAsync");

var format = Mock.Of<Func<int, string>>();
format(1).Returns("one");
format(Arg.Is<int>(value => value > 100)).Returns("many");
Check(format(1) == "one" && format(101) == "many" && format(2) == "", "Returns on a Func<int, string> mock");
format.Received(1)(1);
format.DidNotReceive()(3);
Fails<ReceivedCallsException>(() => format.Received()(4), "Received on a Func<int, string> call that was not made");
format.Setup().Invoke(Arg<int>.Is(value => value < 0)).Returns("negative");
Check(format(-1) == "negative" && format.Calls().Invoke(Arg<int>.Any()) == 4, "Setup() and Calls() on a Func<int, string> mock");

var log = Mock.Of<Action<string>>();
var logged = new List<string>();
log.When(l => l(Arg.Any<string>())).Do(call => logged.Add((string)call[0]!));
log("saved");
log.Received(1)("saved");
log.DidNotReceive()("deleted");
Fails<ReceivedCallsException>(() => log.Received()("deleted"), "Received on an Action<string> call that was not made");
Check(logged.SequenceEqual(["saved"]), "When/Do on an Action<string> mock");

var parse = Mock.Of<ParseNumber>();
parse("42", out Arg.Any<int>()).Returns(call =>
{
    call[1] = 2;
    return 42;
});
Check(parse("42", out var consumed) == 42 && consumed == 2, "Returns with a factory that sets an out argument of a declared delegate");
parse.Received(1)("42", out Arg.Any<int>());
Check(MockRegistry.Create(typeof(Func<int, string>)) is Func<int, string>, "MockRegistry.Create(Type) for a delegate");
object?[] delegateArguments = [1];
Fails<ArgumentException>(() => Mock.Of<Action<string>>(delegateArguments), "A delegate mock refuses constructor arguments");

var store = Mock.Of<IOrderStore, IAuditLog>();
var audit = (IAuditLog)store;
Check(ReferenceEquals(store, audit) && ReferenceEquals((IOrderStore)audit, store), "A cast between the interfaces of Mock.Of<T1, T2>() returns the same mock");
store.Count("ana").Returns(2);
audit.Last.Returns("saved");
audit.Name.Returns("orders");
Check(((IOrderStore)audit).Count("ana") == 2 && ((IAuditLog)store).Last == "saved", "A setup made through either interface answers calls made through either");
Check(store.Name == "orders", "A member of a base interface both share is one member");
audit.Write("line");
((IAuditLog)store).Received(1).Write("line");
Fails<ReceivedCallsException>(() => store.Received().Count("bo"), "Received on Mock.Of<T1, T2>() for a call that was not made");
audit.Setup().Count(Arg<string>.Any()).Returns(5);
store.Setup().SaveAsync(Arg<string>.Any()).Throws(new TimeoutException());
Check(audit.Count("ana") == 5 && store.Count("ana") == 2, "The typed surface of each interface sets up its own member");
Fails<TimeoutException>(() => store.SaveAsync("7").GetAwaiter().GetResult(), "Setup() through the first interface of Mock.Of<T1, T2>()");
Check(audit.Calls().Write(Arg<string>.Any()) == 1 && store.Calls().Count("ana") == 2, "Calls() through either interface of Mock.Of<T1, T2>()");
var flushable = (IFlushable)Mock.Of<IOrderStore, IAuditLog, IFlushable>();
flushable.Flush();
Check(flushable.Calls().Flush() == 1 && ((IAuditLog)flushable).Last == "", "Mock.Of<T1, T2, T3>() implements each interface");

failures.AddRange(SpanFailures());

foreach (var failure in failures)
{
    Console.Error.WriteLine("MocksAot failed: " + failure);
}

Console.WriteLine(failures.Count == 0 ? "MocksAot passed." : $"MocksAot: {failures.Count} checks failed.");
return failures.Count == 0 ? 0 : 1;

static async Task<int> LoadAsync()
{
    await Task.Yield();
    return 40;
}

static T Make<T>()
    where T : class => Mock.Of<T>();

// The span members of ISpanFormattable, IUtf8SpanFormattable and IBufferWriter<T>. A span local cannot
// live in the async top-level code, so these checks have a method of their own.
static List<string> SpanFailures()
{
    var failures = new List<string>();

    var number = Mock.Of<ISpanFormattable>();
    number.Setup().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Is(format => format.SequenceEqual("N2")), Arg<IFormatProvider?>.Any())
        .Returns(call =>
        {
            "42.00".CopyTo(call.ArgAt<char[]>(0));
            call[1] = 5;
            return true;
        });
    Span<char> chars = stackalloc char[16];
    if (!number.TryFormat(chars, out var charsWritten, "N2", null) || !chars[..charsWritten].SequenceEqual("42.00"))
    {
        failures.Add("A setup with a span predicate writes into the caller's span of ISpanFormattable.TryFormat");
    }

    if (number.TryFormat(chars, out _, "X", null) || $"{number:N2}" != "42.00")
    {
        failures.Add("ISpanFormattable answers an unmatched format with false and string interpolation with the setup");
    }

    if (number.Calls().TryFormat(SpanArg<char>.Any(), Arg<int>.Any(), SpanArg<char>.Is("N2"), Arg<IFormatProvider?>.Any()) != 2)
    {
        failures.Add("Calls() counts the calls of ISpanFormattable.TryFormat by the content of a span");
    }

    var utf8 = Mock.Of<IUtf8SpanFormattable>();
    utf8.TryFormat(default, out Arg.Any<int>(), default, null).ReturnsForAnyArgs(call =>
    {
        "hi"u8.CopyTo(call.ArgAt<byte[]>(0));
        call[1] = 2;
        return true;
    });
    Span<byte> bytes = stackalloc byte[8];
    if (!utf8.TryFormat(bytes, out var bytesWritten, "G", null) || !bytes[..bytesWritten].SequenceEqual("hi"u8))
    {
        failures.Add("ReturnsForAnyArgs writes into the caller's span of IUtf8SpanFormattable.TryFormat");
    }

    var writer = Mock.Of<System.Buffers.IBufferWriter<byte>>();
    var buffer = new byte[8];
    writer.GetSpan(Arg.Any<int>()).Returns(buffer);
    "abc"u8.CopyTo(writer.GetSpan(3));
    writer.Advance(3);
    if (!buffer.AsSpan(0, 3).SequenceEqual("abc"u8) || writer.Calls().Advance(3) != 1)
    {
        failures.Add("GetSpan of IBufferWriter<byte> returns a span over the array the setup holds");
    }

    return failures;
}

public interface ICalculator
{
    int Add(int a, int b);

    int Divide(int a, int b);

    bool TryParse(string text, out int value);

    void Reset();

    Task<int> ComputeAsync(int value);

    event EventHandler<int>? Changed;
}

public interface ICatalog
{
    int[] Ids { get; }

    IEnumerable<string> Names();

    List<string> Tags { get; }

    IDictionary<string, int> Stock { get; }

    ISet<string> Set();

    Task<int[]> IdsAsync();

    IAsyncEnumerable<string> StreamAsync();

    T[] Many<T>();
}

public interface IClock
{
    DateTime Now { get; }
}

public delegate int ParseNumber(string text, out int consumed);

public interface INamedService
{
    string Name { get; }
}

public interface IOrderStore : INamedService
{
    int Count(string customer);

    Task SaveAsync(string id);
}

public interface IAuditLog : INamedService
{
    string Last { get; }

    int Count(string customer);

    void Write(string line);
}

public interface IFlushable
{
    void Flush();
}

public class TaxTable(decimal rate)
{
    public decimal Rate { get; } = rate;

    public virtual decimal TaxOn(decimal amount) => amount * Rate;

    public virtual Task<decimal> TaxOnAsync(decimal amount) => Task.FromResult(TaxOn(amount));

    public virtual T Echo<T>(T value) => value;

    public decimal Gross(decimal amount) => amount + TaxOn(amount);
}

public abstract class Report
{
    protected Report(string title)
    {
        Heading = Describe(title);
    }

    public string Heading { get; }

    public abstract int Rows();

    public virtual string Describe(string title) => title + " (" + Rows() + " rows)";
}

public abstract class Pipeline
{
    public int Run(int input) => Step(input) + Finish();

    protected abstract int Step(int input);

    protected virtual int Finish() => 1;
}

public class Account
{
    public Account(string owner)
    {
        if (owner.Length == 0)
        {
            throw new ArgumentException("An account needs an owner.", nameof(owner));
        }

        Owner = owner;
    }

    protected Account()
        : this("nobody")
    {
    }

    public string Owner { get; }

    public virtual string Greeting() => "Hello, " + Owner;
}
