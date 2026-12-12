using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using VerificationGlue.Data.Specs.Invalid;

namespace VerificationGlue.Data.Specs.Pairs
{
    public sealed class Guest
    {
        [Range(18, 90)] public int Age { get; set; }
    }

    public sealed class Stop
    {
        [Range(0.5, 2.5)] public decimal Weight { get; set; }
    }

    public sealed class Booking
    {
        [Range(1, 9)] public int Seats { get; set; }
        [StringLength(12)] public string? Note { get; set; }
        public Guest? Guest { get; set; }
        [Length(0, 4)] public List<Stop> Stops { get; set; } = [];
        public bool Paid { get; set; }
    }

    public sealed class Dial
    {
        [Range(1, 5)] public int Level { get; set; }
        public bool On { get; set; }
    }

    public sealed class Label
    {
        [Range(1, 3)] public int Size { get; set; }
        public string Caption { get; set; } = "";
    }

    public sealed class Switch
    {
        public bool On { get; set; }
    }

    public sealed class Account
    {
        [Key] public int Id { get; set; }
        [Range(1, 3)] public int Tier { get; set; }
    }

    /// <summary>
    /// "Pairs of classes" in "Choosing values" of docs/design/generated-data.md: <see cref="Generate.Pairwise{T}"/>
    /// gives a small fixed set of values that has each pair of value classes of two members in some case, by the greedy
    /// method of PICT, and each case has a stable key.
    /// </summary>
    public class PairwiseSpecs
    {
        private static readonly Dictionary<string, ValueClass[]> BookingClasses = new()
        {
            ["Seats"] = [ValueClass.Typical, ValueClass.Minimum, ValueClass.Maximum],
            ["Note"] = [ValueClass.Typical, ValueClass.Minimum, ValueClass.Maximum, ValueClass.Null],
            ["Guest"] = [ValueClass.Typical, ValueClass.Null],
            ["Guest.Age"] = [ValueClass.Typical, ValueClass.Minimum, ValueClass.Maximum],
            ["Stops"] = [ValueClass.Typical, ValueClass.Empty, ValueClass.Maximum],
            ["Stops[0].Weight"] = [ValueClass.Typical, ValueClass.Minimum, ValueClass.Maximum],
        };

        private static readonly string[] BookingKeys =
        [
            "Typical",
            "Note:Minimum Guest.Age:Minimum Stops:Maximum Stops[0].Weight:Minimum",
            "Note:Maximum Guest.Age:Maximum Stops[0].Weight:Maximum",
            "Note:Null Guest:Null Stops:Empty",
            "Seats:Minimum Guest.Age:Minimum Stops:Maximum Stops[0].Weight:Maximum",
            "Seats:Maximum Guest.Age:Maximum Stops[0].Weight:Minimum",
            "Seats:Minimum Note:Minimum Stops:Empty",
            "Seats:Maximum Note:Minimum Guest:Null Stops:Maximum",
            "Seats:Minimum Note:Minimum Guest.Age:Maximum",
            "Seats:Maximum Note:Minimum Stops:Maximum Stops[0].Weight:Maximum",
            "Seats:Minimum Note:Maximum Stops:Maximum Stops[0].Weight:Minimum",
            "Seats:Maximum Note:Maximum Guest.Age:Minimum Stops:Empty",
            "Seats:Minimum Note:Maximum Guest.Age:Minimum",
            "Seats:Minimum Guest:Null Stops[0].Weight:Minimum",
            "Seats:Minimum Note:Null Stops[0].Weight:Maximum",
            "Seats:Maximum Note:Null Guest.Age:Minimum Stops:Maximum",
            "Guest.Age:Maximum Stops:Empty",
            "Note:Maximum Guest:Null Stops[0].Weight:Maximum",
            "Note:Null Guest.Age:Maximum Stops:Maximum Stops[0].Weight:Minimum",
        ];

        [VerifyTest]
        public void Each_member_has_the_classes_that_boundary_draws_for_it_and_typical()
        {
            var cases = Generate.Pairwise<Booking>();

            var found = cases.SelectMany(each => each.Classes).GroupBy(each => each.Key)
                .ToDictionary(group => group.Key, group => group.Select(each => each.Value).Distinct().Order().ToArray());

            Assert.Equal(BookingClasses.Keys, found.Keys);
            Assert.All(BookingClasses, member => Assert.Equal(member.Value, found[member.Key]));
        }

