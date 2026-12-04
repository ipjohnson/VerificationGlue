// case: mocks-behaviour-0019
// layer: behaviour
// origin: migrate-from-nsubstitute.md, Substitute.For<T1, T2>() becomes Mock.Of<T1, T2>()
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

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

public interface INamedService
{
    string Name { get; }
}

public interface IFlushable
{
    void Flush();
}

public class SeveralInterfaces
{
    [VerifyTest]
    public void A_cast_from_one_interface_to_the_other_returns_the_same_mock()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();

        var log = (IAuditLog)store;

        Assert.Same(store, log);
        Assert.Same(store, (IOrderStore)log);
        Assert.Same(MockAdapter.Of(store), MockAdapter.Of(log));
    }

    [VerifyTest]
    public async Task A_setup_made_through_either_interface_answers_calls_made_through_either()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        store.Count("ana").Returns(2);
        log.Last.Returns("saved");
        store.SaveAsync("7").Throws(new TimeoutException());

        Assert.Equal(2, ((IOrderStore)log).Count("ana"));
        Assert.Equal("saved", ((IAuditLog)store).Last);
        await Assert.ThrowsAsync<TimeoutException>(() => ((IOrderStore)log).SaveAsync("7"));
    }

    [VerifyTest]
    public void Members_with_the_same_signature_in_two_interfaces_are_set_up_apart()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        store.Count("ana").Returns(2);
        log.Count("ana").Returns(5);

        Assert.Equal(2, store.Count("ana"));
        Assert.Equal(5, log.Count("ana"));
    }

    [VerifyTest]
    public void A_member_of_a_base_interface_both_share_is_one_member()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        log.Name.Returns("orders");

        Assert.Equal("orders", store.Name);
        Assert.Equal("orders", ((INamedService)store).Name);
        _ = log.Received(2).Name;
    }

    [VerifyTest]
    public void Received_checks_calls_made_through_either_interface()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        log.Write("saved 7");
        store.Count("ana");

        ((IAuditLog)store).Received(1).Write("saved 7");
        ((IOrderStore)log).Received(1).Count("ana");
        log.DidNotReceive().Count("ana");
        Assert.Equal(["Write", "Count"], MockAdapter.Of(log).ReceivedCalls().Select(call => call.MemberName));

        store.ClearReceivedCalls();
        log.DidNotReceive().Write("saved 7");
    }

    [VerifyTest]
    public void Received_InOrder_checks_calls_made_through_both_interfaces()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        store.Count("ana");
        log.Write("counted");

        Received.InOrder(() =>
        {
            store.Count("ana");
            log.Write("counted");
        });
        Assert.Throws<ReceivedCallsException>(() => Received.InOrder(() =>
        {
            log.Write("counted");
            store.Count("ana");
        }));
    }

    [VerifyTest]
    public void The_typed_surface_of_either_interface_sets_up_and_counts_the_same_mock()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();
        var log = (IAuditLog)store;

        store.Setup().Count(Arg<string>.Any()).Returns(3);
        log.Setup().Count(Arg<string>.Any()).Returns(4);
        log.Setup().Last.Returns("typed");
        log.Setup().Name.Returns("audit");

        Assert.Equal(3, store.Count("ana"));
        Assert.Equal(4, log.Count("ana"));
        Assert.Equal("typed", log.Last);
        Assert.Equal("audit", store.Name);

        log.Write("one");
        log.Write("two");
        Assert.True(log.Calls().Write(Arg<string>.Any()) == 2);
        Assert.True(store.Calls().Count("ana") == 1);
        Assert.True(log.Calls().Count("ana") == 1);
        Assert.True(store.Calls().Name == 1);
    }

    [VerifyTest]
    public void A_mock_of_three_interfaces_answers_each_of_them()
    {
        var store = Mock.Of<IOrderStore, IAuditLog, IFlushable>();
        var flushable = (IFlushable)store;

        ((IAuditLog)flushable).Last.Returns("flushed");
        flushable.Flush();

        Assert.Equal("flushed", ((IAuditLog)store).Last);
        ((IFlushable)store).Received(1).Flush();
        Assert.True(flushable.Calls().Flush() == 1);
    }

    [VerifyTest]
    public void Received_names_the_mock_of_both_interfaces_in_its_message()
    {
        var store = Mock.Of<IOrderStore, IAuditLog>();

        var error = Assert.Throws<ReceivedCallsException>(() => ((IAuditLog)store).Received().Write("x"));

        Assert.StartsWith(
            "Expected at least one call to VerificationGlue_Mocks_Specs_Behaviour_IOrderStore_And_VerificationGlue_Mocks_Specs_Behaviour_IAuditLog_Mock.Write(x)",
            error.Message);
    }

    [VerifyTest]
    public void A_pair_no_call_site_names_throws_with_the_types_to_name()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Make<IFlushable, IAuditLog>());

        Assert.Equal(
            "No mock was generated for VerificationGlue.Mocks.Specs.Behaviour.IFlushable, VerificationGlue.Mocks.Specs.Behaviour.IAuditLog together. " +
            "Each type must be an interface, and the call must name them, such as Mock.Of<IFlushable, IAuditLog>(), " +
            "because a call inside a generic helper does not tell the generator which types to combine.",
            error.Message);
    }

    private static T1 Make<T1, T2>()
        where T1 : class
        where T2 : class => Mock.Of<T1, T2>();
}
