using System.Runtime.CompilerServices;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// This project does not run the generator. RegisterComparers registers hand-written comparers from a
// module initializer, as generated code does, so the calls here reach them by type.
public class EquivalenceComparerSpecs
{
    private static readonly DateTime Issued = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);

    [ModuleInitializer]
    internal static void RegisterComparers()
    {
        EquivalenceComparers.Register<Invoice, Invoice>(CompareInvoices);
        EquivalenceComparers.Register<InvoiceRow, Invoice>(CompareRowWithInvoice);
    }

    [VerifyTest]
    public void A_registered_comparer_compares_member_by_member()
    {
        var actual = Sample() with { Total = 31m, Customer = new Customer(7, "Bob") };
        var expected = Sample();

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, expected));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to expected\n" +
            "  Total: expected 30, found 31\n" +
            "  Customer.Name: expected \"Ann\", found \"Bob\"" + At(line),
            failure.Message);
        VerifyEquivalent(Sample(), Sample());
    }

    [VerifyTest]
    public void A_call_that_passes_its_line_reports_that_line()
    {
        var actual = Sample() with { Id = 2 };

        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, Sample(), line: 42));

        Assert.Equal("VerifyEquivalent failed: actual is not equivalent to Sample()\n  Id: expected 1, found 2" + At(42), failure.Message);
        Assert.Equal(42, failure.Check!.Line);
    }

    [VerifyTest]
    public void CheckEquivalent_with_a_registered_comparer_records_the_failure_in_the_scope()
    {
        var actual = Sample() with { Id = 2 };

        var scope = VerifyScope.Begin();
        var line = NextLine();
        CheckEquivalent(actual, Sample());
        CheckEquivalent(actual, Sample(), options => options.Ignore(x => x.Id));

        Assert.Equal(
            "1 check failed\n\nCheckEquivalent failed: actual is not equivalent to Sample()\n  Id: expected 1, found 2" + At(line),
            Assert.Throws<VerifyException>(scope.Dispose).Message);
    }

    [VerifyTest]
    public void A_registered_pair_of_two_types_is_used_with_the_options_of_the_expected_type()
    {
        var row = new InvoiceRow(1, 31m);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(row, Sample()));
        VerifyEquivalent(row, Sample(), options => options.Ignore(x => x.Total));
        var scope = VerifyScope.Begin();
        CheckEquivalent(row, Sample(), options => options.Tolerance(x => x.Total, 0.5m));

        Assert.Equal("VerifyEquivalent failed: row is not equivalent to Sample()\n  Total: expected 30, found 31" + At(line), failure.Message);
        Assert.Equal(
            "1 check failed\n\nCheckEquivalent failed: row is not equivalent to Sample()\n  Total: expected 30 within 0.5, found 31" + At(line + 3),
            Assert.Throws<VerifyException>(scope.Dispose).Message);
    }

    [VerifyTest]
    public void An_unregistered_pair_compares_with_Equals_and_does_not_run_the_options()
    {
        var actual = new Unregistered(1);

        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, new Unregistered(2), options => throw new InvalidOperationException("ran"), line: 42));
        var pair = Assert.Throws<VerifyException>(() => VerifyEquivalent(Sample(), new InvoiceRow(1, 30m), line: 43));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to new Unregistered(2)\n" +
            "  expected Unregistered { X = 2 }, found Unregistered { X = 1 }\n" +
            "  compared with Equals, because the VerificationGlue generator registered no comparer for these types" + At(42),
            failure.Message);
        Assert.StartsWith("VerifyEquivalent failed: Sample() is not equivalent to new InvoiceRow(1, 30m)\n  expected InvoiceRow", pair.Message);
        Assert.EndsWith("\n  compared with Equals, because the VerificationGlue generator registered no comparer for these types" + At(43), pair.Message);
    }

    [VerifyTest]
    public void Ignore_reaches_the_comparer_with_the_member_path()
    {
        var actual = Sample() with { Id = 2, Customer = new Customer(7, "Bob") };

        VerifyEquivalent(actual, Sample(), options => options.Ignore(x => x.Id).Ignore(x => x.Customer.Name));
        VerifyEquivalent(actual, Sample(), options => options.Ignore(x => x.Id).Ignore(x => x.Customer));
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, Sample(), options => options.Ignore(x => x.Id)));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to Sample()\n" +
            "  Customer.Name: expected \"Ann\", found \"Bob\"" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void IgnoreEach_reaches_the_comparer_with_the_collection_and_the_member_path()
    {
        var actual = Sample() with { Lines = [new Line("a", 5), new Line("b", 6)] };

        VerifyEquivalent(actual, Sample(), options => options.IgnoreEach(x => x.Lines, line => line.Quantity));
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, Sample(), options => options.IgnoreEach(x => x.Lines, line => line.Sku)));

        Assert.Equal(
            "VerifyEquivalent failed: actual is not equivalent to Sample()\n" +
            "  Lines[0].Quantity: expected 1, found 5\n" +
            "  Lines[1].Quantity: expected 2, found 6" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void Unordered_reaches_the_comparer_with_the_member_path()
    {
        var reordered = Sample() with { Lines = [new Line("b", 2), new Line("a", 1)] };
        var changed = Sample() with { Lines = [new Line("b", 2), new Line("c", 1)] };

        VerifyEquivalent(reordered, Sample(), options => options.Unordered(x => x.Lines));
        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(changed, Sample(), options => options.Unordered(x => x.Lines)));

        Assert.Equal(
            "VerifyEquivalent failed: changed is not equivalent to Sample()\n" +
            "  Lines: missing Line { Sku = a, Quantity = 1 }\n" +
            "  Lines: extra Line { Sku = c, Quantity = 1 }" + At(line),
            failure.Message);
    }

    [VerifyTest]
    public void Tolerance_reaches_the_comparer_with_the_member_path_and_its_value()
    {
        var actual = Sample() with { Total = 30.4m, IssuedAt = Issued.AddMilliseconds(800) };

        VerifyEquivalent(actual, Sample(), options => options.Tolerance(x => x.Total, 0.5m).Tolerance(x => x.IssuedAt, TimeSpan.FromSeconds(1)));
        var line = NextLine();
        var total = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, Sample(), options => options.Tolerance(x => x.Total, 0.1m).Tolerance(x => x.Total, 0.2m).Tolerance(x => x.IssuedAt, TimeSpan.FromSeconds(1))));
        var issued = Assert.Throws<VerifyException>(() => VerifyEquivalent(actual, Sample(), options => options.Tolerance(x => x.Total, 0.5m).Tolerance(x => x.IssuedAt, TimeSpan.FromMilliseconds(500))));

        Assert.Equal("VerifyEquivalent failed: actual is not equivalent to Sample()\n  Total: expected 30 within 0.2, found 30.4" + At(line), total.Message);
        Assert.StartsWith("VerifyEquivalent failed: actual is not equivalent to Sample()\n  IssuedAt: expected ", issued.Message);
        Assert.Contains(" within 00:00:00.5000000, found ", issued.Message);
    }

    [VerifyTest]
    public void Reaches_says_whether_an_option_names_a_member_at_or_below_a_path()
    {
        var options = new EquivalenceOptions<Invoice>()
            .Ignore(x => x.Customer.Name)
            .Tolerance(x => x.Total, 1m)
            .IgnoreEach(x => x.Lines, line => line.Sku);
        var unordered = new EquivalenceOptions<Invoice>().Unordered(x => x.Lines);

        Assert.True(options.Reaches(""));
        Assert.True(options.Reaches("Customer"));
        Assert.True(options.Reaches("Customer.Name"));
        Assert.True(options.Reaches("Total"));
        Assert.True(options.Reaches("Lines"));
        Assert.False(options.Reaches("Cust"));
        Assert.False(options.Reaches("Customer.Id"));
        Assert.False(options.Reaches("IssuedAt"));
        Assert.True(unordered.Reaches("Lines"));
        Assert.False(unordered.Reaches("Customer"));
    }

    [VerifyTest]
    public void ReachesOnEach_says_whether_an_IgnoreEach_names_a_member_at_or_below_a_path_of_each_item()
    {
        var options = new EquivalenceOptions<Invoice>().IgnoreEach(x => x.Lines, line => line.Sku);

        Assert.True(options.ReachesOnEach("Lines", ""));
        Assert.True(options.ReachesOnEach("Lines", "Sku"));
        Assert.False(options.ReachesOnEach("Lines", "Quantity"));
        Assert.False(options.ReachesOnEach("Customer", ""));
        Assert.False(new EquivalenceOptions<Invoice>().Ignore(x => x.Lines).ReachesOnEach("Lines", ""));
    }

    [VerifyTest]
    public void The_options_lambda_runs_once()
    {
        var runs = 0;

        VerifyEquivalent(Sample(), Sample(), options =>
        {
            runs++;
            return options.Ignore(x => x.Id);
        });

        Assert.Equal(1, runs);
    }

    [VerifyTest]
    public void An_option_whose_lambda_is_not_a_member_chain_throws()
    {
        var thrown = Assert.Throws<ArgumentException>(() => VerifyEquivalent(Sample(), Sample(), options => options.Ignore(IdOf)));

        Assert.Equal(
            "The VerifyEquivalent option 'IdOf' does not name a member. Pass a lambda that is a chain of member accesses on its parameter, such as 'x => x.Lines'. (Parameter 'options')",
            thrown.Message);
    }

    [VerifyTest]
    public void Registering_a_pair_again_keeps_the_first_comparer()
    {
        EquivalenceComparers.Register<Tag, Tag>((actual, expected, options, differences) => differences.Equal("", "Name", actual.Name, expected.Name));
        EquivalenceComparers.Register<Tag, Tag>((actual, expected, options, differences) => { });

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => VerifyEquivalent(new Tag("a"), new Tag("b")));

        Assert.Equal("VerifyEquivalent failed: new Tag(\"a\") is not equivalent to new Tag(\"b\")\n  Name: expected \"b\", found \"a\"" + At(line), failure.Message);
    }

    [VerifyTest]
    [Row("x => x.Customer.Id", "Customer.Id")]
    [Row("x => x", "")]
    [Row("(x) => x.Lines", "Lines")]
    [Row("(Invoice x) => (x.Customer)!.Name", "Customer.Name")]
    [Row("static x => x.Customer?.Name", "Customer.Name")]
    [Row("x =>\n    x.Customer // the buyer\n        .Name", "Customer.Name")]
    [Row("@line => @line.@class", "class")]
    [Row("x => x.Name.Trim()", null)]
    [Row("x => x.Lines[0].Sku", null)]
    [Row("x => y.Id", null)]
    [Row("x => x.Total + 1", null)]
    [Row("IdOf", null)]
    [Row("", null)]
    public void The_member_path_is_read_from_the_source_text_of_the_lambda(string lambda, string? path)
    {
        Assert.Equal(path, MemberPath.Of(lambda));
    }

    private static int IdOf(Invoice invoice) => invoice.Id;

    private static Invoice Sample() =>
        new(1, 30m, Issued, new Customer(7, "Ann"), [new Line("a", 1), new Line("b", 2)]);

    private static void CompareInvoices(Invoice actual, Invoice expected, EquivalenceOptions<Invoice>? options, EquivalenceDifferences differences)
    {
        if (differences.Settled("", actual, expected))
        {
            return;
        }

        if (options?.IsIgnored("Id") != true)
        {
            differences.Equal("", "Id", actual.Id, expected.Id);
        }

        if (options is not null && options.TryGetTolerance<decimal>("Total", out var total))
        {
            differences.Near("", "Total", actual.Total, expected.Total, total);
        }
        else
        {
            differences.Equal("", "Total", actual.Total, expected.Total);
        }

        if (options is not null && options.TryGetTolerance<TimeSpan>("IssuedAt", out var issued))
        {
            differences.Near("", "IssuedAt", actual.IssuedAt, expected.IssuedAt, issued);
        }
        else
        {
            differences.Equal("", "IssuedAt", actual.IssuedAt, expected.IssuedAt);
        }

        if (options?.IsIgnored("Customer") != true)
        {
            differences.Equal("Customer", "Id", actual.Customer.Id, expected.Customer.Id);
            if (options?.IsIgnored("Customer.Name") != true)
            {
                differences.Equal("Customer", "Name", actual.Customer.Name, expected.Customer.Name);
            }
        }

        if (options?.IsUnordered("Lines") == true)
        {
            var extra = actual.Lines.ToList();
            foreach (var line in expected.Lines)
            {
                var match = extra.FindIndex(item => differences.Same(item, line));
                if (match < 0)
                {
                    differences.Missing("Lines", line);
                }
                else
                {
                    extra.RemoveAt(match);
                }
            }

            extra.ForEach(item => differences.Extra("Lines", item));
        }
        else
        {
            differences.ItemCount("Lines", actual.Lines.Count, expected.Lines.Count);
            for (var index = 0; index < Math.Min(actual.Lines.Count, expected.Lines.Count); index++)
            {
                var path = EquivalenceDifferences.Item("Lines", index);
                if (options?.IsIgnoredOnEach("Lines", "Sku") != true)
                {
                    differences.Equal(path, "Sku", actual.Lines[index].Sku, expected.Lines[index].Sku);
                }

                if (options?.IsIgnoredOnEach("Lines", "Quantity") != true)
                {
                    differences.Equal(path, "Quantity", actual.Lines[index].Quantity, expected.Lines[index].Quantity);
                }
            }
        }

        differences.Leave();
    }

    private static void CompareRowWithInvoice(InvoiceRow actual, Invoice expected, EquivalenceOptions<Invoice>? options, EquivalenceDifferences differences)
    {
        differences.Equal("", "Id", actual.Id, expected.Id);
        if (options is not null && options.TryGetTolerance<decimal>("Total", out var total))
        {
            differences.Near("", "Total", actual.Total, expected.Total, total);
        }
        else if (options?.IsIgnored("Total") != true)
        {
            differences.Equal("", "Total", actual.Total, expected.Total);
        }
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    private static string At(int line) => $"\n  at EquivalenceComparerSpecs.cs:{line}";

    private sealed record Invoice(int Id, decimal Total, DateTime IssuedAt, Customer Customer, List<Line> Lines);

    private sealed record Customer(int Id, string Name);

    private sealed record Line(string Sku, int Quantity);

    private sealed record InvoiceRow(int Id, decimal Total);

    private sealed record Unregistered(int X);

    private sealed record Tag(string Name);
}
