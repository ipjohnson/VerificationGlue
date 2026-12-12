using System.ComponentModel.DataAnnotations;
using VerificationGlue.Data.Specs.Invalid;

namespace VerificationGlue.Data.Specs.Chosen
{
    public sealed class SwarmProbe : IGenerator<GenerateFeatures>
    {
        public GenerateFeatures Generate(GenerateContext context) => context.FeaturesOff;
    }

    public sealed class Reading
    {
        [GenerateWith<SwarmProbe>] public GenerateFeatures Off { get; set; }
        [Range(1, 1000)] public int Grams { get; set; }
        [Range(-50, 50)] public int Offset { get; set; }
        public string? Note { get; set; }
        public List<int> Samples { get; set; } = [];
    }

    public sealed class Buyer
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class Destination
    {
        public string Street { get; set; } = "";
        public string City { get; set; } = "";
    }

    public sealed class BasketLine
    {
        public int Quantity { get; set; }
    }

    public sealed class Basket
    {
        public int Id { get; set; }
        public Buyer Buyer { get; set; } = null!;
        public Destination Destination { get; set; } = null!;
        public Basket? Previous { get; set; }
        public List<BasketLine> Lines { get; set; } = [];
        public decimal Price { get; set; }
    }

    /// <summary>
    /// "Choosing values" in docs/design/generated-data.md, run through the plans that the generator writes for this
    /// project: draws lean to the edges, swarm testing turns features off for a value, a scope's size bounds its
    /// collections, money leans to small amounts, the values of <see cref="Generate.Many{T}"/> share parents with a key,
    /// and <see cref="Generate.From(string)"/> gives one fake for one input.
    /// </summary>
    public class ChoiceSpecs
    {
        [VerifyTest]
        public void A_typical_draw_takes_each_edge_of_its_range_about_one_time_in_sixteen()
        {
            using var scope = Generate.Scope(31);

            var readings = Generate.Many<Reading>(400);

            Assert.All(readings, reading => Assert.InRange(reading.Grams, 1, 1000));
            Assert.InRange(readings.Count(reading => reading.Grams == 1), 8, 50);
            Assert.InRange(readings.Count(reading => reading.Grams == 1000), 8, 50);
            Assert.True(readings.Select(reading => reading.Grams).Distinct().Count() > 200);
        }

        [VerifyTest]
        public void Swarm_testing_turns_off_a_set_of_features_for_one_value_in_four_and_its_members_keep_the_set()
        {
            using var scope = Generate.Scope(32);

            var readings = Generate.Many<Reading>(800);
            var off = readings.Where(reading => reading.Off != GenerateFeatures.None).ToList();

            Assert.InRange(off.Count, 140, 260);
            Assert.All(
                new[] { GenerateFeatures.Nulls, GenerateFeatures.Items, GenerateFeatures.Edges, GenerateFeatures.Negatives, GenerateFeatures.NonAscii },
                feature => Assert.Contains(off, reading => reading.Off.HasFlag(feature)));
            Assert.All(off.Where(reading => reading.Off.HasFlag(GenerateFeatures.Nulls)), reading => Assert.NotNull(reading.Note));
            Assert.All(off.Where(reading => reading.Off.HasFlag(GenerateFeatures.Items)), reading => Assert.Single(reading.Samples));
            Assert.All(off.Where(reading => reading.Off.HasFlag(GenerateFeatures.Negatives)), reading => Assert.InRange(reading.Offset, 0, 50));
            Assert.Contains(readings, reading => reading.Note is null);
            Assert.Contains(readings, reading => reading.Offset < 0);
            Assert.Contains(readings, reading => reading.Samples.Count > 1);
        }

