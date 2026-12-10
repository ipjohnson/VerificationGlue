// The attributes and rules API of ValidationModules, with the names and arguments of its package, so the specs show
// that the generator reads them by name with no reference to the package.

namespace ValidationModules.Constraints
{
    public abstract class ValidationConstraintAttribute : Attribute;

    public sealed class RequiredAttribute : ValidationConstraintAttribute
    {
        public bool AllowEmptyStrings { get; init; }
    }

    public sealed class StringLengthAttribute : ValidationConstraintAttribute
    {
        public StringLengthAttribute()
        {
        }

        public StringLengthAttribute(int max) => Max = max;

        public int Min { get; init; }

        public int Max { get; init; } = int.MaxValue;
    }

    public sealed class RangeAttribute : ValidationConstraintAttribute
    {
        public RangeAttribute()
        {
        }

        public RangeAttribute(int min, int max) => (Min, Max) = (min, max);

        public RangeAttribute(string min, string max) => (Min, Max) = (min, max);

        public object? Min { get; init; }

        public object? Max { get; init; }

        public bool ExclusiveMin { get; init; }

        public bool ExclusiveMax { get; init; }
    }

    public sealed class MultipleOfAttribute : ValidationConstraintAttribute
    {
        public MultipleOfAttribute(int divisor) => Divisor = divisor;

        public MultipleOfAttribute(string divisor) => Divisor = divisor;

        public object Divisor { get; }
    }

    public sealed class EmailAddressAttribute : ValidationConstraintAttribute;

    public sealed class PhoneAttribute : ValidationConstraintAttribute;

    public sealed class UrlAttribute : ValidationConstraintAttribute;

    public sealed class CreditCardAttribute : ValidationConstraintAttribute;

    public sealed class Base64StringAttribute : ValidationConstraintAttribute;

    public sealed class FileExtensionsAttribute : ValidationConstraintAttribute
    {
        public string? Extensions { get; init; }
    }

    public sealed class AllowedValuesAttribute(params object[] values) : ValidationConstraintAttribute
    {
        public object[] Values { get; } = values;
    }

    public sealed class DeniedValuesAttribute(params object[] values) : ValidationConstraintAttribute
    {
        public object[] Values { get; } = values;
    }

    public sealed class EnumDefinedAttribute : ValidationConstraintAttribute;

    public sealed class ItemCountAttribute : ValidationConstraintAttribute
    {
        public ItemCountAttribute()
        {
        }

        public ItemCountAttribute(int min = 0, int max = int.MaxValue) => (Min, Max) = (min, max);

        public int Min { get; init; }

        public int Max { get; init; } = int.MaxValue;
    }

    public sealed class UniqueItemsAttribute : ValidationConstraintAttribute;

    public sealed class PatternAttribute : ValidationConstraintAttribute
    {
        public PatternAttribute(string pattern) => Pattern = pattern;

        public PatternAttribute(Type regexProvider, string regexMember) => (RegexProvider, RegexMember) = (regexProvider, regexMember);

        public string? Pattern { get; }

        public Type? RegexProvider { get; }

        public string? RegexMember { get; }

        public System.Text.RegularExpressions.RegexOptions Options { get; init; }
    }
}

namespace ValidationModules
{
    public interface IValidationRulesFor<T>
    {
        static abstract void Describe(ValidationRules<T> rules, T x);
    }

    public sealed class ValidationRules<T>
    {
        public RuleChain Require(object? value) => new();

        public RuleChain For(object? value, string? field = null) => new();

        public RuleChain Range<TValue>(TValue value, TValue min, TValue max) => new();

        public RuleChain RangeAtLeast<TValue>(TValue value, TValue min) => new();

        public RuleChain RangeAtMost<TValue>(TValue value, TValue max) => new();

        public RuleChain Count<TItem>(IEnumerable<TItem>? items, int min, int max) => new();

        public RuleChain AllowedValues<TValue>(TValue value, params TValue[] allowed) => new();

        public RuleChain Unique<TItem>(IEnumerable<TItem>? items) => new();

        public RuleChain Pattern(string? value, Func<System.Text.RegularExpressions.Regex> pattern, string? field = null) => new();
    }

    public sealed class RuleChain
    {
        public RuleChain Length(int min, int max) => this;
    }
}
