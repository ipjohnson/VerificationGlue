namespace VerificationGlue;

/// <summary>
/// xunit v3 reports a test failure as an assertion failure, and not as an error, when the exception
/// implements an interface with this name in any namespace.
/// </summary>
internal interface IAssertionException
{
}
