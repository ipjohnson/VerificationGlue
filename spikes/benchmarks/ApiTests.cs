using System.Reflection;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>Prints the public members of the types behind BenchmarkDotNet's statistical test.</summary>
public class ApiTests
{
    [VerifyTest]
    public void Public_statistical_test_api(ITestOutput testOutput)
    {
        using var output = new Results(testOutput, "api");
        var perfolizer = typeof(Perfolizer.Mathematics.SignificanceTesting.MannWhitney.MannWhitneyTest).Assembly;
        var benchmarkDotNet = typeof(BenchmarkDotNet.Running.BenchmarkRunner).Assembly;
        output.Line($"{perfolizer.GetName().Name} {perfolizer.GetName().Version}, public: {perfolizer.GetType("Perfolizer.Mathematics.SignificanceTesting.MannWhitney.MannWhitneyTest")!.IsPublic}");

        var names = new[]
        {
            "Perfolizer.Mathematics.SignificanceTesting.MannWhitney.MannWhitneyTest",
            "Perfolizer.Mathematics.SignificanceTesting.WelchTest",
            "Perfolizer.Mathematics.SignificanceTesting.SimpleEquivalenceTest",
            "Perfolizer.Mathematics.SignificanceTesting.Base.ISignificanceTwoSampleTest",
            "Perfolizer.Mathematics.SignificanceTesting.Base.IEquivalenceTest",
            "Perfolizer.Mathematics.SignificanceTesting.SignificanceTwoSampleResult",
            "Perfolizer.Mathematics.SignificanceTesting.EquivalenceResult",
            "Perfolizer.Mathematics.Common.ComparisonResult",
            "Perfolizer.Mathematics.Thresholds.Threshold",
            "Perfolizer.Mathematics.SignificanceTesting.SignificanceLevel",
            "Perfolizer.Mathematics.Common.SignificanceLevel",
            "Perfolizer.Horology.Sample",
            "Perfolizer.Mathematics.Common.Sample",
        };
        foreach (var type in perfolizer.GetExportedTypes().Concat(benchmarkDotNet.GetExportedTypes()))
        {
            if (names.Contains(type.FullName) || type.Name is "Sample" or "Threshold" or "SignificanceLevel" or "ComparisonResult" or "WelchTest" or "StatisticalTestColumn" or "Statistics" or "GcStats" or "Report" or "PercentileValues" or "ConfidenceInterval" or "BenchmarkReport" or "Summary" or "WelchTResult" or "MannWhitneyResult" or "SignificanceTwoSampleResult" or "AlternativeHypothesis" or "HostEnvironmentInfo" or "Measurement" or "Probability")
            {
                Dump(output, type);
            }
        }

        perfolizer.Should().NotBeNull();
    }

    private static void Dump(Results output, Type type)
    {
        output.Line($"{(type.IsEnum ? "enum" : type.IsInterface ? "interface" : "type")} {type.FullName}");
        if (type.IsEnum)
        {
            output.Line("  " + string.Join(", ", Enum.GetNames(type)));
            return;
        }

        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var constructor in type.GetConstructors())
        {
            output.Line($"  ctor({Parameters(constructor)})");
        }

        foreach (var field in type.GetFields(flags))
        {
            output.Line($"  field {(field.IsStatic ? "static " : "")}{field.FieldType.Name} {field.Name}");
        }

        foreach (var property in type.GetProperties(flags))
        {
            output.Line($"  prop {property.PropertyType.Name} {property.Name}");
        }

        foreach (var method in type.GetMethods(flags).Where(method => !method.IsSpecialName))
        {
            output.Line($"  {(method.IsStatic ? "static " : "")}{method.ReturnType.Name} {method.Name}({Parameters(method)})");
        }
    }

    private static string Parameters(MethodBase method) =>
        string.Join(", ", method.GetParameters().Select(parameter => $"{parameter.ParameterType.Name} {parameter.Name}"));
}
