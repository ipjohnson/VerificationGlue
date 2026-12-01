using ShopApi;
using VerificationGlue.Tests;

namespace MigrateFromWebApplicationFactory.After;

public sealed class FixedClock(DateTime now) : IClock
{
    public DateTime Now => now;
}

#region migrate-from-waf-fixed-clock-attribute
/// <summary>Registers a <see cref="FixedClock"/> in the app of each test of the class.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class FixedClockAttribute(int year, int month, int day) : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Test)
        {
            scope.AddOverride<IClock>(new FixedClock(new DateTime(year, month, day)));
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}
#endregion
