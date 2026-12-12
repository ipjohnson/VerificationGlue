using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// How to make and fill a value of <typeparamref name="T"/>, with direct calls and no reflection. The generator writes
/// one for each type that a <see cref="Generate"/> call or <see cref="GenerateTypeAttribute"/> names, and for each
/// type those plans reach, and puts it in <see cref="Plans{T}.Instance"/>.
/// </summary>
public abstract class GeneratePlan<T>
{
    /// <summary>Makes a value and fills its members, drawing every value from <see cref="GenerateContext.Source"/>.</summary>
    public abstract T Create(GenerateContext context);

    /// <summary>
    /// The rules that a <see cref="Validity.Invalid"/> value of the plan can break: those of its members, then those of
    /// the values it makes from other plans, each with its path from the value. The generator writes them. A plan
    /// written by hand has none unless it overrides this.
    /// </summary>
    public virtual IReadOnlyList<GenerateRule> Rules => [];

    /// <summary>
    /// True when the type has a key: a declared key, or by the convention of EF Core a member named <c>Id</c> or the
    /// type's name and <c>Id</c>. The values of a <see cref="Generate.Many{T}"/> call share a member of such a type, as
    /// rows share the row their foreign key points at. The generator writes it. A plan written by hand has none unless
    /// it overrides this.
    /// </summary>
    public virtual bool HasKey => false;

    /// <summary>
    /// Fills the settable members of <paramref name="instance"/>, which the caller made. The plan of a type with no
    /// settable members does nothing.
    /// </summary>
    /// <exception cref="NotSupportedException">The plan does not override this method.</exception>
    public virtual void Populate(T instance, GenerateContext context) =>
        throw new NotSupportedException(
            $"The plan for {TypeNames.CSharp(typeof(T))} cannot fill a value it did not make. Override {nameof(Populate)} in {GetType().Name}.");
}

/// <summary>
/// The plan of each type. The generator sets it from the module initializer of each assembly that has plans, so
/// <see cref="Generate.A{T}(Validity, string, int)"/> finds the plan with no lookup.
/// </summary>
public static class Plans<T>
{
    /// <summary>The plan for <typeparamref name="T"/>, or null when no assembly registered one.</summary>
    public static GeneratePlan<T>? Instance { get; set; }
}

internal static class Plans
{
    internal static InvalidOperationException Missing(Type type, string call)
    {
        var name = TypeNames.CSharp(type);
        return new InvalidOperationException(
            $"{call} found no plan for {name}. The VerificationGlue.Data generator writes a plan for each type that a Generate.A<T>(), Many<T>, Populate<T> or EachInvalid<T> call names, and for each type those plans reach. A type that reaches the call only as a generic parameter needs [assembly: GenerateType(typeof({name}))] in the project that calls it.");
    }
}
