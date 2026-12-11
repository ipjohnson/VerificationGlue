using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Item 5 of "Facts from the user's code" in docs/design/generated-data.md: the automaton that the generator builds
/// from a regular expression at build time, and the strings that <c>RegexAutomaton</c> draws from it. Each drawn string
/// is checked with System.Text.RegularExpressions.
/// </summary>
public class RegexSpecs
{
    private const int Draws = 300;

    [VerifyTest]
    [Row(@"^[A-Z]{3}$", 0)]
    [Row(@"^[A-Z]{2}-\d{4}$", 0)]
    [Row(@"^\d{5}(-\d{4})?$", 0)]
    [Row(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$", 0)]
    [Row(@"^(Mr|Mrs|Ms|Dr)\.? [A-Z][a-z]+$", 0)]
    [Row(@"^[^\s@]+@[^\s@]+$", 0)]
    [Row(@"^[\w-[_\d]]+$", 0)]
    [Row(@"^[^aeiou]+$", 1)]
    [Row(@"(?i)^[^b-y]{2,4}$", 0)]
    [Row(@"^\p{Lu}\p{Ll}+ \P{L}$", 0)]
    [Row(@"^(?<year>\d{4})-(?<month>0[1-9]|1[0-2])-(?'day'0[1-9]|[12]\d|3[01])$", 0)]
    [Row(@"^#[0-9a-fA-F]{6}$", 0)]
    [Row(@"^\+?[1-9]\d{1,14}$", 0)]
    [Row("^ [A-Z]{2}  # the country\n \\d{2,3} $", 32)]
    [Row(@"(?x) ^ [a-z] + \  [0-9] $", 0)]
    [Row(@"^.{3,8}$", 0)]
    [Row(@"^a*$", 0)]
    [Row(@"\d", 0)]
    [Row(@"[a-z]+?x", 0)]
    [Row(@"^(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)$", 0)]
    [Row(@"^[\x41-\x5A]a\t?\0$", 0)]
    [Row(@"^(ab)*c+$", 0)]
    [Row(@"^\$\d+\.\d{2}$", 0)]
    [Row(@"^[]a-]+$", 0)]
    [Row(@"^\d{3}(?#area)-\d{4}\z", 0)]
    [Row(@"\A\w+\Z", 0)]
    [Row(@"^a{0}b{2,}c{,3}\{$", 0)]
    [Row(@"^(?i:[^a])(?-i)[^a]$", 0)]
    [Row(@"^(a|)(|b)+$", 0)]
    [Row(@"^\S\D\W\s$", 2)]
    [Row(@"^Ab.c$", 17)]
    public void Each_drawn_string_matches_its_pattern(string pattern, int options)
    {
        var automaton = Automaton(new RegexPattern(pattern, options, FirstMatch: false));
        var regex = new Regex(pattern, (RegexOptions)options);
        for (var seed = 0; seed < Draws; seed++)
        {
            var text = automaton.Draw(new GenerateSource(seed));
            Assert.True(regex.IsMatch(text), $"seed {seed}: '{text}' does not match {pattern}");
        }
    }

    [VerifyTest]
    [Row("Mr|Mrs|Ms")]
    [Row(@"\d+?")]
    [Row(@"^a|ab$")]
    [Row(@"[A-Z]{2}(-\d)?")]
    public void A_RegularExpression_attribute_gets_strings_whose_first_match_spans_them(string pattern)
    {
        var automaton = Automaton(new RegexPattern(pattern, 0, FirstMatch: true));
        var attribute = new RegularExpressionAttribute(pattern);
        for (var seed = 0; seed < Draws; seed++)
        {
            var text = automaton.Draw(new GenerateSource(seed));
            Assert.True(attribute.IsValid(text), $"seed {seed}: [RegularExpression(\"{pattern}\")] rejects '{text}'");
        }
    }

    [VerifyTest]
    public void Without_the_first_match_check_a_longer_alternative_breaks_the_attribute()
    {
        var automaton = Automaton(new RegexPattern("Mr|Mrs", 0, FirstMatch: false));
        var attribute = new RegularExpressionAttribute("Mr|Mrs");

        var drawn = Enumerable.Range(0, 50).Select(seed => automaton.Draw(new GenerateSource(seed))).ToList();

        Assert.Contains("Mrs", drawn);
        Assert.False(attribute.IsValid("Mrs"));
    }

    [VerifyTest]
    [Row(@"^[A-Z]{2}-\d{4}$", "AA-0000")]
    [Row(@"^[a-z]+@[a-z]+\.com$", "a@a.com")]
    [Row(@"^(ab)*c+$", "c")]
    [Row(@"^\d{5}(-\d{4})?$", "00000")]
    [Row(@"^.{3,8}$", "000")]
    [Row(@"^[^aeiou]+$", "0")]
    [Row(@"^(Mr|Mrs|Ms|Dr)\.? [A-Z][a-z]+$", "Mr Aa")]
    [Row(@"^a*$", "")]
    public void A_replay_with_no_choices_gives_the_shortest_match_with_the_first_character_of_each_set(string pattern, string shortest)
    {
        var automaton = Automaton(new RegexPattern(pattern, 0, FirstMatch: false));

        Assert.Equal(shortest, automaton.Draw(GenerateSource.Replay([])));
        Assert.Equal(shortest.Length, automaton.MinLength);
    }

    [VerifyTest]
    [Row(@"^[a-z]+@[a-z]+\.com$")]
    [Row(@"^(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)$")]
    [Row(@"^.{3,8}$")]
    public void A_recorded_draw_replays_and_lowering_its_choices_never_lengthens_it(string pattern)
    {
        var automaton = Automaton(new RegexPattern(pattern, 0, FirstMatch: false));
        var regex = new Regex(pattern);
        for (var seed = 0; seed < Draws; seed++)
        {
            var source = new GenerateSource(seed);
            var text = automaton.Draw(source);

            Assert.Equal(text, automaton.Draw(GenerateSource.Replay(source.Choices)));
            for (var index = 0; index < source.Choices.Count; index++)
            {
                var lowered = source.Choices.Select((choice, at) => at == index ? choice / 2 : choice).ToList();
                var smaller = automaton.Draw(GenerateSource.Replay(lowered));
                Assert.True(regex.IsMatch(smaller), $"seed {seed}, choice {index}: '{smaller}' does not match {pattern}");
            }

            var zeros = automaton.Draw(GenerateSource.Replay(source.Choices.Select(_ => 0UL).ToList()));
            Assert.True(zeros.Length <= text.Length, $"seed {seed}: '{zeros}' is longer than '{text}'");
        }
    }

    [VerifyTest]
    [Row(@"^[a-z]+$", 5, 7, 5, 7)]
    [Row(@"^[A-Z]{2}\d*$", 4, 4, 4, 4)]
    [Row(@"^(ab)+$", 3, 5, 4, 4)]
    [Row(@"^\d{3}$", 5, 9, 3, 3)]
    [Row(@"^x+$", 0, int.MaxValue, 1, 33)]
    [Row(@"^x{40,}$", 0, int.MaxValue, 40, 72)]
    public void A_length_rule_bounds_the_draw_and_a_length_no_path_has_leaves_the_shortest(string pattern, int min, int max, int shortest, int longest)
    {
        var automaton = Automaton(new RegexPattern(pattern, 0, FirstMatch: false));
        var regex = new Regex(pattern);
        for (var seed = 0; seed < Draws; seed++)
        {
            var text = automaton.Draw(new GenerateSource(seed), min, max);
            Assert.True(regex.IsMatch(text), $"seed {seed}: '{text}' does not match {pattern}");
            Assert.InRange(text.Length, shortest, longest);
        }
    }

    [VerifyTest]
    public void The_patterns_of_one_member_join_into_an_automaton_that_matches_them_all()
    {
        var joined = RegexAutomata.Join(
            RegexAutomata.Of(new RegexPattern(@"^[A-Z0-9]{4,6}$", 0, FirstMatch: false)),
            RegexAutomata.Of(new RegexPattern(@"^\d+[A-F]?$", 0, FirstMatch: false)));
        var automaton = Runtime(joined);

        for (var seed = 0; seed < Draws; seed++)
        {
            var text = automaton.Draw(new GenerateSource(seed));
            Assert.Matches(@"^[A-Z0-9]{4,6}$", text);
            Assert.Matches(@"^\d+[A-F]?$", text);
        }

        var build = RegexAutomata.Build([new RegexPattern("^a+$", 0, FirstMatch: false), new RegexPattern("^b+$", 0, FirstMatch: false)], pad: true);
        Assert.NotNull(build.Code);
        Assert.Equal("^b+$: matches no string that the other patterns of the member match", string.Join(" | ", build.Unsupported.Select(each => $"{each.Pattern.Pattern}: {each.Reason}")));
    }

    [VerifyTest]
    public void A_pattern_of_IsMatch_takes_characters_on_a_side_with_no_anchor_when_it_joins_other_rules()
    {
        var password = Runtime(new[] { "[A-Z]", "[a-z]", "[0-9]" }
            .Select(pattern => RegexAutomata.Of(new RegexPattern(pattern, 0, FirstMatch: false), pad: true))
            .Aggregate(RegexAutomata.Join));
        var anchored = Runtime(RegexAutomata.Of(new RegexPattern(@"^[A-Z]{3}$", 0, FirstMatch: false), pad: true));
        var started = Runtime(RegexAutomata.Of(new RegexPattern(@"^\d", 0, FirstMatch: false), pad: true));

        for (var seed = 0; seed < Draws; seed++)
        {
            var text = password.Draw(new GenerateSource(seed), 8);
            Assert.True(text.Length >= 8 && Regex.IsMatch(text, "[A-Z]") && Regex.IsMatch(text, "[a-z]") && Regex.IsMatch(text, "[0-9]"), $"seed {seed}: '{text}'");
            Assert.Matches(@"^[A-Z]{3}$", anchored.Draw(new GenerateSource(seed)));
            Assert.Matches(@"^\d", started.Draw(new GenerateSource(seed)));
        }

        Assert.Equal("0", started.Draw(GenerateSource.Replay([])));
    }

    [VerifyTest]
    [Row(@"^(?=.*\d).{8,}$", 0, "uses a lookahead at index 1")]
    [Row(@"^(?!x)a$", 0, "uses a lookahead at index 1")]
    [Row(@"(?<=a)b", 0, "uses a lookbehind at index 0")]
    [Row(@"(?>a+)b", 0, "uses an atomic group at index 0")]
    [Row(@"(?(a)a|b)", 0, "uses a conditional at index 0")]
    [Row(@"^(\w)\1$", 0, "uses a backreference at index 5")]
    [Row(@"^(?<c>\w)\k<c>$", 0, "uses a backreference at index 9")]
    [Row(@"(?<a-b>x)", 0, "uses a balancing group at index 0")]
    [Row(@"\bword\b", 0, @"uses \b at index 0")]
    [Row(@"\Gx", 0, @"uses \G at index 0")]
    [Row(@"a^b", 0, "puts ^ at index 1, which is not the start of the pattern")]
    [Row(@"a$b", 0, "puts $ at index 1, which is not the end of the pattern")]
    [Row(@"(^a)+", 0, "puts ^ at index 1, which is not the start of the pattern")]
    [Row(@"^\p{IsGreek}+$", 0, @"uses the Unicode category \p{IsGreek} at index 1")]
    [Row(@"[^\x20-\x7E]", 0, "has a set at index 0 with no character the generator draws")]
    [Row(@"a{2000}", 0, "repeats a part more than 1000 times at index 1")]
    [Row(@"(\d{1,30}){40}", 0, "gives more than 1000 states")]
    [Row(@"(a", 0, "is not a pattern .NET can parse: it has a ( with no ) after it at index 0")]
    [Row(@"a)", 0, "is not a pattern .NET can parse: it has a ) with no ( before it at index 1")]
    [Row(@"*a", 0, "is not a pattern .NET can parse: it has a quantifier that follows nothing at index 0")]
    [Row(@"a**", 0, "is not a pattern .NET can parse: it has a nested quantifier at index 2")]
    [Row(@"[z-a]", 0, "is not a pattern .NET can parse: it has a range in reverse order at index 0")]
    [Row(@"\q", 0, @"is not a pattern .NET can parse: it has the escape \q, which .NET does not know at index 0")]
    [Row(@"abc", 64, "uses RegexOptions.RightToLeft")]
    [Row("a\U0001F600", 0, "uses a character outside the Basic Multilingual Plane at index 1")]
    public void A_construct_outside_the_subset_names_the_reason(string pattern, int options, string reason)
    {
        var error = Assert.Throws<RegexAutomata.NotDrawn>(() => RegexAutomata.Of(new RegexPattern(pattern, options, FirstMatch: false)));

        Assert.Equal(reason, error.Message);
    }

    [VerifyTest]
    public void Each_source_of_a_regular_expression_gives_a_draw_from_its_automaton()
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [
                    .. PlatformReferences.All,
                    MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(AbstractValidator<>).Assembly.Location),
                ])
            .WithSource("Shop.cs", """
                using System;
                using System.ComponentModel.DataAnnotations;
                using System.Text.RegularExpressions;
                using FluentValidation;
                using VerificationGlue.Data;

                namespace ValidationModules.Constraints
                {
                    public sealed class PatternAttribute : Attribute
                    {
                        public PatternAttribute(string pattern) { }
                        public PatternAttribute(Type regexProvider, string regexMember) { }
                        public RegexOptions Options { get; init; }
                    }
                }

                namespace Shop
                {
                    using VM = ValidationModules.Constraints;

                    public static class Patterns
                    {
                        // The specs do not run the regex generator, so each method has a body.
                        [GeneratedRegex("^[A-Z]{2}-[0-9]{3}$")] public static Regex Sku() => new("^[A-Z]{2}-[0-9]{3}$");
                        [GeneratedRegex("^[a-z]+$", RegexOptions.IgnoreCase)] public static Regex Word() => new("^[a-z]+$", RegexOptions.IgnoreCase);
                        [GeneratedRegex(@"^B\d{2}$")] public static Regex Batch => new(@"^B\d{2}$");
                    }

                    public sealed class Product
                    {
                        [RegularExpression(@"^[A-Z]{3}-\d{2}$")] public string Code { get; set; } = "";
                        [Required, RegularExpression("^[a-z]*$")] public string Tag { get; set; } = "";
                        [RegularExpression("^[a-z]+$"), StringLength(8, MinimumLength = 6)] public string Handle { get; set; } = "";
                        [VM.Pattern(typeof(Patterns), nameof(Patterns.Sku))] public string Sku { get; set; } = "";
                        [VM.Pattern("^#[0-9a-f]{3}$", Options = RegexOptions.IgnoreCase)] public string Color { get; set; } = "";
                        [RegularExpression("^[A-Z0-9]{4}$"), VM.Pattern(@"^\d+$")] public string Pin { get; set; } = "";
                    }

                    public sealed class Listing
                    {
                        public string Slug { get; set; } = "";
                        public string Isbn { get; set; } = "";
                        public string Postcode { get; set; } = "";
                        public string Reference { get; set; } = "";
                        public string Initials { get; set; } = "";
                        public string Lower { get; set; } = "";
                        public string Batch { get; set; } = "";
                    }

                    public sealed class ListingValidator : AbstractValidator<Listing>
                    {
                        public ListingValidator()
                        {
                            RuleFor(x => x.Slug).Matches(Patterns.Word());
                            RuleFor(x => x.Isbn).Matches(@"^97[89]\d{10}$");
                            RuleFor(x => x.Postcode).Must(code => Regex.IsMatch(code, @"^[A-Z]\d \d[A-Z]{2}$"));
                            RuleFor(x => x.Reference).Must(BeReference);
                            RuleFor(x => x.Initials).Matches("^[a-z]{2}$", RegexOptions.IgnoreCase);
                            RuleFor(x => x.Lower).Must((listing, lower) => new Regex("^[a-z]{3}$").IsMatch(lower));
                            RuleFor(x => x.Batch).Matches(Patterns.Batch);
                        }

                        private static bool BeReference(string reference) => Patterns.Sku().IsMatch(reference);
                    }

                    public static class Calls
                    {
                        public static Product Make() => Generate.A<Product>();
                        public static Listing List() => Generate.A<Listing>();
                    }
                }
                """);
        var run = harness.Run();

