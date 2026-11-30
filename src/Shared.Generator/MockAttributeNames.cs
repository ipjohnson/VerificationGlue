namespace VerificationGlue.Shared;

/// <summary>
/// The full names of the attributes that mark a parameter, a property or a field as a generated mock.
/// The test generator and the mock generator both read them.
/// </summary>
internal static class MockAttributeNames
{
    public const string VerificationGlue = "VerificationGlue.Mocks.MockAttribute";

    /// <summary>
    /// DependencyModules.Testing's <c>[Mock]</c>, so a test that moves from DependencyModules' xUnit or
    /// NUnit runner to <c>[VerifyTest]</c> keeps its <c>[Mock]</c> parameters.
    /// </summary>
    public const string DependencyModules = "DependencyModules.Testing.Attributes.MockAttribute";

    /// <summary>
    /// The <c>IMockSupportAttribute</c> that the mock generator writes for DependencyModules' own runners.
    /// A <c>[VerifyTest]</c> supplies its mocks without it, so the test generator does not report it as unapplied.
    /// </summary>
    public const string MockSupport = "VerificationGlue.Mocks.VerificationGlueMockSupportAttribute";

    public static bool IsMockAttribute(string? name) => name == VerificationGlue || name == DependencyModules;
}
