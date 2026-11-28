namespace VerificationGlue.Shared;

/// <summary>
/// The full names of the attributes that mark a parameter, a property or a field as a mock. The test
/// generator and the mock generator both read them. DependencyModules.Testing's <c>[Mock]</c> means the
/// same as VerificationGlue's, so a test moved from DependencyModules.xUnit keeps its parameters.
/// </summary>
internal static class MockAttributeNames
{
    public const string VerificationGlue = "VerificationGlue.Mocks.MockAttribute";

    public const string DependencyModules = "DependencyModules.Testing.Attributes.MockAttribute";

    public static bool IsMock(string fullName) => fullName is VerificationGlue or DependencyModules;
}
