using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;

namespace Hardening.Specs.Interactions;

public sealed record Item(int Id);

/// <summary>A generic interface whose <see cref="Shelf"/> member returns a recursive mock of another generic interface.</summary>
public interface ICatalog<T>
{
    IShelf<T> Shelf(string name);

    Task<IShelf<T>> OpenAsync(string name);
}

/// <summary>Reached through <see cref="ICatalog{T}.Shelf"/>, with async members and a generic async method.</summary>
public interface IShelf<T>
{
    Task<T> FindAsync(int id);

    ValueTask<int> CountAsync();

    Task<TResult> MapAsync<TResult>(int id);
}

/// <summary>
/// MIX-004 of docs/design/hardening.md: the async members of a recursive mock of a generic type, set
/// up in the NSubstitute style and the typed style on one mock. The last matching setup wins whatever
/// its style (<c>CD-02</c>), the recursive mock and the returned values keep their identity
/// (<c>CD-03</c>), and setups and checks add no received calls.
/// </summary>
[Trait("Step", "5")]
public partial class RecursiveGenericAsyncSpecs
{
    [VerifyTest]
    public async Task Both_styles_set_up_the_async_members_of_a_generic_recursive_mock()
    {
        var catalog = Mock.Of<ICatalog<Item>>();
        var shelf = catalog.Shelf("a");
        Item one = new(1), fallback = new(0), three = new(3);

        shelf.FindAsync(1).Returns(one);
        shelf.Setup().FindAsync(Arg<int>.Any()).Returns(fallback);
        shelf.FindAsync(3).Returns(three);
        shelf.Setup().CountAsync().Returns(2);
        shelf.MapAsync<string>(1).Returns("one");
        shelf.Setup().MapAsync<string>(Arg<int>.Any()).Returns("any");
        shelf.MapAsync<int>(Arg.Any<int>()).Returns(7);

        catalog.Shelf("a").Should().BeSameAs(shelf);
        catalog.Shelf("b").Should().NotBeSameAs(shelf);
        (await catalog.Shelf("a").FindAsync(1)).Should().BeSameAs(fallback);
        (await shelf.FindAsync(3)).Should().BeSameAs(three);
        (await shelf.FindAsync(4)).Should().BeSameAs(fallback);
        (await shelf.CountAsync()).Should().Be(2);
        (await shelf.MapAsync<string>(1)).Should().Be("any");
        (await shelf.MapAsync<string>(2)).Should().Be("any");
        (await shelf.MapAsync<int>(1)).Should().Be(7);
        (await catalog.Shelf("b").FindAsync(1)).Should().BeNull();

        shelf.Calls().FindAsync(Arg<int>.Any()).Count.Should().Be(3);
        shelf.Calls().FindAsync(1).Count.Should().Be(1);
        shelf.Calls().CountAsync().Count.Should().Be(1);
        shelf.Calls().MapAsync<string>(Arg<int>.Any()).Count.Should().Be(2);
        shelf.Calls().MapAsync<int>(Arg<int>.Any()).Count.Should().Be(1);
        _ = shelf.Received(1).FindAsync(3);
        _ = shelf.DidNotReceive().FindAsync(2);
        MockAdapter.Of(shelf).ReceivedCalls().Count.Should().Be(7);
        catalog.Calls().Shelf("a").Count.Should().Be(3);
        catalog.Calls().Shelf("b").Count.Should().Be(2);
        MockAdapter.Of(catalog).ReceivedCalls().Count.Should().Be(5);
    }

    [VerifyTest]
    public async Task An_async_member_that_returns_the_generic_type_gives_the_instance_each_style_sets_up()
    {
        var catalog = Mock.Of<ICatalog<Item>>();
        var shelf = catalog.Shelf("a");
        var other = Mock.Of<ICatalog<Item>>().Shelf("a");

        (await catalog.OpenAsync("a")).Should().BeNull();

        catalog.OpenAsync("a").Returns(shelf);
        var first = await catalog.OpenAsync("a");
        catalog.Setup().OpenAsync(Arg<string>.Any()).Returns(other);
        var second = await catalog.OpenAsync("a");
        catalog.OpenAsync("a").Returns(shelf);
        var third = await catalog.OpenAsync("a");

        first.Should().BeSameAs(shelf);
        second.Should().BeSameAs(other);
        third.Should().BeSameAs(shelf);
        (await catalog.OpenAsync("b")).Should().BeSameAs(other);
        catalog.Shelf("a").Should().BeSameAs(shelf);

        third.Setup().FindAsync(5).Returns(new Item(5));
        (await shelf.FindAsync(5)).Id.Should().Be(5);
        catalog.Calls().OpenAsync("a").Count.Should().Be(4);
        catalog.Calls().OpenAsync(Arg<string>.Any()).Count.Should().Be(5);
        catalog.Calls().Shelf(Arg<string>.Any()).Count.Should().Be(2);
        shelf.Calls().FindAsync(5).Count.Should().Be(1);
        MockAdapter.Of(other).ReceivedCalls().Count.Should().Be(0);
    }
}
