namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>CaptureValue</c> and <c>DiffValue</c> from "Track, CaptureValue and DiffValue" in docs/design/failure-record.md,
/// run on the fixture's CaptureValueTests.cs. Each test passes and logs what <c>DiffValue</c> returned or threw. The
/// .NET 8 job of CI runs these specs on a fixture built for net8.0.
/// </summary>
public class CaptureValueSpecs
{
    /// <summary>The fixture's tests of CaptureValue and DiffValue. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Diffs_the_changed_paths",
        "Diffs_nothing_when_nothing_changed",
        "Capturing_again_replaces_the_capture",
        "Keeps_each_key_apart",
        "Throws_when_nothing_was_captured",
        "Finds_a_capture_made_in_an_awaited_helper",
        "Throws_with_no_test_running",
    ];

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--vg-filter", "trait:Feature=CaptureValue"));

    [Fact]
    public void Each_test_passes()
    {
        var results = Run.Value.Results;

        Assert.All(Explicit, name => Assert.Equal("Passed", results[name].Outcome));
    }

    [Fact]
    public void DiffValue_returns_each_changed_path_with_the_captured_and_current_JSON()
    {
        Assert.Equal(
            [
                "changed: 5 changes",
                "changed: Weight 30 -> 27",
                "changed: Discount 0.1 -> 0",
                "changed: Items[1].Sku \"B-2\" -> (none)",
                "changed: Items[1].Count 1 -> (none)",
                "changed: Note null -> \"late\"",
            ],
            Logged("changed: "));
    }

    [Fact]
    public void DiffValue_leaves_the_capture_as_it_was()
    {
        Assert.Equal(Logged("changed: ").Select(line => "changed again: " + line.Substring("changed: ".Length)), Logged("changed again: "));
    }

    [Fact]
    public void DiffValue_returns_an_empty_list_when_nothing_changed()
    {
        Assert.Equal(["unchanged: 0 changes"], Logged("unchanged: "));
        Assert.Equal(["recaptured: 0 changes"], Logged("recaptured: "));
    }

    [Fact]
    public void A_string_key_and_an_int_key_each_keep_their_own_capture()
    {
        Assert.Equal(["key before: 1 changes", "key before: Weight 10 -> 15"], Logged("key before: "));
        Assert.Equal(["key after: 1 changes", "key after: Weight 12 -> 15"], Logged("key after: "));
        Assert.Equal(["key 1: 1 changes", "key 1: Weight 10 -> 15"], Logged("key 1: "));
        Assert.Equal(["key 2: 1 changes", "key 2: Weight 12 -> 15"], Logged("key 2: "));
        Assert.Equal(["no key: DiffValue<Parcel>() found no CaptureValue<Parcel>() in this test."], Logged("no key: "));
        Assert.Equal(["long key: DiffValue<Parcel>(1L) found no CaptureValue<Parcel>(1L) in this test."], Logged("long key: "));
    }

    [Fact]
    public void DiffValue_with_no_capture_throws_with_the_type_and_the_key()
    {
        Assert.Equal(["missing unkeyed: DiffValue<Parcel>() found no CaptureValue<Parcel>() in this test."], Logged("missing unkeyed: "));
        Assert.Equal(["missing string key: DiffValue<Parcel>(\"after\") found no CaptureValue<Parcel>(\"after\") in this test."], Logged("missing string key: "));
        Assert.Equal(["missing int key: DiffValue<Parcel>(2) found no CaptureValue<Parcel>(2) in this test."], Logged("missing int key: "));
        Assert.Equal(["missing int: DiffValue<int>() found no CaptureValue<int>() in this test."], Logged("missing int: "));
    }

    [Fact]
    public void A_capture_made_in_an_awaited_helper_is_found_by_the_test_body()
    {
        Assert.Equal(["helper: 1 changes", "helper: Weight 10 -> 11"], Logged("helper: "));
    }

    [Fact]
    public void Each_call_throws_when_no_test_is_running()
    {
        Assert.Equal(
            ["outside capture: CaptureValue<Parcel>(\"before\") adds to the record of the running test, and no test is running on this flow. Call it from a [VerifyTest] method or code that the test runs."],
            Logged("outside capture: "));
        Assert.Equal(
            ["outside diff: DiffValue<Parcel>() adds to the record of the running test, and no test is running on this flow. Call it from a [VerifyTest] method or code that the test runs."],
            Logged("outside diff: "));
    }

    private static string[] Logged(string prefix) => Run.Value.Log.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
}
