namespace VerificationGlue.Data;

/// <summary>
/// A rule that <see cref="Validity.Invalid"/> can break. A rule of FluentValidation, of ValidationModules, of an EF Core
/// mapping or of a guard clause has the name of the attribute it matches, so <c>MaximumLength(50)</c> is
/// <see cref="MaxLength"/> and <c>InclusiveBetween(1, 10)</c> is <see cref="Range"/>.
/// </summary>
public enum Rule
{
    /// <summary><c>[Required]</c> or <c>NotEmpty()</c> on a string or a reference. The value is null, or a string that is empty or white space.</summary>
    Required,

    /// <summary><c>NotNull()</c>. The value is null.</summary>
    NotNull,

    /// <summary><c>NotEmpty()</c> on a collection or a value type. The collection is null, or the value is its default.</summary>
    NotEmpty,

    /// <summary><c>[StringLength]</c> or <c>Length(min, max)</c> on a string. One character more than the maximum, or one fewer than the minimum.</summary>
    StringLength,

    /// <summary><c>[MinLength]</c> or <c>MinimumLength(n)</c>. One character or item fewer than the minimum.</summary>
    MinLength,

    /// <summary><c>[MaxLength]</c>, <c>MaximumLength(n)</c> or <c>HasMaxLength(n)</c>. One character or item more than the maximum.</summary>
    MaxLength,

    /// <summary><c>[Length]</c> or <c>[ItemCount]</c>. One character or item fewer than the minimum, or one more than the maximum.</summary>
    Length,

    /// <summary><c>[Range]</c>, <c>InclusiveBetween</c>, <c>GreaterThan</c> and the other comparisons. Just below the minimum or just above the maximum, at the member's precision.</summary>
    Range,

    /// <summary><c>[MultipleOf]</c>. A value inside the range that is not a multiple.</summary>
    MultipleOf,

    /// <summary><c>[EmailAddress]</c> or <c>EmailAddress()</c>. A string one step from an email, such as <c>ava.harrison@</c>.</summary>
    EmailAddress,

    /// <summary><c>[Phone]</c>. A phone number with a letter in it.</summary>
    Phone,

    /// <summary><c>[Url]</c>. An address with no scheme.</summary>
    Url,

    /// <summary><c>[CreditCard]</c> or <c>CreditCard()</c>. A card number whose last digit fails the Luhn check.</summary>
    CreditCard,

    /// <summary><c>[Base64String]</c>. A string with a character that Base64 does not use.</summary>
    Base64String,

    /// <summary><c>[FileExtensions]</c>. A file name with an extension that is not listed.</summary>
    FileExtensions,

    /// <summary><c>[RegularExpression]</c>, <c>[Pattern]</c> or <c>Matches</c>. A string that the pattern rejects, one character away from a match.</summary>
    RegularExpression,

    /// <summary><c>[AllowedValues]</c> or <c>Equal</c>. A value outside the set.</summary>
    AllowedValues,

    /// <summary><c>[DeniedValues]</c> or <c>NotEqual</c>. One of the denied values.</summary>
    DeniedValues,

    /// <summary><c>[EnumDefined]</c> or <c>IsInEnum()</c>. A number that no member of the enum has, such as <c>(Status)999</c>.</summary>
    EnumDefined,

    /// <summary>An enum that <c>JsonStringEnumConverter</c> writes by name. A number that no member of the enum has.</summary>
    JsonStringEnum,

    /// <summary>The key of an EF Core entity. A copy of a value of the member made before in the scope.</summary>
    Key,

    /// <summary>A unique index of an EF Core entity. A copy of a value of the member made before in the scope.</summary>
    Unique,

    /// <summary>
    /// A rule that the generator inferred from the shape of a type or the path from the root, such as <c>End</c> at or
    /// after <c>Start</c>. Only <see cref="Member{T, TValue}.Breaks"/> breaks it.
    /// </summary>
    Inferred,
}
