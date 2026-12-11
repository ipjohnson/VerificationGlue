using System;
using System.Collections.Concurrent;
using System.ComponentModel;

namespace VerificationGlue.Data;

/// <summary>
/// The plan of each <c>[Generate]</c> parameter, by its key: the documentation ID of the method or constructor that
/// declares it, <c>#</c> and its name, such as <c>M:Shop.Tests.OrderTests.Ships(Shop.Order)#order</c>. The generator
/// adds each parameter's plan from the registration of its assembly, and <see cref="Generate.Parameter{T}"/> reads it.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ParameterPlans
{
    private static readonly ConcurrentDictionary<string, object> s_plans = new(StringComparer.Ordinal);

    /// <summary>Adds the plan of the parameter of <paramref name="key"/>. Generated code calls it.</summary>
    /// <param name="key">The key of the parameter.</param>
    /// <param name="member">The parameter as its plan sees it, with its name and attributes.</param>
    /// <param name="plan">Makes the parameter's value.</param>
    public static void Add<T>(string key, GenerateMember member, GeneratePlan<T> plan)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(plan);
        s_plans[key] = new Entry<T>(member, plan);
    }

    internal static Entry<T>? Find<T>(string key) => s_plans.TryGetValue(key, out var entry) ? entry as Entry<T> : null;

    internal sealed record Entry<T>(GenerateMember Member, GeneratePlan<T> Plan);
}
