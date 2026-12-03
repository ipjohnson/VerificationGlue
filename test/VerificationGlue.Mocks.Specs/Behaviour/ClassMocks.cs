// case: mocks-behaviour-0017
// layer: behaviour
// origin: mocks.md, Class mocks: base calls by default, setups replace them, abstract members and MockOptions.NoBase
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

/// <summary>A class with virtual members of each kind, and constructors that take arguments.</summary>
public class PriceList
{
    public PriceList(string currency, decimal markup)
    {
        Currency = currency;
        Markup = markup;
    }

    public PriceList(string currency)
        : this(currency, 1m)
    {
    }

    public PriceList(Uri source)
        : this(source.Host)
    {
    }

    protected PriceList()
        : this("EUR")
    {
    }

    public string Currency { get; }

    public decimal Markup { get; }

    /// <summary>The number of times the base <see cref="Price"/> ran.</summary>
    public int BasePriceCalls { get; private set; }

    public List<string> Logged { get; } = [];

    public virtual string Label { get; set; } = "base";

    public virtual int this[int index] => index * 10;

    public virtual event EventHandler<decimal>? Changed;

    public virtual decimal Price(string sku)
    {
        BasePriceCalls++;
        return sku.Length * Markup;
    }

    public virtual void Log(string message) => Logged.Add(message);

    public virtual bool TryFind(string sku, out decimal price)
    {
        price = Price(sku);
        return true;
    }

    public virtual Task<decimal> PriceAsync(string sku) => Task.FromResult(Price(sku));

    public virtual T Echo<T>(T value) => value;

    /// <summary>Not virtual, so the mock runs it, and the virtual calls it makes reach the mock.</summary>
    public decimal Total(params string[] skus) => skus.Sum(Price);

    public void RaiseChanged(decimal price) => Changed?.Invoke(this, price);
}

/// <summary>An abstract class whose constructor makes virtual calls, which reach the mock before the constructor returns.</summary>
public abstract class Shape
{
    protected Shape(string name)
    {
        Name = name;
        Description = Describe();
    }

    public string Name { get; }

    /// <summary>What <see cref="Describe"/> returned while the base constructor ran.</summary>
    public string Description { get; }

    public abstract double Area();

    public abstract IReadOnlyList<string> Tags { get; }

    public virtual string Describe() => Name + " with area " + Area();
}

/// <summary>An abstract class whose public member calls protected members, which a test cannot call.</summary>
public abstract class Pipeline
{
    public int Run(int input) => Step(input) + Finish();

    protected abstract int Step(int input);

    protected virtual int Finish() => 1;
}

/// <summary>A class whose constructor throws after it made a virtual call.</summary>
public class Guarded
{
    public Guarded(bool fail)
    {
        Check();
        if (fail)
        {
            throw new InvalidOperationException("The constructor failed.");
        }
    }

    public virtual string Check() => "base";
}

public class ClassMocks
{
    [VerifyTest]
    public void Constructor_arguments_pick_the_constructor_that_takes_them()
    {
        var twoArguments = Mock.Of<PriceList>("USD", 2m);
        var oneArgument = Mock.Of<PriceList>("GBP");
        var noArguments = Mock.Of<PriceList>();

        Assert.Equal(("USD", 2m), (twoArguments.Currency, twoArguments.Markup));
        Assert.Equal(("GBP", 1m), (oneArgument.Currency, oneArgument.Markup));
        Assert.Equal(("EUR", 1m), (noArguments.Currency, noArguments.Markup));
    }

    [VerifyTest]
    public void An_unconfigured_virtual_member_calls_the_base_member()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Log("opened");

