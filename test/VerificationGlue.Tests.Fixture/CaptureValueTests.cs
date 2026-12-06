using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests for CaptureValueSpecs, which runs them and reads what they logged. They pass, and are explicit so a run
/// with no filter leaves them out. Each logs the changes that DiffValue returned, or the message of what it threw.
/// </summary>
[Explicit]
[Trait("Feature", "CaptureValue")]
public class CaptureValueTests
{
    [VerifyTest]
    public void Diffs_the_changed_paths()
    {
        var parcel = new Parcel { Id = 4, Weight = 30, Discount = 0.1m };
        parcel.Items.Add(new ParcelItem("A-1", 2));
        parcel.Items.Add(new ParcelItem("B-2", 1));
        CaptureValue(parcel);

        parcel.Weight = 27;
        parcel.Discount = 0;
        parcel.Items.RemoveAt(1);
        parcel.Note = "late";
        Write("changed", DiffValue(parcel));
        Write("changed again", DiffValue(parcel));
    }

    [VerifyTest]
    public void Diffs_nothing_when_nothing_changed()
    {
        var parcel = new Parcel { Id = 5, Weight = 12 };
        CaptureValue(parcel);
        Write("unchanged", DiffValue(parcel));
    }

    [VerifyTest]
    public void Capturing_again_replaces_the_capture()
    {
        var parcel = new Parcel { Id = 6, Weight = 12 };
        CaptureValue(parcel);
        parcel.Weight = 14;
        CaptureValue(parcel);
        Write("recaptured", DiffValue(parcel));
    }

    [VerifyTest]
    public void Keeps_each_key_apart()
    {
        var parcel = new Parcel { Id = 7, Weight = 10 };
        CaptureValue(parcel, "before");
        CaptureValue(parcel, 1);
        parcel.Weight = 12;
        CaptureValue(parcel, "after");
        CaptureValue(parcel, 2);
        parcel.Weight = 15;

        Write("key before", DiffValue(parcel, "before"));
        Write("key after", DiffValue(parcel, "after"));
        Write("key 1", DiffValue(parcel, 1));
        Write("key 2", DiffValue(parcel, 2));
        Fails("no key", () => DiffValue(parcel));
        Fails("long key", () => DiffValue(parcel, 1L));
    }

    [VerifyTest]
    public void Throws_when_nothing_was_captured()
    {
        CaptureValue(new Parcel(), "before");
        Fails("missing unkeyed", () => DiffValue(new Parcel()));
        Fails("missing string key", () => DiffValue(new Parcel(), "after"));
        Fails("missing int key", () => DiffValue(new Parcel(), 2));
        Fails("missing int", () => DiffValue(3));
    }

    [VerifyTest]
    public async Task Finds_a_capture_made_in_an_awaited_helper()
    {
        var parcel = new Parcel { Id = 8, Weight = 10 };
        await CaptureLaterAsync(parcel);
        parcel.Weight = 11;
        Write("helper", DiffValue(parcel, "helper"));
    }

    [VerifyTest]
    public async Task Throws_with_no_test_running()
    {
        var parcel = new Parcel { Id = 9 };
        Task outside;
        using (ExecutionContext.SuppressFlow())
        {
            outside = Task.Run(() =>
            {
                Fails("outside capture", () => CaptureValue(parcel, "before"));
                Fails("outside diff", () => DiffValue(parcel));
            });
        }

        await outside;
    }

    private static async Task CaptureLaterAsync(Parcel parcel)
    {
        await Task.Yield();
        CaptureValue(parcel, "helper");
    }

    private static void Write(string label, IReadOnlyList<ValueChange> changes)
    {
        Log.Write($"{label}: {changes.Count} changes");
        foreach (var change in changes)
        {
            Log.Write($"{label}: {change.Path} {change.Captured} -> {change.Current}");
        }
    }

    private static void Fails(string label, Func<object> call)
    {
        try
        {
            call();
            Log.Write($"{label}: no exception");
        }
        catch (InvalidOperationException thrown)
        {
            Log.Write($"{label}: {thrown.Message}");
        }
    }
}

public sealed class Parcel
{
    public int Id { get; set; }

    public decimal Weight { get; set; }

    public decimal Discount { get; set; }

    public string? Note { get; set; }

    public List<ParcelItem> Items { get; } = [];
}

public sealed record ParcelItem(string Sku, int Count);
