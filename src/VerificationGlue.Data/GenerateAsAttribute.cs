using System;

namespace VerificationGlue.Data;

/// <summary>
/// Makes each value of <typeparamref name="TService"/> from the plan of <typeparamref name="TImplementation"/>, in
/// place of the types its <c>[JsonDerivedType]</c> attributes list or the types that implement it. With more than one
/// for the same <typeparamref name="TService"/>, the plan picks among them.
/// </summary>
/// <typeparam name="TService">The interface, abstract class or class that members are declared as.</typeparam>
/// <typeparam name="TImplementation">The concrete type whose plan makes the value.</typeparam>
/// <example><c>[assembly: GenerateAs&lt;IShape, Circle&gt;]</c></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateAsAttribute<TService, TImplementation> : Attribute
    where TImplementation : TService
{
}
