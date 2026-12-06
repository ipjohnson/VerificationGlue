using CSharpAuthor.Collections;

namespace VerificationGlue.Generator;

internal enum CallKind
{
    Throws,
    ThrowsAsync,
    ThrowsExactly,
    ThrowsExactlyAsync,
    Single,
    SingleWhere,
    Is,
    IsExactly,
    NotNull,
    NotNullValue,
    VerifyEquivalent,
    CheckEquivalent,
    Fail,
}

/// <summary>
/// The comparer that the module initializer registers for the pair of types of a <c>VerifyEquivalent</c>
/// or <c>CheckEquivalent</c> call. It holds nothing about where the call is, so calls of the same pair
/// of types anywhere give equal registrations.
/// </summary>
/// <param name="Pair">The two types as the registration writes them, which orders and identifies the registrations.</param>
/// <param name="ActualType">The fully qualified actual type, or null when <paramref name="ActualExample"/> gives it.</param>
/// <param name="ExpectedType">The fully qualified expected type, or null when <paramref name="ExpectedExample"/> gives it.</param>
/// <param name="ActualExample">An expression of the actual type, when the generated code cannot name it.</param>
/// <param name="ExpectedExample">An expression of the expected type, when the generated code cannot name it.</param>
/// <param name="Root">The <see cref="ComparedType.Key"/> of the comparer of the pair, or null when the values compare with <c>Equals</c>.</param>
/// <param name="EqualsType">The type argument of <c>Equal</c> for a pair that compares with <c>Equals</c> as another type, or null.</param>
/// <param name="Types">Every type the comparer walks, without options.</param>
/// <param name="Helpers">The methods that the examples of anonymous types call to write a generic type around one.</param>
internal sealed record Registration(
    string Pair,
    string? ActualType,
    string? ExpectedType,
    string? ActualExample,
    string? ExpectedExample,
    string? Root,
    string? EqualsType,
    EquatableArray<ComparedType> Types,
    EquatableArray<string> Helpers);

/// <summary>A type, or a pair of an actual and an expected type, whose members, items or entries the generated comparer compares one by one.</summary>
/// <param name="Key">The name of its compare method, which is unique per type.</param>
/// <param name="Name">The fully qualified name of the type, or of the list, set or dictionary interface or array type that the compare method takes, or <c>object</c> when <paramref name="ActualExample"/> gives the type.</param>
/// <param name="IsReference">True when either side is a class or a record class, which can be null.</param>
/// <param name="Items">The items of an array, a list or a set, or null for a type whose members are compared.</param>
/// <param name="Entries">The entries of a dictionary, or null for a type that is not one.</param>
/// <param name="ExpectedName">The type of the expected value when it differs from the actual one, as <paramref name="Name"/> gives it; otherwise null.</param>
/// <param name="ActualExample">
/// An expression of the actual type, such as <c>new { Id = default(int) }</c>, when the generated code
/// cannot name it. The compare method takes <c>object</c> and casts it to the type of the expression.
/// </param>
/// <param name="ExpectedExample">An expression of the expected type when the generated code cannot name it.</param>
internal sealed record ComparedType(
    string Key,
    string Name,
    bool IsReference,
    EquatableArray<ComparedMember> Members,
    ComparedItems? Items = null,
    ComparedEntries? Entries = null,
    string? ExpectedName = null,
    string? ActualExample = null,
    string? ExpectedExample = null);

/// <summary>
/// The items of an array or a list, which the comparer compares in order, or without order when an
/// <c>Unordered</c> option of the call names it at run time, or the items of a set, which it always compares without order.
/// </summary>
/// <param name="Count">The member that gives the number of items: <c>Length</c> for an array, <c>Count</c> for a list or a set.</param>
/// <param name="Type">The <see cref="ComparedType.Key"/> of the item type, or null to compare with <c>Equals</c>.</param>
/// <param name="Nullable">True when the item type is a <c>Nullable&lt;T&gt;</c> of the walked type.</param>
/// <param name="Set">True for a set, which has no indexer, and which looks up an item it does not walk with its own <c>Contains</c>.</param>
/// <param name="ExpectedCount">The count member of the expected value when the two sides are different collection types; otherwise null.</param>
/// <param name="EqualType">The type argument of <c>Equal</c> and <c>Same</c> when the item types differ and compare with <c>Equals</c>; otherwise null.</param>
/// <param name="ItemPair">True when <paramref name="Type"/> is a comparer that takes two item types.</param>
/// <param name="SameType">The type argument of <c>Same</c> or <c>SameNullable</c> when the item types differ and one converts to the other; otherwise null.</param>
internal sealed record ComparedItems(string Count, string? Type, bool Nullable, bool Set = false, string? ExpectedCount = null, string? EqualType = null, bool ItemPair = false, string? SameType = null);

