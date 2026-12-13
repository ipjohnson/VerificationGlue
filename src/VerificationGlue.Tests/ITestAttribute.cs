namespace VerificationGlue.Tests;

/// <summary>
/// Marks an attribute class whose attribute makes a method a test, as <see cref="VerifyTestAttribute"/> does. The
/// generator registers a method that has such an attribute when the name written for the attribute ends in
/// <c>Test</c>, such as <c>[SmokeTest]</c> or <c>[SmokeTestAttribute]</c>. It reports VGT0024 for an attribute
/// written with another name.
/// </summary>
public interface ITestAttribute
{
}
