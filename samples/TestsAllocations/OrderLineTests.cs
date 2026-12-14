using System.Buffers;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsAllocations;

// The byte counts are those of a 64-bit process.
public partial class OrderLineTests
{
    private readonly PriceList _prices = new();

    #region allocations-exact
    [AllocationTest(0)]
    public void Reads_the_quantity_without_allocating() => OrderLine.Quantity("SKU-1 x4");

    [AllocationTest(40)]
    public void Allocates_only_the_label() => OrderLine.Label("SKU-1", 4);
    #endregion

    #region allocations-check-in-the-body
    [AllocationTest(0)]
    public void Checks_the_quantity_without_allocating() => OrderLine.Quantity("SKU-1 x4").Should().Be(4);
    #endregion

    #region allocations-rows
    [AllocationTest(0)]
    [Row("SKU-1 x4", 4)]
    [Row("SKU-22 x120", 120)]
    public void Reads_the_quantity_of_each_line(string line, int expected) => OrderLine.Quantity(line).Should().Be(expected);
    #endregion

    #region allocations-async-exact
    [AllocationTest(0)]
    public async Task Reads_a_cached_price_without_allocating() => (await _prices.PriceAsync("SKU-1")).Should().Be(9.50m);
    #endregion

    #region allocations-async-ceiling
    [AllocationTest(1024, Mode = AllocationMode.AtMost)]
    public async Task Loads_a_price_within_a_ceiling() => (await _prices.PriceAsync("SKU-9")).Should().Be(12.00m);
    #endregion
}

public partial class OptInTests
{
    private static readonly string[] Skus = ["SKU-1", "SKU-2", "SKU-3", "SKU-4"];

    private readonly LabelCache _labels = new();
    private readonly QuantityBatch _batch = new();
    private int _calls;

    #region allocations-warm-up
    [AllocationTest(0, WarmUp = 4)]
    public void Reuses_the_label_of_each_sku() => _labels.For(Skus[_calls++ % Skus.Length]);
    #endregion

    #region allocations-operations
    [AllocationTest(4, Operations = QuantityBatch.BlockSize)]
    public void Starts_a_new_block_once_in_1000_adds() => _batch.Add(4);
    #endregion

    #region allocations-until-stable
    [AllocationTest(104, UntilStable = true)]
    public async Task Rents_a_buffer_across_an_await()
    {
        var buffer = ArrayPool<char>.Shared.Rent(4096);
        await Task.Yield();
        ArrayPool<char>.Shared.Return(buffer);
    }
    #endregion
}
