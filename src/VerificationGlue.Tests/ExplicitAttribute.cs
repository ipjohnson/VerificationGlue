using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Keeps the test, or every test of the class, out of a run that has no filter. The test runs when a
/// filter names it: <c>--filter-uid</c> with its ID, which an IDE sends when it runs the test, a
/// <c>--vg-filter</c> term such as <c>name:Fixture.Tests.Seeds_the_database</c> or <c>trait:Category=Manual</c>
/// without <c>*</c>, or a <c>--filter</c> condition with <c>=</c>. A wildcard, a <c>~</c> condition or a
/// negated term does not name it, so a filter that selects its whole class leaves it out. Discovery with
/// no filter lists the test, so an IDE shows it.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class ExplicitAttribute : Attribute
{
}