        [VerifyTest]
        public void With_NonAscii_off_a_hostile_string_holds_only_ASCII()
        {
            // A 3 turns features off, and a 15 is the set 16, NonAscii alone. Each pick past the last string takes the last.
            ulong[] choices = [3, 15, 0, 40, 80, 120, 160, 200, ulong.MaxValue];
            var context = GenerateContext.Start(GenerateSource.Replay(choices), TypeOf<Reading>.Root, instance: null, profile: Profiles.Hostile);

            var strings = Enumerable.Range(0, 7).Select(_ => ProfileValues.Hostile(context, 1, 200)!).ToList();

            Assert.Equal(GenerateFeatures.NonAscii, context.FeaturesOff);
            Assert.All(strings, text => Assert.All(text, c => Assert.InRange(c, '\0', '\x7F')));
            Assert.Contains(NaughtyStrings.All, text => text.Any(c => c > '\x7F'));
        }

        [VerifyTest]
        public void Under_boundary_swarm_testing_turns_nothing_off()
        {
            using var scope = Generate.Scope(33, profile: Profiles.Boundary);

            var readings = Generate.Many<Reading>(200);

            Assert.All(readings, reading => Assert.Equal(GenerateFeatures.None, reading.Off));
        }

        [VerifyTest]
        public void A_replay_turns_off_the_features_that_the_value_turned_off()
        {
            using var scope = Generate.Scope(34);
            List<Reading> readings = null!;

            var values = ValiditySpecs.Listen(() => readings = Generate.Many<Reading>(60));

            Assert.Contains(readings, reading => reading.Off != GenerateFeatures.None);
            Assert.All(values.Zip(readings), pair =>
            {
                var replayed = (Reading)pair.First.Replay().Value!;
                Assert.Equal(pair.Second.Off, replayed.Off);
                Assert.Equal(pair.Second.Grams, replayed.Grams);
                Assert.Equal(pair.Second.Note, replayed.Note);
                Assert.Equal(pair.Second.Samples, replayed.Samples);
            });
        }

        [VerifyTest]
        public void The_size_of_a_scope_scales_the_most_items_of_each_collection()
        {
            List<Reading> smallest, half, full;
            using (Generate.Scope(35, size: 0))
            {
                smallest = Generate.Many<Reading>(100);
            }

            using (Generate.Scope(35, size: 50))
            {
                half = Generate.Many<Reading>(100);
            }

            using (var scope = Generate.Scope(35))
            {
                Assert.Equal(GenerateScope.MaxSize, scope.Size);
                full = Generate.Many<Reading>(100);
            }

            Assert.All(smallest, reading => Assert.Single(reading.Samples));
            Assert.All(half, reading => Assert.InRange(reading.Samples.Count, 1, 3));
            Assert.Contains(half, reading => reading.Samples.Count == 3);
            Assert.Contains(full, reading => reading.Samples.Count == 5);
        }