/// <summary>The entries of a dictionary, which the comparer matches by key with the dictionaries' own key comparers.</summary>
/// <param name="Type">The <see cref="ComparedType.Key"/> of the value type, or null to compare with <c>Equals</c>.</param>
/// <param name="Nullable">True when the value type is a <c>Nullable&lt;T&gt;</c> of the walked type.</param>
/// <param name="EqualType">The type argument of <c>Equal</c> when the value types differ and compare with <c>Equals</c>; otherwise null.</param>
internal sealed record ComparedEntries(string? Type, bool Nullable, string? EqualType = null);

/// <summary>A public field or property that the comparer reads.</summary>
/// <param name="Name">The name of the member, as the path shows it.</param>
/// <param name="Access">The name as C# writes it after a dot, with <c>@</c> for a keyword.</param>
/// <param name="Type">The <see cref="ComparedType.Key"/> of the member's type, or null to compare with <c>Equals</c>.</param>
/// <param name="Nullable">True when the member is a <c>Nullable&lt;T&gt;</c> of the walked type.</param>
/// <param name="EqualType">The type argument of <c>Equal</c> when the two member types differ and compare with <c>Equals</c>; otherwise null.</param>
/// <param name="Missing">True when the expected type has the member and the actual type does not.</param>
/// <param name="Near">How the member compares when a <c>Tolerance</c> option names it at run time, or null when no <c>Tolerance</c> overload takes its type.</param>
internal sealed record ComparedMember(string Name, string Access, string? Type, bool Nullable, string? EqualType = null, bool Missing = false, ComparedNear? Near = null);

/// <summary>How a member of a number or a time type compares within a tolerance that the options give at run time.</summary>
/// <param name="Type">The type that both values convert to, without <c>?</c>, such as <c>decimal</c> or <c>global::System.DateTime</c>.</param>
/// <param name="Nullable">True when either value is a <c>Nullable&lt;T&gt;</c> of <paramref name="Type"/>.</param>
/// <param name="Number">True for a number, whose tolerance can be any number type the member converts to. False for a <c>TimeSpan</c>, a <c>DateTime</c> or a <c>DateTimeOffset</c>, whose tolerance is a <c>TimeSpan</c>.</param>
internal sealed record ComparedNear(string Type, bool Nullable, bool Number);

internal enum HelperKind
{
    Static,
    Instance,
    Extension,
}

internal sealed record Parameter(string Type, string Name, string RefKind);

/// <summary>
/// A direct call from user source of a <c>[VerifyHelper]</c> method, which an interceptor replaces
/// to add the line of the call to failures inside the method.
/// </summary>
/// <param name="TypeArguments">The type arguments of a generic method, such as <c>&lt;global::System.Int32&gt;</c>, or an empty string.</param>
/// <param name="MappedPath">The file a <c>#line</c> directive maps the call to, or the source file.</param>
/// <param name="MappedLine">The 1-based line that failures inside the method add.</param>
/// <param name="Access">How the interceptor reaches the method.</param>
internal sealed record HelperCall(
    string FilePath,
    int Line,
    int Column,
    int LocationVersion,
    string LocationData,
    HelperKind Kind,
    string ContainingType,
    string Name,
    string? ReturnType,
    EquatableArray<Parameter> Parameters,
    string TypeArguments,
    string MappedPath,
    int MappedLine,
    HelperAccess Access);

/// <summary>The <c>[VerifyHelper]</c> calls of one source file. <see cref="ProjectDirectory"/> makes the reported paths relative.</summary>
internal sealed record FileHelperCalls(string FilePath, string ProjectDirectory, EquatableArray<HelperCall> Calls);
