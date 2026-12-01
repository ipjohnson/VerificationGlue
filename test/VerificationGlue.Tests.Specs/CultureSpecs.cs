namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[Culture]</c> through the fixture: a test with it runs under its culture while a test without it runs
/// at the same time under the process culture.
/// </summary>
public class CultureSpecs
{
    [Fact]
    public void A_test_with_Culture_sees_it_and_a_test_beside_it_does_not()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.CultureTests.*");

        Assert.True(result.ExitCode == 0, result.Output);
        var lines = log.Where(line => line.StartsWith("culture ", StringComparison.Ordinal)).ToArray();
        var met = Environment.ProcessorCount > 1 ? "met=True" : "met=False";
        Assert.Contains($"culture Formats_in_french fr-FR/fr-FR {met}", lines);
        var plain = Assert.Single(lines, line => line.StartsWith("culture Formats_in_the_process_culture ", StringComparison.Ordinal));
        Assert.EndsWith(met, plain, StringComparison.Ordinal);
        Assert.DoesNotContain("fr-FR", plain, StringComparison.Ordinal);
    }
}
