using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a helper method that throws when its check fails, such as a shared <c>AssertRoundTrips</c>. A call to it
/// counts as a check for the VGT0021 build warning, and a test that calls it, directly or through the methods of its
/// project, gets no <c>Ran no check.</c> mark when it passes with no check that the runner counts.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class CountsAsCheckAttribute : Attribute
{
}
