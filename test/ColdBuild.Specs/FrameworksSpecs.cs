namespace ColdBuild.Specs;

public class FrameworksSpecs
{
    [VerifyTest]
    public void Each_build_is_compared_with_the_plain_library_median_of_its_own_body_shape()
    {
        var runs = new List<FrameworksRun>();
        foreach (var framework in Enum.GetValues<Framework>())
        {
            var seconds = framework == Framework.Plain ? 2.0 : 3.0 + (int)framework;
            runs.Add(new(BodyShape.Empty, framework, 0, [seconds, seconds]));
            runs.Add(new(BodyShape.Empty, framework, 1, [seconds, 100]));
            runs.Add(new(BodyShape.Empty, framework, 2, [seconds, seconds]));
            runs.Add(new(BodyShape.Checks, framework, 0, [seconds * 5]));
        }

        var report = new FrameworksReport(2, 100, 10, 10, runs, new Dictionary<string, string> { ["xunit.v3"] = "4.0.3", ["NUnit"] = "4.6.1" }, "Machine: test.");

        var empty = report.Results.Single(result => result.Shape == BodyShape.Empty && result.Framework == Framework.VerificationGlue);
        Assert.Equal(14, empty.MedianSeconds);
        Assert.Equal(10, empty.SecondsOverPlain);
        Assert.Equal(3.5, empty.RatioToPlain, 6);
        var checks = report.Results.Single(result => result.Shape == BodyShape.Checks && result.Framework == Framework.VerificationGlue);
        Assert.Equal(35, checks.MedianSeconds);
        Assert.Equal(25, checks.SecondsOverPlain);
        Assert.Equal(3.5, checks.RatioToPlain, 6);

        var markdown = report.ToMarkdown();
        Assert.Contains("### Empty bodies\n\n| Build | Median seconds | Seconds over plain | Ratio to plain |", markdown, StringComparison.Ordinal);
        Assert.Contains("### Checks bodies, 10 checks per test\n", markdown, StringComparison.Ordinal);
        Assert.Contains("| Plain library | 4.0 | 0.0 | 1.00 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| VerificationGlue, generators off | 16.0 | 12.0 | 4.00 |", markdown, StringComparison.Ordinal);
        Assert.Contains("run 3 times per build", markdown, StringComparison.Ordinal);
        Assert.Contains("Machine: test.\n\nPackages: NUnit 4.6.1, xunit.v3 4.0.3.\n", markdown, StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row(Framework.Plain, "if (order.Id != 4) throw new InvalidOperationException();")]
    [Row(Framework.XunitV3, "Assert.Equal(4, order.Id);")]
    [Row(Framework.NUnit, "Assert.That(order.Id, Is.EqualTo(4));")]
    [Row(Framework.MSTest, "Assert.AreEqual(4, order.Id);")]
    [Row(Framework.VerificationGlue, "order.Id.Should().Be(4);")]
    [Row(Framework.VerificationGlueGeneratorsOff, "order.Id.Should().Be(4);")]
    public void Checks_bodies_check_the_same_conditions_in_each_framework_style(Framework framework, string idCheck)
    {
        var files = new FrameworkSources(framework, BodyShape.Checks, "Bench", 12, 10).Files().ToDictionary(file => file.Path, file => file.Text);

        Assert.Equal(["Order.cs", "OrderTests0.cs", "OrderTests1.cs"], files.Keys);
        var test3 = TestMethod(files["OrderTests0.cs"], 3);
        Assert.Contains(idCheck, test3, StringComparison.Ordinal);
        Assert.Equal(12, test3.Split('\n').Count(line => line.StartsWith("        ", StringComparison.Ordinal)));
    }

    [VerifyTest]
    [Row(Framework.Plain, "")]
    [Row(Framework.XunitV3, "[Fact]")]
    [Row(Framework.NUnit, "[Test]")]
    [Row(Framework.MSTest, "[TestMethod]")]
    [Row(Framework.VerificationGlue, "[VerifyTest]")]
    [Row(Framework.VerificationGlueGeneratorsOff, "[VerifyTest]")]
    public void Empty_bodies_hold_only_the_method_and_its_attribute(Framework framework, string attribute)
    {
        var files = new FrameworkSources(framework, BodyShape.Empty, "Bench", 12, 10).Files().ToDictionary(file => file.Path, file => file.Text);

        Assert.Equal(["OrderTests0.cs", "OrderTests1.cs"], files.Keys);
        var expected = attribute.Length == 0
            ? "    public void Test11()\n    {\n    }"
            : $"    {attribute}\n    public void Test11()\n    {{\n    }}";
        Assert.Contains(expected, files["OrderTests1.cs"], StringComparison.Ordinal);
        Assert.Equal(framework == Framework.MSTest, files["OrderTests1.cs"].Contains("[TestClass]", StringComparison.Ordinal));
    }

    /// <summary>The text of test method <paramref name="test"/>, from its signature to its closing brace.</summary>
    private static string TestMethod(string file, int test)
    {
        var start = file.IndexOf($"public void Test{test}()", StringComparison.Ordinal);
        var end = file.IndexOf("\n    }", start, StringComparison.Ordinal);
        return file[start..end];
    }
}
