using Perfolizer.Mathematics.Common;
using Perfolizer.Mathematics.SignificanceTesting;
using Perfolizer.Mathematics.SignificanceTesting.Base;
using Perfolizer.Mathematics.SignificanceTesting.MannWhitney;
using Perfolizer.Metrology;
using Pragmastat;
using Pragmastat.Estimators;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>
/// Question 3, on fixed samples: when does SimpleEquivalenceTest answer from the shift alone, and how many
/// iterations does its significance test need?
/// </summary>
public class EquivalenceTests
{
    [VerifyTest]
    public void Rules_of_SimpleEquivalenceTest(ITestOutput output)
    {
        using var results = new Results(output, "equivalence");
        var threshold = Threshold.Parse("10%");
        foreach (var n in new[] { 3, 5, 6, 7, 10, 15 })
        {
            // x is about 100 ns and y about 150 ns: a real difference, well inside 10 times the threshold.
            var x = new Sample(Enumerable.Range(0, n).Select(i => 100.0 + i).ToArray());
            var y = new Sample(Enumerable.Range(0, n).Select(i => 150.0 + i).ToArray());
            Write(results, $"n {n}, x 100+i, y 150+i", x, y, threshold);
        }

        var far = new Sample([100.0, 101, 102]);
        var farther = new Sample([2_000.0, 2_001, 2_002]);
        Write(results, "n 3, x 100+i, y 2000+i", far, farther, threshold);
        Write(results, "n 3, x 2000+i, y 100+i", farther, far, threshold);

        var same = new Sample(Enumerable.Range(0, 15).Select(i => 100.0 + (i % 5)).ToArray());
        var alsoSame = new Sample(Enumerable.Range(0, 15).Select(i => 101.0 + (i % 5)).ToArray());
        Write(results, "n 15, x 100+(i%5), y 101+(i%5)", same, alsoSame, threshold);

        threshold.Should().NotBeNull();
    }

    private static void Write(Results results, string name, Sample x, Sample y, Threshold threshold)
    {
        var shift = ShiftEstimator.Instance.Estimate(x, y).NominalValue;
        var effective = Math.Max(threshold.EffectiveShift(x), threshold.EffectiveShift(y));
        var greater = MannWhitneyTest.Instance.GetPValue(x, y, AlternativeHypothesis.Greater, threshold);
        var lesser = MannWhitneyTest.Instance.GetPValue(y, x, AlternativeHypothesis.Greater, threshold);
        var answers = string.Join(", ", new[] { SignificanceLevel.P05, SignificanceLevel.P001, SignificanceLevel.P1E5 }
            .Select(alpha => $"alpha {alpha}: {new SimpleEquivalenceTest(MannWhitneyTest.Instance).Perform(x, y, threshold, alpha)}"));
        results.Line($"{name}: shift {shift:F1}, effective shift of 10% {effective:F2}, shortcut {Math.Abs(shift) > Math.Abs(effective) * 10}, p(x > y + 10%) {(double)greater:F4}, p(y > x + 10%) {(double)lesser:F4}; {answers}");
    }
}