        [VerifyTest]
        public void Every_pair_of_classes_of_two_members_is_in_some_case()
        {
            var cases = Generate.Pairwise<Booking>();
            var members = BookingClasses.Keys.ToList();
            var pairs = 0;

            for (var i = 0; i < members.Count; i++)
            {
                for (var j = i + 1; j < members.Count; j++)
                {
                    foreach (var a in BookingClasses[members[i]])
                    {
                        foreach (var b in BookingClasses[members[j]])
                        {
                            if ((Above(members[i], members[j]) && Removes(a)) || (Above(members[j], members[i]) && Removes(b)))
                            {
                                continue;
                            }

                            pairs++;
                            Assert.True(
                                cases.Any(each => each.Classes.GetValueOrDefault(members[i], (ValueClass)(-1)) == a && each.Classes.GetValueOrDefault(members[j], (ValueClass)(-1)) == b),
                                $"No case has {members[i]}:{a} with {members[j]}:{b}.");
                        }
                    }
                }
            }

            Assert.Equal(128, pairs);
        }

        [VerifyTest]
        public void A_member_below_a_null_or_empty_value_has_no_class_and_every_other_member_has_one()
        {
            foreach (var each in Generate.Pairwise<Booking>())
            {
                foreach (var member in BookingClasses.Keys)
                {
                    var removed = each.Classes.Any(other => Above(other.Key, member) && Removes(other.Value));
                    Assert.Equal(!removed, each.Classes.ContainsKey(member));
                }
            }
        }

        [VerifyTest]
        public void The_set_is_far_smaller_than_every_combination_of_classes()
        {
            var cases = Generate.Pairwise<Booking>();
            var every = BookingClasses.Values.Aggregate(1, (product, classes) => product * classes.Length);

            Assert.Equal(648, every);
            Assert.Equal(BookingKeys.Length, cases.Count);
            Assert.InRange(cases.Count, 12, 20);
        }

        [VerifyTest]
        public void Each_case_s_value_has_the_class_of_each_member()
        {
            for (var seed = 300; seed < 310; seed++)
            {
                using var scope = Generate.Scope(seed);
                foreach (var each in Generate.Pairwise<Booking>())
                {
                    var value = each.Value;
                    var classes = each.Classes;
                    Assert.Equal(classes["Seats"], ClassOf(value.Seats, 1, 9));
                    Assert.Equal(classes["Note"], value.Note is null ? ValueClass.Null : ClassOf(value.Note.Length, 1, 12));
                    Assert.Equal(classes["Guest"], value.Guest is null ? ValueClass.Null : ValueClass.Typical);
                    if (value.Guest is { } guest)
                    {
                        Assert.Equal(classes["Guest.Age"], ClassOf(guest.Age, 18, 90));
                    }

                    Assert.Equal(classes["Stops"], value.Stops.Count switch { 0 => ValueClass.Empty, 4 => ValueClass.Maximum, _ => ValueClass.Typical });
                    if (value.Stops.Count > 0)
                    {
                        Assert.Equal(classes["Stops[0].Weight"], value.Stops[0].Weight switch { 0.5m => ValueClass.Minimum, 2.5m => ValueClass.Maximum, _ => ValueClass.Typical });
                    }

                    Assert.Empty(ValiditySpecs.Errors(value));
                }
            }
        }

        [VerifyTest]
        public void The_keys_are_the_classes_that_are_not_typical_and_the_same_in_every_run()
        {
            var keys = Generate.Pairwise<Booking>().Select(each => each.Key).ToList();

            Assert.Equal(BookingKeys, keys);
            Assert.Equal(keys.Count, keys.Distinct().Count());
            Assert.All(Generate.Pairwise<Booking>(), each =>
            {
                var named = string.Join(" ", each.Classes.Where(member => member.Value != ValueClass.Typical).Select(member => $"{member.Key}:{member.Value}"));
                Assert.Equal(named.Length == 0 ? "Typical" : named, each.Key);
                Assert.Equal(each.Key, each.ToString());
            });
            foreach (var profile in Profiles.All)
            {
                using var scope = Generate.Scope(311, profile: profile, culture: "eo");
                Assert.Equal(keys, Generate.Pairwise<Booking>().Select(each => each.Key));
            }
        }

        [VerifyTest]
        public void A_typical_text_with_no_maximum_is_not_empty_and_its_empty_class_is_empty()
        {
            for (var seed = 320; seed < 330; seed++)
            {
                using var scope = Generate.Scope(seed);
                var cases = Generate.Pairwise<Label>();

                Assert.Equal([ValueClass.Typical, ValueClass.Empty], cases.Select(each => each.Classes["Caption"]).Distinct().Order());
                Assert.All(cases, each =>
                {
                    var length = each.Value.Caption.Length;
                    if (each.Classes["Caption"] == ValueClass.Empty)
                    {
                        Assert.Equal(0, length);
                    }
                    else
                    {
                        Assert.InRange(length, 1, 40);
                    }
                });
            }
        }

