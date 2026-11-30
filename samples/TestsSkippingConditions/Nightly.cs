namespace TestsSkippingConditions;

#region skip-shared-condition
/// <summary>True in the nightly build, which sets <c>NIGHTLY</c> to 1.</summary>
public sealed class Nightly
{
    public static bool Skip => Environment.GetEnvironmentVariable("NIGHTLY") == "1";

    public static string Description => "Skipped in the nightly build.";
}
#endregion
