using System.Net;
using VerificationGlue.Mocks;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MocksGuide;

#region mocks-class-target
public class TaxTable(decimal rate)
{
    public decimal Rate { get; } = rate;

    public virtual decimal TaxOn(decimal amount) => amount * Rate;

    public decimal Gross(decimal amount) => amount + TaxOn(amount);
}
#endregion

#region mocks-class-abstract-target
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
#endregion

#region mocks-class-throwing-target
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

    public string Owner { get; }

    public virtual string Greeting() => "Hello, " + Owner;
}
#endregion

public class ClassMocks
{
    [Fact]
    public void An_unconfigured_member_calls_the_base_member()
    {
        #region mocks-class-base
        var taxes = Mock.Of<TaxTable>(0.2m);

        Verify(taxes.TaxOn(100m) == 20m);
        Verify(taxes.Gross(100m) == 120m);
        #endregion
    }

    [Fact]
    public void A_setup_replaces_the_base_member()
    {
        #region mocks-class-setup
        var taxes = Mock.Of<TaxTable>(0.2m);
        taxes.Setup().TaxOn(100m).Returns(5m);

        Verify(taxes.Gross(100m) == 105m);
        Verify(taxes.Gross(50m) == 60m);
        Verify(taxes.Calls().TaxOn(Arg<decimal>.Any()) == 2);
        #endregion
    }

    [Fact]
    public async Task A_protected_member_is_set_up_with_Setup()
    {
        #region mocks-class-protected
        var handler = Mock.Of<HttpMessageHandler>();
        handler.Setup()
            .SendAsync(Arg<HttpRequestMessage>.Is(request => request.RequestUri!.AbsolutePath == "/orders"), Arg<CancellationToken>.Any())
            .Returns(new HttpResponseMessage(HttpStatusCode.Created));
        using var client = new HttpClient(handler);

        var response = await client.PostAsync("https://shop.test/orders", null, TestContext.Current.CancellationToken);

        Verify(response.StatusCode == HttpStatusCode.Created);
        Verify(handler.Calls().SendAsync(Arg<HttpRequestMessage>.Any(), Arg<CancellationToken>.Any()) == 1);
        #endregion
    }

    [Fact]
    public void An_abstract_member_returns_an_auto_value()
    {
        #region mocks-class-abstract
        var report = Mock.Of<Report>("Sales");

        Verify(report.Heading == "Sales (0 rows)");
        report.Rows().Returns(3);
        Verify(report.Describe("Sales") == "Sales (3 rows)");
        #endregion
    }

    [Fact]
    public void NoBase_turns_the_base_calls_off()
    {
        #region mocks-class-no-base
        var taxes = Mock.Of<TaxTable>(MockOptions.NoBase, 0.2m);

        Verify(taxes.TaxOn(100m) == 0m);
        Verify(taxes.Gross(100m) == 100m);
        Verify(taxes.Rate == 0.2m);
        #endregion
    }

    [Fact]
    public void A_call_from_the_base_constructor_is_recorded()
    {
        #region mocks-class-constructor-calls
        var report = Mock.Of<Report>(MockOptions.NoBase, "Sales");

        Verify(report.Heading == "");
        report.Received(1).Describe("Sales");
        #endregion
    }

    [Fact]
    public void An_exception_from_the_base_constructor_is_not_wrapped()
    {
        #region mocks-class-constructor-throws
        var error = ThrowsExactly<ArgumentException>(() => Mock.Of<Account>(MockOptions.NoBase, ""));

        Verify(error.ParamName == "owner");
        Verify(Mock.Of<Account>("Ana").Greeting() == "Hello, Ana");
        #endregion
    }
}
