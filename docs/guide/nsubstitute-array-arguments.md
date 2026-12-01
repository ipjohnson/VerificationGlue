# Array arguments after a move from NSubstitute

After reading this page you can tell whether an array argument of a setup or a check matches by its elements or by reference, and write the matcher that asks for the other comparison.

## The default

VerificationGlue.Mocks compares an array argument by its elements. This holds for a `params` argument and for an ordinary array argument, in a setup and in a check. NSubstitute compares a `params` argument by its elements and an ordinary array argument by reference.

The same array object matches in both libraries. A new array with the same elements matches only in VerificationGlue.Mocks.

## Where a moved test gets a different response

A test that sets up an ordinary array argument beside a wider setup can get a different value with no error. This case runs under both libraries in CI:

<!-- snippet: mocks-array-setup-over-any -->
<a id='snippet-mocks-array-setup-over-any'></a>
```cs
[Case("An array setup after an Arg.Any setup, called with a new array of the same values")]
[Difference(
    "The call returns a different value with no error. NSubstitute skips the array setup, because the new array is not the same object, and the Arg.Any setup answers. " +
    "VerificationGlue.Mocks matches the array setup by its elements. [Array arguments](nsubstitute-array-arguments.md) shows how to ask for either comparison.")]
public static void Array_setup_over_any(Observations observe)
{
    var calc = Mock.Of<ICalculator>();
    var values = new[] { 1, 2 };
    calc.Count(Arg.Any<int[]>()).Returns(1);
    calc.Count(values).Returns(2);

    observe.Record("Count(values)", calc.Count(values));
    observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
}
```
<sup><a href='/test/NSubstituteComparison/Cases/Matching.cs#L117-L132' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-array-setup-over-any' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Call | NSubstitute | VerificationGlue.Mocks |
|---|---|---|
| `Count(values)` | `2` | `2` |
| `Count(new[] { 1, 2 })` | `1` | `2` |

NSubstitute skips the array setup for the new array, and the `Arg.Any` setup answers. VerificationGlue.Mocks matches the array setup. The test does not fail at the setup or the call, so it goes on with the other value.

The same rule changes checks. `Received().Count(new[] { 1, 2 })` after a call with another array of the same elements throws `ReceivedCallsException` in NSubstitute and passes in VerificationGlue.Mocks. [Known differences from NSubstitute](nsubstitute-differences.md#argument-matching) shows each case with its results.

## Ask for each comparison

Write a predicate when the comparison matters to the test. Both predicates below give the same answers under both libraries, so a test that uses them keeps its behaviour through the move.

| Intent | VerificationGlue.Mocks | NSubstitute |
|---|---|---|
| By elements | The array itself, or `Arg.Is<int[]>(candidate => candidate.SequenceEqual(values))` | `Arg.Is<int[]>(candidate => candidate.SequenceEqual(values))` |
| By reference | `Arg.Is<int[]>(candidate => ReferenceEquals(candidate, values))` | The array itself, or the same predicate |

To match only the same array object:

<!-- snippet: mocks-array-by-reference -->
<a id='snippet-mocks-array-by-reference'></a>
```cs
var calc = Mock.Of<ICalculator>();
var values = new[] { 1, 2 };
calc.Count(Arg.Is<int[]>(candidate => ReferenceEquals(candidate, values))).Returns(2);

observe.Record("Count(values)", calc.Count(values));
observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
```
<sup><a href='/test/NSubstituteComparison/Cases/Matching.cs#L148-L155' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-array-by-reference' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Count(values)` returns 2 and `Count(new[] { 1, 2 })` returns 0 under both libraries.

To match any array with the same elements in the same order:

<!-- snippet: mocks-array-by-elements -->
<a id='snippet-mocks-array-by-elements'></a>
```cs
var calc = Mock.Of<ICalculator>();
var values = new[] { 1, 2 };
calc.Count(Arg.Is<int[]>(candidate => candidate.SequenceEqual(values))).Returns(2);

observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
observe.Record("Count(new[] { 2, 1 })", calc.Count(new[] { 2, 1 }));
```
<sup><a href='/test/NSubstituteComparison/Cases/Matching.cs#L174-L181' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-array-by-elements' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Count(new[] { 1, 2 })` returns 2 and `Count(new[] { 2, 1 })` returns 0 under both libraries.

`Arg.Is(values)` compares by reference in both libraries:

<!-- snippet: mocks-array-arg-is-value -->
<a id='snippet-mocks-array-arg-is-value'></a>
```cs
var calc = Mock.Of<ICalculator>();
var values = new[] { 1, 2 };
calc.Count(Arg.Is(values)).Returns(2);

observe.Record("Count(values)", calc.Count(values));
observe.Record("Count(new[] { 1, 2 })", calc.Count(new[] { 1, 2 }));
```
<sup><a href='/test/NSubstituteComparison/Cases/Matching.cs#L161-L168' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-array-arg-is-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The typed matcher `Arg<int[]>.Is(values)` compares by elements, as a plain array argument does:

<!-- snippet: mocks-array-typed-arg-is-value -->
<a id='snippet-mocks-array-typed-arg-is-value'></a>
```cs
var typed = Mock.Of<ICalculator>();
var classic = Mock.Of<ICalculator>();
var values = new[] { 1, 2 };
var answer = new[] { 9 };

typed.Setup().Echo(Arg<int[]>.Is(values)).Returns(answer);
classic.Echo(Arg.Is(values)).Returns(answer);

Assert.Same(answer, typed.Echo(new[] { 1, 2 }));
Assert.Same(answer, classic.Echo(values));
Assert.NotSame(answer, classic.Echo(new[] { 1, 2 }));
```
<sup><a href='/test/VerificationGlue.Mocks.Specs/Behaviour/TypedSurface.cs#L227-L239' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-array-typed-arg-is-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The two `Is(value)` forms disagree. Use a predicate instead of either form until the follow-up below settles it.

## Compatibility cost

A test moved from NSubstitute changes only where it passes a new array with the same elements as an ordinary array argument of a setup or a check:

- A setup that NSubstitute skipped now answers the call. The call returns the configured value instead of the default or the value of a wider setup.
- A `Received` check that threw now passes.
- A test that relied on two equal arrays being different needs the `ReferenceEquals` predicate.

A call with the same array object matches in both libraries, so no setup or check that matched in NSubstitute stops matching. No diagnostic reports the change. Search the moved tests for setups and checks on members with an ordinary array parameter.

## Decision

The default stays comparison by elements, for every array argument. A test usually builds the array it passes to a setup, and the code under test usually builds its own. Comparison by reference would make such a setup not match, with no error. Comparison by elements is also the equality that `params` arguments, `Arg<T>.Is(value)` and recursive mock identity use. The comparison suite records each case where this differs from NSubstitute, and fails if one stops differing.

## Follow-up

`Arg.Is(value)` uses `EqualityComparer<T>.Default`, which compares arrays by reference. `Arg<T>.Is(value)` and a plain argument compare them by elements. A follow-up decides one comparison for both `Is(value)` forms. If `Arg.Is(value)` changes to compare by elements, the case `Matching.Is_array_value` becomes a difference from NSubstitute and needs a recorded reason. The inventory tracks it on `MOCK-056`.