        [VerifyTest]
        public void A_scope_keeps_the_size_of_the_scope_before_it_and_a_size_outside_0_to_100_throws()
        {
            using var outer = Generate.Scope(36, size: 20);
            using var inner = Generate.Scope(37);

            Assert.Equal(20, inner.Size);
            Assert.Throws<ArgumentOutOfRangeException>(() => Generate.Scope(38, size: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Generate.Scope(38, size: 101));
        }

        [VerifyTest]
        public void Money_leans_to_small_amounts_and_stays_in_its_range()
        {
            using var scope = Generate.Scope(39);

            var prices = Generate.Many<Basket>(600).Select(basket => basket.Price).ToList();

            Assert.All(prices, price => Assert.InRange(price, 1m, 1000m));
            Assert.True(prices.Count(price => price <= 101m) > 300, "most prices are at most 101");
            Assert.True(prices.Count(price => price <= 11m) > 120, "a fifth of prices are at most 11");
            Assert.Contains(prices, price => price > 500m);
        }

        [VerifyTest]
        public void The_values_of_Many_share_a_few_parents_with_a_key_and_keep_their_own_items_and_owned_values()
        {
            using var scope = Generate.Scope(40);

            var baskets = Generate.Many<Basket>(10);
            var apart = new[] { Generate.A<Basket>(), Generate.A<Basket>() };

            var buyers = baskets.Select(basket => basket.Buyer).Distinct(ReferenceEqualityComparer.Instance).Count();
            Assert.InRange(buyers, 1, 6);
            Assert.Equal(10, baskets.Select(basket => basket.Destination).Distinct(ReferenceEqualityComparer.Instance).Count());
            var lines = baskets.SelectMany(basket => basket.Lines).ToList();
            Assert.Equal(lines.Count, lines.Distinct(ReferenceEqualityComparer.Instance).Count());
            Assert.All(baskets.Where(basket => basket.Previous is not null), basket => Assert.DoesNotContain(basket.Previous, baskets));
            Assert.NotSame(apart[0].Buyer, apart[1].Buyer);
        }

        [VerifyTest]
        public void A_replay_of_a_value_of_Many_gives_the_parent_it_shared()
        {
            using var scope = Generate.Scope(41);
            List<Basket> baskets = null!;

            var values = ValiditySpecs.Listen(() => baskets = Generate.Many<Basket>(10));

            Assert.All(values.Zip(baskets), pair =>
            {
                var replayed = (Basket)pair.First.Replay().Value!;
                Assert.Equal(pair.Second.Buyer.Id, replayed.Buyer.Id);
                Assert.Equal(pair.Second.Buyer.Name, replayed.Buyer.Name);
                Assert.Equal(pair.Second.Price, replayed.Price);
                Assert.Equal(pair.Second.Destination.Street, replayed.Destination.Street);
            });
        }

        [VerifyTest]
        public void From_gives_the_same_fake_email_for_the_same_input_in_any_scope()
        {
            string first, second;
            using (Generate.Scope(42))
            {
                first = Generate.From("someone@contoso.com");
            }

            using (Generate.Scope(43, profile: Profiles.Hostile))
            {
                second = Generate.From("someone@contoso.com");
            }

            Assert.Equal(first, second);
            Assert.Matches(@"^[a-z0-9._]+@example\.(com|org|net)$", first);
            Assert.NotEqual(first, Generate.From("someone.else@contoso.com"));
        }

        [VerifyTest]
        public void From_keeps_the_form_of_any_other_input()
        {
            var phone = Generate.From("(212) 555-7123");
            var code = Generate.From("AB-12x");

            Assert.Matches(@"^\(\d{3}\) \d{3}-\d{4}$", phone);
            Assert.Equal(phone, Generate.From("(212) 555-7123"));
            Assert.Matches("^[A-Z]{2}-[0-9]{2}[a-z]$", code);
            Assert.Equal("", Generate.From(""));
        }

        [VerifyTest]
        public void From_of_a_type_with_a_key_gives_the_same_value_twice_in_one_scope_and_leaves_the_scope_unchanged()
        {
            using var scope = Generate.Scope(46, profile: Profiles.Boundary, size: 0);
            var first = Generate.From<Entities.Product>("x");
            var second = Generate.From<Entities.Product>("x");
            var after = Generate.A<Entities.Product>();

            Assert.Equal(first.Sku, second.Sku);
            Assert.Equal(first.Name, second.Name);
            Assert.Same(scope, Generate.Current);
            Assert.Equal(Profiles.Boundary, scope.Profile);
            using (Generate.Scope(46, profile: Profiles.Boundary, size: 0))
            {
                var fresh = Generate.A<Entities.Product>();
                Assert.Equal(fresh.Sku, after.Sku);
                Assert.Equal(fresh.Name, after.Name);
            }

            using (Generate.Scope(47))
            {
                var other = Generate.From<Entities.Product>("x");
                Assert.Equal(first.Sku, other.Sku);
                Assert.Equal(first.Name, other.Name);
            }
        }

        [VerifyTest]
        public void From_of_a_type_gives_the_same_value_for_the_same_input_whatever_the_seed()
        {
            Buyer first, second;
            using (Generate.Scope(44))
            {
                first = Generate.From<Buyer>("42");
            }

            using (Generate.Scope(45))
            {
                second = Generate.From<Buyer>("42");
            }

            Assert.Equal(first.Name, second.Name);
            Assert.Equal(first.Id, second.Id);
            Assert.NotEqual(first.Name + first.Id, Generate.From<Buyer>("43").Name + Generate.From<Buyer>("43").Id);
        }
    }
}
