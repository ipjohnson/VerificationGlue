namespace Messages;

/// <summary>
/// Every case in <c>docs/guide/messages.md</c>, <c>docs/guide/verify-equivalent.md</c>,
/// <c>docs/guide/migrate-from-xunit-assert.md</c>, <c>docs/guide/observe-events.md</c>, <c>docs/guide/fluent-checks.md</c>
/// and <c>docs/guide/check.md</c>, by the name its block uses. Each case fails on
/// purpose. <c>test/Docs.Specs/MessagePageSpecs.cs</c> runs them and compares the messages.
/// </summary>
public static class Gallery
{
    public static IReadOnlyList<(string Name, Action Run)> Cases { get; } =
    [
        ("fluent-be-true", FluentMessages.Condition),
        ("fluent-because-args", FluentMessages.BecauseArguments),
        ("throws", ThrowsMessages.Throws),
        ("throws-exactly", ThrowsMessages.ThrowsExactly),
        ("single", ValueMessages.SingleItem),
        ("single-match", ValueMessages.SingleMatch),
        ("is", ValueMessages.IsType),
        ("is-exactly", ValueMessages.IsExactlyType),
        ("not-null-value", ValueMessages.NotNullValue),
        ("equivalent", EquivalentMessages.Members),
        ("equivalent-maps", EquivalentMessages.Maps),
        ("equivalent-items", EquivalentMessages.Items),
        ("equivalent-counts", EquivalentMessages.Counts),
        ("equivalent-dictionary", EquivalentMessages.Dictionary),
        ("equivalent-set", EquivalentMessages.Set),
        ("equivalent-options", EquivalentMessages.Options),
        ("equivalent-ignore-each", EquivalentMessages.IgnoreEach),
        ("equivalent-other-type", EquivalentMessages.OtherType),
        ("equivalent-tolerance", EquivalentMessages.Tolerance),
        ("check-equivalent", EquivalentMessages.CheckInScope),
        ("allocated", AllocationMessages.NoAllocation),
        ("event-not-raised", EventMessages.NotRaised),
        ("event-raised-once", EventMessages.RaisedOnce),
        ("event-raised-once-match", EventMessages.RaisedOnceMatch),
        ("event-raised", EventMessages.Raised),
        ("helper-direct", HelperMessages.Direct),
        ("helper-nested", HelperMessages.Nested),
        ("helper-async", () => HelperMessages.Async().GetAwaiter().GetResult()),
        ("helper-lambda", HelperMessages.Lambda),
        ("xunit-assert-all", XunitAssertMessages.All),
        ("xunit-assert-all-checks", XunitAssertMessages.AllChecks),
        ("xunit-assert-all-scope", XunitAssertMessages.AllScope),
        ("xunit-assert-collection", XunitAssertMessages.Collection),
        ("xunit-assert-fail", XunitAssertMessages.UnknownShipping),
        ("fluent-value", FluentMessages.Value),
        ("fluent-relation", FluentMessages.Relation),
        ("fluent-approximately", FluentMessages.Approximately),
        ("fluent-string", FluentMessages.Text),
        ("fluent-null", FluentMessages.Null),
        ("fluent-type", FluentMessages.OfType),
        ("fluent-equal", FluentMessages.Sequence),
        ("fluent-key", FluentMessages.Key),
        ("fluent-only-contain", FluentMessages.Predicate),
        ("fluent-throw", FluentMessages.Thrown),
        ("fluent-with-message", FluentMessages.Message),
        ("check-fluent-scope", FluentMessages.Scope),
    ];
}
