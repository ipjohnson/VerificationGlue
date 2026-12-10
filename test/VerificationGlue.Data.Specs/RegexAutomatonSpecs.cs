namespace VerificationGlue.Data.Specs;

/// <summary>
/// <see cref="RegexAutomaton"/> with tables written by hand: what it draws, and the tables and lengths it rejects. The
/// generator's tables are checked against System.Text.RegularExpressions in RegexSpecs of VerificationGlue.Data.Generator.Specs.
/// </summary>
public class RegexAutomatonSpecs
{
    // [A-C]+-[0-9]: state 1 reads a letter and loops, state 2 reads '-', state 3 reads a digit and accepts.
    private static RegexAutomaton Code(Func<string, bool>? accepts = null) =>
        new(["AC", "--", "09"], [-1, 0, 1, 2], [[1], [1, 2], [3], []], [3], accepts);

    [VerifyTest]
    public void A_table_written_by_hand_draws_strings_of_its_paths()
    {
        var automaton = Code();

        Assert.Equal(3, automaton.MinLength);
        Assert.Equal("A-0", automaton.Draw(GenerateSource.Replay([])));
        for (var seed = 0; seed < 200; seed++)
        {
            Assert.Matches(@"^[A-C]+-[0-9]$", automaton.Draw(new GenerateSource(seed)));
        }
    }

    [VerifyTest]
    public void A_string_that_accepts_rejects_is_drawn_again_and_then_the_shortest_is_given()
    {
        var calls = 0;
        var rejectsAll = Code(_ =>
        {
            calls++;
            return false;
        });

        Assert.Equal("A-0", rejectsAll.Draw(new GenerateSource(3)));
        Assert.Equal(RegexAutomaton.MaxAttempts, calls);
        Assert.All(Enumerable.Range(0, 50), seed => Assert.Matches("^[A-C]-", Code(text => text.Length == 3).Draw(new GenerateSource(seed))));
    }

    [VerifyTest]
    public void A_draw_rejects_a_negative_or_reversed_length()
    {
        var automaton = Code();

        Assert.Throws<ArgumentOutOfRangeException>(() => automaton.Draw(new GenerateSource(1), minLength: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => automaton.Draw(new GenerateSource(1), minLength: 5, maxLength: 4));
    }

    [VerifyTest]
    public void A_table_that_is_not_an_automaton_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [0, 0], [[1], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 0], [[1]], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 1], [[1], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["ZA"], [-1, 0], [[1], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["A"], [-1, 0], [[1], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["\uD800\uDBFF"], [-1, 0], [[1], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 0], [[1], [0]], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 0], [[2], []], [1]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 0], [[1], []], [2]));
        Assert.Throws<ArgumentException>(() => new RegexAutomaton(["AZ"], [-1, 0], [[], []], [1]));
    }
}