        Snapshot.Match(typeof(RegexSpecs), nameof(Each_source_of_a_regular_expression_gives_a_draw_from_its_automaton), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics().Where(diagnostic => diagnostic.Id != "CS1701"));
    }

    /// <summary>The tables above each plan, each automaton and each line that fills a member, from the generated file.</summary>
    private static string Plans(GeneratorDriverRunResult run)
    {
        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        var lines = run.Results.Single().GeneratedSources.Single().SourceText.ToString().Split('\n');
        var end = Array.FindIndex(lines, line => line.StartsWith("    file static class Values", StringComparison.Ordinal));
        return string.Join("\n", lines.Take(end)
            .Where(line => line.StartsWith("    // ", StringComparison.Ordinal) ||
                line.StartsWith("    file sealed class", StringComparison.Ordinal) ||
                line.Contains("_Regex", StringComparison.Ordinal) ||
                line.Contains("Values.", StringComparison.Ordinal))
            .Where(line => !line.Contains("GenerateRule.", StringComparison.Ordinal))
            .Select(line => line.StartsWith("    // Member ", StringComparison.Ordinal) ? "\n" + line.Trim() : line.Trim())).TrimStart('\n') + "\n";
    }

    private static RegexAutomaton Automaton(RegexPattern pattern)
    {
        var accepts = pattern.FirstMatch ? (Func<string, bool>)(value => FirstMatchSpans(value, pattern.Pattern)) : null;
        return Runtime(RegexAutomata.Of(pattern), accepts);
    }

    private static RegexAutomaton Runtime(RegexAutomata.Automaton automaton, Func<string, bool>? accepts = null)
    {
        var (sets, states, next, accepting) = RegexAutomata.Tables(automaton);
        return new RegexAutomaton(sets, states, next, accepting, accepts);
    }

    /// <summary>The check that the generated plan passes for <c>[RegularExpression]</c>, as <c>Values.FirstMatchSpans</c> writes it.</summary>
    private static bool FirstMatchSpans(string value, string pattern)
    {
        var match = Regex.Match(value, pattern);
        return match.Success && match.Index == 0 && match.Length == value.Length;
    }
}
