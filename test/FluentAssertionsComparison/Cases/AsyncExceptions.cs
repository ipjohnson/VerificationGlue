namespace FluentAssertionsComparison.Cases;

[Area("Async exceptions", 10)]
public static class AsyncExceptions
{
    [Case("ThrowAsync and ThrowExactlyAsync")]
    public static async Task ThrowAsync(Observations observe)
    {
        Func<Task> checkout = async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("The cart is empty.");
        };

        await observe.CheckAsync("checkout.Should().ThrowAsync<InvalidOperationException>()", () => checkout.Should().ThrowAsync<InvalidOperationException>());
        await observe.CheckAsync("checkout.Should().ThrowAsync<Exception>()", () => checkout.Should().ThrowAsync<Exception>());
        await observe.CheckAsync("checkout.Should().ThrowAsync<FormatException>()", () => checkout.Should().ThrowAsync<FormatException>());
        await observe.CheckAsync("checkout.Should().ThrowExactlyAsync<InvalidOperationException>()", () => checkout.Should().ThrowExactlyAsync<InvalidOperationException>());
        await observe.CheckAsync("checkout.Should().ThrowExactlyAsync<Exception>()", () => checkout.Should().ThrowExactlyAsync<Exception>());
    }

    [Case("NotThrowAsync")]
    public static async Task NotThrowAsync(Observations observe)
    {
        Func<Task> quiet = () => Task.CompletedTask;
        Func<Task> checkout = async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("The cart is empty.");
        };

        await observe.CheckAsync("quiet.Should().NotThrowAsync()", () => quiet.Should().NotThrowAsync());
        await observe.CheckAsync("checkout.Should().NotThrowAsync()", () => checkout.Should().NotThrowAsync());
        await observe.CheckAsync("quiet.Should().ThrowAsync<Exception>()", () => quiet.Should().ThrowAsync<Exception>());
    }

    [Case("An exception thrown before the task is returned")]
    public static async Task Thrown_before_the_task(Observations observe)
    {
        Func<Task> early = () => throw new InvalidOperationException("No cart.");

        await observe.CheckAsync("early.Should().ThrowAsync<InvalidOperationException>()", () => early.Should().ThrowAsync<InvalidOperationException>());
        await observe.CheckAsync("early.Should().NotThrowAsync()", () => early.Should().NotThrowAsync());
    }

    [Case("A cancelled task")]
    public static async Task Cancelled(Observations observe)
    {
        Func<Task> cancelled = () => Task.FromCanceled(new CancellationToken(canceled: true));

        await observe.CheckAsync("cancelled.Should().ThrowAsync<OperationCanceledException>()", () => cancelled.Should().ThrowAsync<OperationCanceledException>());
        await observe.CheckAsync("cancelled.Should().ThrowExactlyAsync<OperationCanceledException>()", () => cancelled.Should().ThrowExactlyAsync<OperationCanceledException>());
    }

    [Case("WithMessage and Which after ThrowAsync")]
    public static async Task WithMessage(Observations observe)
    {
        Func<Task> checkout = async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("The cart is empty.");
        };

        await observe.CheckAsync("ThrowAsync<InvalidOperationException>().WithMessage(\"*empty*\")", () => checkout.Should().ThrowAsync<InvalidOperationException>().WithMessage("*empty*"));
        await observe.CheckAsync("ThrowAsync<InvalidOperationException>().WithMessage(\"*full*\")", () => checkout.Should().ThrowAsync<InvalidOperationException>().WithMessage("*full*"));
        await observe.ValueAsync("ThrowAsync<InvalidOperationException>() Which.Message", async () => (await checkout.Should().ThrowAsync<InvalidOperationException>()).Which.Message);
    }
}
