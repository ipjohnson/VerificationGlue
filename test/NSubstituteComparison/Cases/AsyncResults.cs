using System.Runtime.CompilerServices;

namespace NSubstituteComparison.Cases;

[Area("Async results", 4)]
public static class AsyncResults
{
    [Case("An unconfigured Task<int> is complete with 0")]
    public static async Task Unconfigured_task_of_int(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var task = calc.ComputeAsync(1);

        observe.Record("IsCompletedSuccessfully", task.IsCompletedSuccessfully);
        observe.Record("result", await task);
    }

    [Case("An unconfigured Task<string> is complete with an empty string")]
    public static async Task Unconfigured_task_of_string(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        var task = calc.NameAsync();

        observe.Record("IsCompletedSuccessfully", task.IsCompletedSuccessfully);
        observe.Record("result", await task);
    }

    [Case("An unconfigured Task and ValueTask<int> are complete")]
    public static async Task Unconfigured_task_and_value_task(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();

        observe.Record("SaveAsync().IsCompletedSuccessfully", calc.SaveAsync().IsCompletedSuccessfully);
        var count = calc.CountAsync();
        observe.Record("CountAsync().IsCompletedSuccessfully", count.IsCompletedSuccessfully);
        observe.Record("CountAsync() result", await count);
    }

    [Case("Returns with a value on a Task<int> member")]
    public static async Task Returns_a_value_for_a_task(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(5).Returns(25);

        observe.Record("ComputeAsync(5)", await calc.ComputeAsync(5));
        observe.Record("ComputeAsync(6)", await calc.ComputeAsync(6));
    }

    [Case("Returns with a task on a Task<int> member")]
    public static async Task Returns_a_task(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(5).Returns(Task.FromResult(25));

        observe.Record("ComputeAsync(5)", await calc.ComputeAsync(5));
    }

    [Case("Returns with a faulted task")]
    public static async Task Returns_a_faulted_task(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(0).Returns(Task.FromException<int>(new InvalidOperationException()));

        var task = calc.ComputeAsync(0);
        observe.Record("IsFaulted", task.IsFaulted);
        try
        {
            await task;
        }
        catch (Exception exception)
        {
            observe.Record("await", exception.GetType().Name);
        }
    }

    [Case("Returns with a cancelled task")]
    public static async Task Returns_a_cancelled_task(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(0).Returns(Task.FromCanceled<int>(new CancellationToken(canceled: true)));

        var task = calc.ComputeAsync(0);
        observe.Record("IsCanceled", task.IsCanceled);
        try
        {
            await task;
        }
        catch (Exception exception)
        {
            observe.Record("await", exception.GetType().Name);
        }
    }

    [Case("Throws on a Task<int> member throws when the member is called")]
    public static void Throws_on_an_async_member(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(0).Throws(new InvalidOperationException());

        observe.Try("ComputeAsync(0)", () => calc.ComputeAsync(0));
    }

    [Case("ThrowsAsync on a Task<int> member returns a faulted task")]
    public static async Task Throws_async_on_a_task_of_int(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(0).ThrowsAsync(new InvalidOperationException());

        var first = calc.ComputeAsync(0);
        var second = calc.ComputeAsync(0);
        observe.Record("IsFaulted", first.IsFaulted);
        observe.Record("a new task on each call", !ReferenceEquals(first, second));
        observe.Record("the same exception on each call", ReferenceEquals(first.Exception!.InnerException, second.Exception!.InnerException));
        await observe.TryAsync("await ComputeAsync(0)", () => calc.ComputeAsync(0));
        observe.Record("ComputeAsync(1)", await calc.ComputeAsync(1));
    }

    [Case("ThrowsAsync on Task, ValueTask and ValueTask<int> members")]
    public static async Task Throws_async_on_other_task_types(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.SaveAsync().ThrowsAsync(new InvalidOperationException());
        calc.FlushAsync().ThrowsAsync(new TimeoutException());
        calc.CountAsync().ThrowsAsync(new ArgumentException());

        observe.Record("SaveAsync().IsFaulted", calc.SaveAsync().IsFaulted);
        await observe.TryAsync("await SaveAsync()", () => calc.SaveAsync());
        observe.Record("FlushAsync().IsFaulted", calc.FlushAsync().IsFaulted);
        await observe.TryAsync("await FlushAsync()", async () => await calc.FlushAsync());
        observe.Record("CountAsync().IsFaulted", calc.CountAsync().IsFaulted);
        await observe.TryAsync("await CountAsync()", async () => await calc.CountAsync());
    }

    [Case("ThrowsAsync with a factory that reads the arguments")]
    public static async Task Throws_async_from_a_factory(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(Arg.Any<int>()).ThrowsAsync(x => new ArgumentException("value " + x.ArgAt<int>(0)));

        try
        {
            await calc.ComputeAsync(4);
        }
        catch (ArgumentException exception)
        {
            observe.Record("message", exception.Message);
        }
    }

    [Case("ThrowsAsync with an exception type creates a new exception on each call")]
    public static async Task Throws_async_with_an_exception_type(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.SaveAsync().ThrowsAsync<TimeoutException>();
        calc.FlushAsync().ThrowsAsync<InvalidOperationException>();
        calc.CountAsync().ThrowsAsync<int, ArgumentException>();

        var first = calc.SaveAsync();
        var second = calc.SaveAsync();
        observe.Record("a new exception on each call", !ReferenceEquals(first.Exception!.InnerException, second.Exception!.InnerException));
        await observe.TryAsync("await SaveAsync()", () => calc.SaveAsync());
        await observe.TryAsync("await FlushAsync()", async () => await calc.FlushAsync());
        await observe.TryAsync("await CountAsync()", async () => await calc.CountAsync());
    }

    [Case("ThrowsAsync with an exception type on a Task<int> member")]
    public static async Task Throws_async_with_an_exception_type_on_a_task_of_int(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        observe.Try("ComputeAsync(0).ThrowsAsync<TimeoutException>()", () => calc.ComputeAsync(0).ThrowsAsync<TimeoutException>());

        await observe.TryAsync("await ComputeAsync(0)", () => calc.ComputeAsync(0));
    }

    [Case("The call inside ThrowsAsync is not a received call")]
    public static void Throws_async_setup_call_is_not_received(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();
        calc.ComputeAsync(0).ThrowsAsync(new InvalidOperationException());

        observe.Try("DidNotReceive().ComputeAsync(0)", () => calc.DidNotReceive().ComputeAsync(0));
    }

    [Case("A setup whose value comes from an await")]
    [Difference(
        "VerificationGlue.Mocks keeps the last call in an AsyncLocal, so it follows the setup across the await. " +
        "NSubstitute keeps it per thread, so a setup whose await resumes on another thread loses its call.")]
    public static async Task Returns_with_an_await(Observations observe)
    {
        var calc = Mock.Of<ICalculator>();

        await observe.TryAsync("Add(1, 2).Returns(await LoadOnAnotherThread(10))", async () => calc.Add(1, 2).Returns(await LoadOnAnotherThread(10)));

        observe.Record("Add(1, 2)", calc.Add(1, 2));
    }

    /// <summary>Gives <paramref name="value"/> after the await, which always resumes on a new thread.</summary>
    internal static NewThread LoadOnAnotherThread(int value) => new(value);

    internal readonly struct NewThread(int value) : INotifyCompletion
    {
        public bool IsCompleted => false;

        public NewThread GetAwaiter() => this;

        public int GetResult() => value;

        public void OnCompleted(Action continuation) => new Thread(() => continuation()).Start();
    }
}
