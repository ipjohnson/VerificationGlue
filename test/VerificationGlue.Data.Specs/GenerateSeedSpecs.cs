using System.Text;

namespace VerificationGlue.Data.Specs;

// The pinned seeds come from a model of FNV-1a written apart from this code. CI runs these specs on Linux, macOS
// and Windows.
public class GenerateSeedSpecs
{
    private const long RunSeed = 81723;
    private const string TestId = "Shop.ShippingTests.Every_order_gets_a_label(Shop.Order,Shop.ShippingService)";

    [VerifyTest]
    [Row("", 0xCBF29CE484222325UL)]
    [Row("a", 0xAF63DC4C8601EC8CUL)]
    [Row("foobar", 0x85944171F73967E8UL)]
    public void Fnv1a_gives_the_published_test_vectors(string text, ulong hash)
    {
        Assert.Equal(hash, GenerateSeed.Fnv1a(Encoding.UTF8.GetBytes(text)));
    }

    [VerifyTest]
    public void The_seed_of_a_test_is_pinned()
    {
        Assert.Equal(1639860168233254366, GenerateSeed.ForTest(RunSeed, TestId));
    }

    [VerifyTest]
    public void The_seed_of_a_test_hashes_its_ID_as_UTF_8()
    {
        Assert.Equal(6704574051801865374, GenerateSeed.ForTest(RunSeed, "Café.Tests.Prix_en_€()"));
    }

    [VerifyTest]
    public void The_seed_of_a_test_changes_with_the_run_seed_and_the_test_ID()
    {
        var seed = GenerateSeed.ForTest(RunSeed, TestId);

        Assert.NotEqual(seed, GenerateSeed.ForTest(RunSeed + 1, TestId));
        Assert.NotEqual(seed, GenerateSeed.ForTest(RunSeed, TestId + " "));
    }

    [VerifyTest]
    public void The_seed_of_a_parameter_is_pinned()
    {
        var testSeed = GenerateSeed.ForTest(RunSeed, TestId);

        Assert.Equal(-6151898090992636614, GenerateSeed.ForParameter(testSeed, "order"));
    }

    [VerifyTest]
    public void The_seed_of_a_value_is_pinned_for_each_index()
    {
        var testSeed = GenerateSeed.ForTest(RunSeed, TestId);

        Assert.Equal(-1261822487016999365, GenerateSeed.ForValue(testSeed, "Shop.Order", 0));
        Assert.Equal(5657206238678268330, GenerateSeed.ForValue(testSeed, "Shop.Order", 1));
    }

    [VerifyTest]
    public void A_parameter_and_a_value_with_the_same_key_get_different_seeds()
    {
        Assert.NotEqual(GenerateSeed.ForParameter(RunSeed, "Order"), GenerateSeed.ForValue(RunSeed, "Order", 0));
    }

    [VerifyTest]
    public void A_negative_index_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GenerateSeed.ForValue(RunSeed, "Shop.Order", -1));
    }
}
