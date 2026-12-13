using VerificationGlue.Tests;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// A stand-in for the attribute of VerificationGlue.Tests.Benchmarks, with its namespace, its name and its
/// schedule group. It implements <see cref="ITestAttribute"/>, so the generator treats a method with it as a test and gives
/// the test the group below.
/// </summary>
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class BenchmarkTestAttribute<T> : Attribute, ITestAttribute;