        Assert.Equal(6m, prices.Price("abc"));
        Assert.Equal("base", prices.Label);
        Assert.Equal(30, prices[3]);
        Assert.Equal(new[] { "opened" }, prices.Logged);
        Assert.True(prices.TryFind("ab", out var found));
        Assert.Equal(4m, found);
        Assert.Equal("x", prices.Echo("x"));
    }

    [VerifyTest]
    public async Task An_unconfigured_async_member_returns_the_base_task()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        Assert.Equal(8m, await prices.PriceAsync("abcd"));
    }

    [VerifyTest]
    public void A_setup_replaces_the_base_member_for_the_arguments_it_matches()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Price("abc").Returns(1m);
        prices.Setup().Price("ab").Returns(9m);
        prices.Label.Returns("set up");

        Assert.Equal(1m, prices.Price("abc"));
        Assert.Equal(9m, prices.Price("ab"));
        Assert.Equal(2m, prices.Price("a"));
        Assert.Equal("set up", prices.Label);
    }

    [VerifyTest]
    public void Received_and_Calls_count_calls_on_the_setup_path_and_the_base_path()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);
        prices.Price("set").Returns(1m);

        prices.Price("set");
        prices.Price("base");
        prices.Price("base");
        prices.Log("message");

        prices.Received(1).Price("set");
        prices.Received(2).Price("base");
        prices.Received().Log("message");
        prices.DidNotReceive().Price("other");
        Assert.Equal(3, prices.Calls().Price(Arg<string>.Any()).Count);
    }

    [VerifyTest]
    public void A_check_does_not_call_the_base_member()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);
        prices.Price("a");

        prices.Received().Price("a");
        prices.DidNotReceive().Price("b");

        Assert.Equal(1, prices.BasePriceCalls);
    }

    [VerifyTest]
    public void A_setup_with_matchers_or_in_the_typed_style_does_not_call_the_base_member()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Price(Arg.Any<string>()).Returns(5m);
        prices.Setup().Price("b").Returns(6m);

        Assert.Equal(0, prices.BasePriceCalls);
    }

    [VerifyTest]
    public void A_setup_with_plain_arguments_calls_the_base_member_once_while_it_is_made()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Price("a").Returns(5m);

        Assert.Equal(1, prices.BasePriceCalls);
        Assert.Empty(((IMock)prices).Adapter.ReceivedCalls());
        Assert.Equal(5m, prices.Price("a"));
        Assert.Equal(1, prices.BasePriceCalls);
    }

    [VerifyTest]
    public async Task A_plain_setup_on_a_member_whose_base_member_calls_another_binds_to_the_inner_call()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.PriceAsync("ab").Returns(9m);

        Assert.Equal(0m, prices.Price("ab"));
        Assert.Equal(0m, await prices.PriceAsync("ab"));
    }

    [VerifyTest]
    public async Task A_typed_setup_on_a_member_whose_base_member_calls_another_binds_to_that_member()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Setup().PriceAsync("ab").Returns(9m);

        Assert.Equal(9m, await prices.PriceAsync("ab"));
        Assert.Equal(4m, prices.Price("ab"));
        Assert.Equal(1, prices.BasePriceCalls);
    }

    [VerifyTest]
    public void A_non_virtual_member_runs_and_its_virtual_calls_reach_the_mock()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);
        prices.Price("b").Returns(10m);

        Assert.Equal(12m, prices.Total("a", "b"));
        prices.Received().Price("a");
        prices.Received().Price("b");
    }

    [VerifyTest]
    public void A_callback_runs_on_the_base_path()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);
        var seen = new List<string>();
        prices.When(p => p.Log(Arg.Any<string>())).Do(call => seen.Add(call.ArgAt<string>(0)));

        prices.Log("opened");

        Assert.Equal(new[] { "opened" }, seen);
        Assert.Equal(new[] { "opened" }, prices.Logged);
    }

    [VerifyTest]
    public void A_set_property_calls_the_base_setter_and_the_base_getter_returns_the_value()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);

        prices.Label = "sale";

        Assert.Equal("sale", prices.Label);
        prices.Received().Label = "sale";
    }

    [VerifyTest]
    public void An_event_handler_is_added_to_the_base_event_and_to_the_mock()
    {
        var prices = Mock.Of<PriceList>("USD", 2m);
        var seen = new List<decimal>();
        prices.Changed += (_, price) => seen.Add(price);

        prices.RaiseChanged(1m);
        prices.Changed += Raise.Event<EventHandler<decimal>>(prices, 2m);

        Assert.Equal(new[] { 1m, 2m }, seen);
    }

    [VerifyTest]
    public void NoBase_answers_every_virtual_member_with_an_auto_value()
    {
        var prices = Mock.Of<PriceList>(MockOptions.NoBase, "USD", 2m);

        prices.Log("opened");
        prices.Label = "sale";

        Assert.Equal("USD", prices.Currency);
        Assert.Equal(0m, prices.Price("abc"));
        Assert.Equal(0, prices[3]);
        Assert.Equal(0, prices.BasePriceCalls);
        Assert.Empty(prices.Logged);
        Assert.Equal("sale", prices.Label);
        prices.Received().Log("opened");
    }

    [VerifyTest]
    public void NoBase_keeps_setups()
    {
        var prices = Mock.Of<PriceList>(MockOptions.NoBase, "USD");

        prices.Price("a").Returns(3m);

        Assert.Equal(3m, prices.Price("a"));
        Assert.Equal(0, prices.BasePriceCalls);
    }

    [VerifyTest]
    public void An_abstract_member_returns_an_auto_value_until_it_is_set_up()
    {
        var square = Mock.Of<Shape>("square");

        Assert.Equal(0d, square.Area());
        Assert.Empty(square.Tags);

        square.Area().Returns(4d);
        square.Setup().Tags.Returns(new[] { "flat" });

        Assert.Equal(4d, square.Area());
        Assert.Equal(new[] { "flat" }, square.Tags);
        Assert.Equal("square with area 4", square.Describe());
    }

    [VerifyTest]
    public void A_protected_member_is_set_up_with_Setup_and_counted_with_Calls()
    {
        var pipeline = Mock.Of<Pipeline>();

        Assert.Equal(1, pipeline.Run(5));

        pipeline.Setup().Step(5).Returns(10);
        pipeline.Setup().Finish().Returns(2);

        Assert.Equal(12, pipeline.Run(5));
        Assert.Equal(2, pipeline.Run(6));
        Assert.Equal(2, pipeline.Calls().Step(5).Count);
        Assert.Equal(3, pipeline.Calls().Step(Arg<int>.Any()).Count);
        Assert.Equal(3, pipeline.Calls().Finish().Count);
        Assert.Equal("0 (Step received 3 calls: Step(5), Step(5), Step(6))", pipeline.Calls().Step(7).ToString());
    }

    [VerifyTest]
    public void NoBase_answers_a_protected_virtual_member_with_an_auto_value()
    {
        var pipeline = Mock.Of<Pipeline>(MockOptions.NoBase);

        Assert.Equal(0, pipeline.Run(5));
        Assert.Equal(1, pipeline.Calls().Finish().Count);
    }

    [VerifyTest]
    public async Task A_setup_on_HttpMessageHandler_SendAsync_answers_an_HttpClient()
    {
        var handler = Mock.Of<HttpMessageHandler>();
        handler.Setup()
            .SendAsync(Arg<HttpRequestMessage>.Is(request => request.RequestUri!.AbsolutePath == "/orders"), Arg<CancellationToken>.Any())
            .Returns(new HttpResponseMessage(System.Net.HttpStatusCode.Created));
        using var client = new HttpClient(handler);

        var response = await client.PostAsync("https://shop.test/orders", null);

        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, handler.Calls().SendAsync(Arg<HttpRequestMessage>.Any(), Arg<CancellationToken>.Any()).Count);
        Assert.Equal(0, handler.Calls().SendAsync(Arg<HttpRequestMessage>.Is(request => request.Method == HttpMethod.Get), Arg<CancellationToken>.Any()).Count);
    }

    [VerifyTest]
    public async Task HttpClient_throws_when_no_setup_answers_HttpMessageHandler_SendAsync()
    {
        var handler = Mock.Of<HttpMessageHandler>();
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetAsync("https://shop.test/orders"));

        Assert.Equal(1, handler.Calls().SendAsync(Arg<HttpRequestMessage>.Any(), Arg<CancellationToken>.Any()).Count);
    }

    [VerifyTest]
    public void A_virtual_call_from_the_base_constructor_reaches_the_mock_and_calls_the_base_member()
    {
        var square = Mock.Of<Shape>("square");

        Assert.Equal("square with area 0", square.Description);
        square.Received(1).Describe();
        square.Received(1).Area();
    }

    [VerifyTest]
    public void NoBase_applies_to_virtual_calls_from_the_base_constructor()
    {
        var square = Mock.Of<Shape>(MockOptions.NoBase, "square");

        Assert.Equal("", square.Description);
        square.Received(1).Describe();
        square.DidNotReceive().Area();
    }

    [VerifyTest]
    public void An_exception_from_the_base_constructor_is_not_wrapped_and_drops_the_options()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Mock.Of<Guarded>(MockOptions.NoBase, true));
        var next = Mock.Of<Guarded>(false);

        Assert.Equal("The constructor failed.", error.Message);
        Assert.Equal("base", next.Check());
    }

    [VerifyTest]
    public void A_class_mock_from_the_registry_uses_the_parameterless_constructor()
    {
        var prices = (PriceList)MockRegistry.Create(typeof(PriceList));

        Assert.Equal("EUR", prices.Currency);
        Assert.Equal(3m, prices.Price("abc"));
    }

    [VerifyTest]
    public void Arguments_that_no_constructor_takes_fail_with_the_constructors_in_the_message()
    {
        object?[] arguments = [5];

        var error = Assert.Throws<ArgumentException>(() => Mock.Of<PriceList>(arguments));

        Assert.StartsWith("No constructor of VerificationGlue.Mocks.Specs.Behaviour.PriceList takes the arguments (System.Int32).", error.Message);
        Assert.Contains("\n  PriceList(string currency, decimal markup)", error.Message);
        Assert.Contains("\n  PriceList()", error.Message);
    }

    [VerifyTest]
    public void A_null_argument_that_two_constructors_take_fails_as_ambiguous()
    {
        object?[] arguments = [null];

        var error = Assert.Throws<ArgumentException>(() => Mock.Of<PriceList>(arguments));

        Assert.StartsWith("More than one constructor of VerificationGlue.Mocks.Specs.Behaviour.PriceList takes the arguments (null).", error.Message);
    }

    [VerifyTest]
    public void A_class_without_a_parameterless_constructor_fails_without_arguments()
    {
        var error = Assert.Throws<ArgumentException>(() => MockRegistry.Create(typeof(Shape)));

        Assert.StartsWith("No constructor of VerificationGlue.Mocks.Specs.Behaviour.Shape takes the arguments ().", error.Message);
        Assert.Contains("\n  Shape(string name)", error.Message);
    }

    [VerifyTest]
    public void An_interface_mock_refuses_constructor_arguments()
    {
        object?[] arguments = [1];

        var error = Assert.Throws<ArgumentException>(() => Mock.Of<ICalculator>(arguments));

        Assert.Contains("is an interface, so its mock takes no constructor arguments", error.Message);
    }

    [VerifyTest]
    public void An_interface_mock_ignores_NoBase()
    {
        var calc = Mock.Of<ICalculator>(MockOptions.NoBase);

        calc.Add(1, 2).Returns(3);

        Assert.Equal(3, calc.Add(1, 2));
    }
}
