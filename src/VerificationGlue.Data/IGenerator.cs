namespace VerificationGlue.Data;

/// <summary>
/// Makes the value of a member, a parameter or a type in place of its plan. <see cref="GenerateWithAttribute{TGenerator}"/>
/// attaches one, and so does any attribute that implements this interface. The generator checks at build time that the
/// generator makes the type of what it is on, and writes a typed call with no cast.
/// </summary>
/// <remarks>
/// Draw every value from <see cref="GenerateContext.Source"/>. A value drawn from <see cref="System.Random"/> is not
/// replayed by a seed, and the build warns with VGD0009. A plan makes one instance of each generator and calls it for
/// every value, so a generator keeps no state between calls.
/// </remarks>
/// <example>
/// <code>
/// public sealed class CustomerEmailGenerator : IGenerator&lt;string&gt;
/// {
///     public string Generate(GenerateContext context) =&gt; $"customer{context.Source.Int(1, 99999)}@shop.test";
/// }
/// </code>
/// </example>
/// <typeparam name="T">The type of the value. It is the type of the member, the parameter or the type the generator is on.</typeparam>
public interface IGenerator<T>
{
    /// <summary>
    /// Makes a value in <paramref name="context"/>. <see cref="GenerateContext.Default{T}"/> gives the value that the
    /// plan would make without this generator, and <see cref="GenerateContext.A{T}"/> a value of another type.
    /// </summary>
    T Generate(GenerateContext context);
}
