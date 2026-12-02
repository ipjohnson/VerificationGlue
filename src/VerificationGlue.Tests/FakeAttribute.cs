using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test parameter whose class is a hand-written fake of <typeparamref name="TService"/>, such as
/// <c>[Fake&lt;TimeProvider&gt;] FakeTimeProvider time</c>. The runner creates the parameter's class with its
/// parameterless constructor and registers the instance as an override for <typeparamref name="TService"/>
/// before it builds the test's container, so the test and the services it resolves share one instance.
/// A <c>[FromKeyedServices]</c> on the parameter registers it under that key. Parameters with the same
/// service type and key share one instance. The runner disposes the instance after the container.
/// A shared container takes it only when its bootstrap implements <see cref="ISupportsChildOverrides"/> (VGT0008).
/// </summary>
/// <typeparam name="TService">The service type the fake stands for.</typeparam>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FakeAttribute<TService> : Attribute
    where TService : class
{
    /// <summary>The service type the fake stands for.</summary>
    public Type ServiceType => typeof(TService);
}
