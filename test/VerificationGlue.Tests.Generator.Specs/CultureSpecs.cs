using System.Globalization;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[Culture]</c> on the assembly, a class and a method, run through the runner: the narrowest wins, a test
/// that runs at the same time keeps its own culture, and the culture is restored after a failure.
/// </summary>
public class CultureSpecs
{
    [VerifyTest]
    public async Task The_narrowest_Culture_wins_and_middleware_sees_it()
    {
        var tests = Registrations.Load("""
            using System.Globalization;
            using VerificationGlue.Tests;

            [assembly: Culture("de-DE")]

            namespace Shop;

            public sealed class RequireCulture : ITestMiddleware
            {
                public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
                {
                    Culture.Expect("fr-FR", "fr-FR", "middleware");
                    await next();
                }
            }

            public static class Culture
            {
                public static void Expect(string name, string uiName, string where)
                {
                    if (CultureInfo.CurrentCulture.Name != name || CultureInfo.CurrentUICulture.Name != uiName)
                    {
                        throw new InvalidOperationException($"{where} ran under {CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}");
                    }
                }
            }

            [Culture("fr-FR")]
            public partial class OrderTests
            {
                [VerifyTest]
                [Use<RequireCulture>]
                public void From_the_class() => Culture.Expect("fr-FR", "fr-FR", "test");

                [VerifyTest]
                [Culture("ja-JP", UICulture = "en-GB")]
                public void From_the_method() => Culture.Expect("ja-JP", "en-GB", "test");

                [VerifyTest]
                [Culture("")]
                public void Invariant() => Culture.Expect("", "", "test");

                [VerifyTest]
                public async Task After_an_await()
                {
                    await Task.Yield();
                    Culture.Expect("fr-FR", "fr-FR", "test");
                }
            }

            public partial class OtherTests
            {
                public OtherTests() => Culture.Expect("de-DE", "de-DE", "constructor");

                [VerifyTest]
                public void From_the_assembly() => Culture.Expect("de-DE", "de-DE", "test");
            }
            """, rewrite: false, new TestGenerator());

        Assert.Equal(5, tests.Count);
        foreach (var (uid, run) in tests)
        {
            var failures = await run();
            Assert.True(failures.Count == 0, uid + ": " + string.Join("\n", failures.Select(failure => failure.Message)));
        }
    }

    [VerifyTest]
    public async Task A_test_that_runs_at_the_same_time_keeps_its_own_culture()
    {
        var tests = Registrations.Load("""
            using System.Globalization;
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class PartnerTests
            {
                public static readonly TaskCompletionSource French = new(TaskCreationOptions.RunContinuationsAsynchronously);
                public static readonly TaskCompletionSource Plain = new(TaskCreationOptions.RunContinuationsAsynchronously);

                [VerifyTest]
                [Culture("fr-FR")]
                public async Task In_french()
                {
                    French.SetResult();
                    await Plain.Task.WaitAsync(TimeSpan.FromSeconds(30));
                    if (CultureInfo.CurrentCulture.Name != "fr-FR")
                    {
                        throw new InvalidOperationException("in_french ran under " + CultureInfo.CurrentCulture.Name);
                    }
                }

                [VerifyTest]
                public async Task In_the_caller_culture()
                {
                    Plain.SetResult();
                    await French.Task.WaitAsync(TimeSpan.FromSeconds(30));
                    throw new InvalidOperationException("culture " + CultureInfo.CurrentCulture.Name + "/" + CultureInfo.CurrentUICulture.Name);
                }
            }
            """, rewrite: false, new TestGenerator());

        var before = (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
        var french = tests["Shop.PartnerTests.In_french()"]();
        var plain = tests["Shop.PartnerTests.In_the_caller_culture()"]();
        await Task.WhenAll(french, plain);

        Assert.Empty(await french);
        Assert.Equal($"culture {before.Item1}/{before.Item2}", Assert.Single(await plain).Message);
        Assert.Equal(before, (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name));
    }

    [VerifyTest]
    public async Task The_culture_is_restored_after_the_test_fails()
    {
        var tests = Registrations.Load("""
            using System.Globalization;
            using VerificationGlue.Tests;

            namespace Shop;

            public sealed class ReportCultureAttribute : Attribute, ITestScopeListener
            {
                public ValueTask OnCreatedAsync(TestScope scope) => ValueTask.CompletedTask;

                public ValueTask OnDisposingAsync(TestScope scope) =>
                    throw new InvalidOperationException("disposing under " + CultureInfo.CurrentCulture.Name + "/" + CultureInfo.CurrentUICulture.Name);
            }

            public partial class OrderTests
            {
                [VerifyTest]
                [Culture("fr-FR", UICulture = "de-DE")]
                [ReportCulture]
                public void Throws() => throw new InvalidOperationException("failed under " + CultureInfo.CurrentCulture.Name);

                [VerifyTest]
                [Culture("fr-FR", UICulture = "de-DE")]
                [ReportCulture]
                public async Task Throws_after_an_await()
                {
                    await Task.Yield();
                    throw new InvalidOperationException("failed under " + CultureInfo.CurrentCulture.Name);
                }
            }
            """, rewrite: false, new TestGenerator());

        var before = $"disposing under {CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}";
        foreach (var uid in new[] { "Shop.OrderTests.Throws()", "Shop.OrderTests.Throws_after_an_await()" })
        {
            var failures = await tests[uid]();

            Assert.Equal(["failed under fr-FR", before], failures.Select(failure => failure.Message));
        }
    }

    [VerifyTest]
    public async Task A_culture_name_that_does_not_parse_fails_only_its_test()
    {
        var tests = Registrations.Load("""
            using VerificationGlue.Tests;

            namespace Shop;

            public partial class OrderTests
            {
                [VerifyTest]
                [Culture("not a culture!")]
                public void Bad_name() { }

                [VerifyTest]
                public void Plain() { }
            }
            """, rewrite: false, new TestGenerator());

        Assert.IsType<CultureNotFoundException>(Assert.Single(await tests["Shop.OrderTests.Bad_name()"]()));
        Assert.Empty(await tests["Shop.OrderTests.Plain()"]());
    }
}
