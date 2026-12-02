using System.Collections.Generic;
using System.Text;
using CSharpAuthor;
using CSharpAuthor.Expressions;

namespace VerificationGlue.Mocks.Generator;

/// <summary>
/// A type written after a keyword prefix, such as <c>unsafe int*</c>, <c>ref readonly T</c> or
/// <c>scoped ref Span&lt;int&gt;</c>. CSharpAuthor has no <c>unsafe</c> modifier, no ref returns
/// and no <c>scoped</c> parameters, and each of these keywords comes right before the type in an
/// explicit implementation.
/// </summary>
internal sealed class PrefixedTypeDefinition : ITypeDefinition
{
    private readonly ITypeDefinition _inner;

    public PrefixedTypeDefinition(string prefix, ITypeDefinition inner)
    {
        Prefix = prefix;
        _inner = inner;
    }

    public string Prefix { get; }

    public TypeDefinitionEnum TypeDefinitionEnum => _inner.TypeDefinitionEnum;

    public bool IsNullable => _inner.IsNullable;

    public bool IsArray => _inner.IsArray;

    public IReadOnlyList<bool> NullableAnnotations => _inner.NullableAnnotations;

    public IReadOnlyList<int> ArrayRanks => _inner.ArrayRanks;

    public string Name => _inner.Name;

    public string Namespace => _inner.Namespace;

    public ITypeDefinition? ContainingType => _inner.ContainingType;

    public IEnumerable<string> KnownNamespaces => _inner.KnownNamespaces;

    public IReadOnlyList<ITypeDefinition> TypeArguments => _inner.TypeArguments;

    public void WriteTypeName(StringBuilder builder, TypeOutputMode typeOutputMode = TypeOutputMode.ShortName)
    {
        builder.Append(Prefix);
        _inner.WriteTypeName(builder, typeOutputMode);
    }

    public ITypeDefinition MakeNullable(bool nullable = true) => new PrefixedTypeDefinition(Prefix, _inner.MakeNullable(nullable));

    public ITypeDefinition MakeArray() => new PrefixedTypeDefinition(Prefix, _inner.MakeArray());

    public ITypeDefinition MakeArray(int rank) => new PrefixedTypeDefinition(Prefix, _inner.MakeArray(rank));

    public int CompareTo(ITypeDefinition? other) => string.CompareOrdinal(ToString(), other?.ToString());

    public override bool Equals(object? obj) => obj is PrefixedTypeDefinition other && other.Prefix == Prefix && other._inner.Equals(_inner);

    public override int GetHashCode() => (Prefix.GetHashCode() * 397) ^ _inner.GetHashCode();

    public override string ToString()
    {
        var builder = new StringBuilder();
        WriteTypeName(builder, TypeOutputMode.Global);
        return builder.ToString();
    }
}

/// <summary>
/// <c>where</c> clauses, each on a line of its own, one indent in from the declaration. Set as the
/// <c>WhereStatement</c> of a class or method, because <c>ClassDefinition</c> and
/// <c>MethodDefinition</c> write their constraints on the declaration line.
/// </summary>
internal sealed class ConstraintLines : IOutputComponent
{
    private readonly List<ConstraintDefinition> _constraints;

    public ConstraintLines(List<ConstraintDefinition> constraints)
    {
        _constraints = constraints;
    }

    public void AddUsingNamespace(string ns)
    {
    }

    public void WriteOutput(IOutputContext outputContext)
    {
        foreach (var constraint in _constraints)
        {
            if (constraint.IsEmpty)
            {
                continue;
            }

            outputContext.WriteLine();
            outputContext.WriteIndent(outputContext.SingleIndent);
            constraint.WriteOutput(outputContext);
        }
    }
}

/// <summary>
/// A method, property or indexer whose expression body starts on the line after the signature,
/// after its <c>WhereStatement</c>. <c>MethodDefinition</c> writes an expression body on the
/// signature line. A property is a method here because <c>ClassDefinition</c> writes every property
/// before every method, and the typed surface keeps the order of the mocked members.
/// </summary>
internal sealed class ExpressionBodiedMember : MethodDefinition
{
    private readonly MemberKind _kind;
    private readonly Ex _body;

    /// <param name="kind">Method, property or indexer. An indexer ignores <paramref name="name"/>.</param>
    /// <param name="name">The member name, escaped if it is a keyword.</param>
    /// <param name="body">The expression after <c>=&gt;</c>.</param>
    public ExpressionBodiedMember(MemberKind kind, string name, Ex body)
        : base(name)
    {
        _kind = kind;
        _body = body;
    }

    protected override void WriteMethodSignature(IOutputContext outputContext)
    {
        if (_kind == MemberKind.Method)
        {
            base.WriteMethodSignature(outputContext);
            return;
        }

        WriteAccessModifier(outputContext);
        WriteReturnType(outputContext);
        outputContext.WriteSpace();
        if (_kind == MemberKind.Indexer)
        {
            outputContext.Write("this[");
            for (var index = 0; index < ParameterList.Count; index++)
            {
                if (index > 0)
                {
                    outputContext.Write(", ");
                }

                ParameterList[index].WriteWithSignature(outputContext);
            }

            outputContext.Write("]");
        }
        else
        {
            outputContext.Write(Name);
        }

        WriteEndOfMethodSignature(outputContext);
    }

    protected override void WriteEndOfMethodSignature(IOutputContext outputContext) =>
        WhereStatement?.WriteOutput(outputContext);

    protected override void WriteMethodBody(IOutputContext outputContext)
    {
        outputContext.WriteLine();
        outputContext.WriteIndent(outputContext.SingleIndent);
        outputContext.Write("=> ");
        _body.WriteOutput(outputContext);
        outputContext.Write(";");
        outputContext.WriteLine();
    }
}

/// <summary>
/// Lines written as they are, at the current indent. Used for a property with a setter and no
/// getter, which <c>PropertyDefinition</c> cannot write: it always writes a getter.
/// </summary>
internal sealed class RawLines : IOutputComponent
{
    private readonly List<string> _lines = new();

    public void Add(string line) => _lines.Add(line);

    public void AddUsingNamespace(string ns)
    {
    }

    public void WriteOutput(IOutputContext outputContext)
    {
        outputContext.WriteLine();
        foreach (var line in _lines)
        {
            outputContext.WriteIndentedLine(line);
        }
    }
}