        [VerifyTest]
        public void A_member_with_one_class_is_left_out_and_one_member_gets_a_case_for_each_class()
        {
            using var scope = Generate.Scope(312);

            var cases = Generate.Pairwise<Dial>();

            Assert.Equal(["Typical", "Level:Minimum", "Level:Maximum"], cases.Select(each => each.Key));
            Assert.InRange(cases[0].Value.Level, 2, 4);
            Assert.Equal(1, cases[1].Value.Level);
            Assert.Equal(5, cases[2].Value.Level);
        }

        [VerifyTest]
        public void A_type_with_no_member_of_two_classes_throws_and_says_why()
        {
            var none = Assert.Throws<InvalidOperationException>(() => Generate.Pairwise<Switch>());

            Assert.StartsWith($"Generate.Pairwise<{typeof(Switch).FullName}>() at PairwiseSpecs.cs:", none.Message, StringComparison.Ordinal);
            Assert.Contains("found no member of", none.Message, StringComparison.Ordinal);
        }

        [VerifyTest]
        public void Listing_the_cases_makes_no_value_and_the_scope_keeps_nothing_of_it()
        {
            string Made(bool listed)
            {
                using var scope = Generate.Scope(313);
                if (listed)
                {
                    Assert.Empty(ValiditySpecs.Listen(() => Generate.Pairwise<Account>()));
                }

                return JsonSerializer.Serialize(Generate.Many<Account>(3));
            }

            Assert.Equal(Made(listed: false), Made(listed: true));
        }

        [VerifyTest]
        public void A_case_makes_its_value_once_in_a_scope_and_again_from_the_seed_of_a_new_scope()
        {
            var each = Generate.Pairwise<Booking>()[1];
            string Made(long seed, bool other)
            {
                using var scope = Generate.Scope(seed);
                if (other)
                {
                    Generate.A<Booking>();
                    _ = Generate.Pairwise<Booking>()[0].Value;
                }

                var first = each.Value;
                Assert.Same(first, each.Value);
                return JsonSerializer.Serialize(first);
            }

            var made = Made(314, other: false);

            Assert.Equal(made, Made(314, other: true));
            Assert.NotEqual(made, Made(315, other: false));
        }

        [VerifyTest]
        public void The_listener_receives_each_case_and_its_replay_gives_the_same_value_with_no_override()
        {
            using var scope = Generate.Scope(316);
            var each = Generate.Pairwise<Booking>()[2];

            Booking made = null!;
            var value = Assert.Single(ValiditySpecs.Listen(() => made = each.Value));
            var replayed = value.Replay();

            Assert.Equal($"Generate.Pairwise<{typeof(Booking).FullName}>()", value.Call);
            Assert.EndsWith("PairwiseSpecs.cs", value.File);
            Assert.Equal(JsonSerializer.Serialize(made), JsonSerializer.Serialize(replayed.Value));
            Assert.Empty(replayed.Overridden);
            Assert.Null(replayed.Broken);
        }

        [VerifyTest]
        public void A_key_at_the_same_edge_in_two_cases_of_one_scope_draws_again_as_typical()
        {
            using var scope = Generate.Scope(317);
            var cases = Generate.Pairwise<Account>();

            var ids = cases.Select(each => each.Value.Id).ToList();

            Assert.Equal(3, cases.Count(each => each.Classes["Id"] == ValueClass.Minimum));
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(cases, each => Assert.Equal(each.Classes["Tier"], ClassOf(each.Value.Tier, 1, 3)));
        }

        [VerifyTest]
        public void The_cover_gives_four_members_of_three_classes_every_pair_in_a_few_more_rows_than_the_least()
        {
            ValueClass[] three = [ValueClass.Typical, ValueClass.Minimum, ValueClass.Maximum];

            var rows = PairwiseCover.Rows([("A", three), ("B", three), ("C", three), ("D", three)]);

            var given = rows.SelectMany(row => row.SelectMany(a => row.Where(b => string.CompareOrdinal(a.Key, b.Key) < 0).Select(b => (a, b)))).Distinct().Count();
            Assert.Equal(6 * 9, given);
            Assert.InRange(rows.Count, 9, 12);
            Assert.Equal(rows.Count, rows.Select(row => string.Join(" ", row.Select(each => each.Value))).Distinct().Count());
        }

        private static bool Above(string path, string below) => PairwiseCover.IsAbove(path, below);

        private static bool Removes(ValueClass value) => value is ValueClass.Null or ValueClass.Empty;

        private static ValueClass ClassOf(long value, long min, long max) =>
            value == min ? ValueClass.Minimum : value == max ? ValueClass.Maximum : value > min && value < max ? ValueClass.Typical : (ValueClass)(-1);
    }
}
