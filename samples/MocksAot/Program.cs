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
