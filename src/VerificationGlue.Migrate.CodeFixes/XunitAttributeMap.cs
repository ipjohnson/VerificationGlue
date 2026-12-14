using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Writes xunit's test attributes as VerificationGlue.Tests attributes. <c>[Fact]</c> becomes <c>[VerifyTest]</c>, and
/// <c>[Theory]</c> with <c>[InlineData]</c> becomes <c>[VerifyTest]</c> with <c>[Row]</c>. <c>Skip</c>, <c>Explicit</c>
/// and <c>Timeout</c> on either become <c>[Skip]</c>, <c>[Explicit]</c> and <c>[TimeLimit]</c>. <c>[InlineData]</c>
/// keeps <c>Skip</c>, its <c>TestDisplayName</c> becomes <c>DisplayName</c>, and its <c>Traits</c> become
/// <c>Categories</c> for the traits named <c>Category</c> and <c>"Name=Value"</c> traits for the rest. On the method or
/// the class, <c>[Trait("Category", value)]</c> becomes <c>[Category(value)]</c>, and any other <c>[Trait]</c> stays.
/// Any other xunit attribute or property, such as <c>[MemberData]</c>, <c>DisplayName</c> or <c>SkipWhen</c>, or an
/// attribute class derived from an xunit one, leaves the method without a fix.
/// </summary>
internal sealed class XunitAttributeMap : IAttributeMap
{
    private const string Fact = "Xunit.FactAttribute";

    private const string Theory = "Xunit.TheoryAttribute";

    private const string InlineData = "Xunit.InlineDataAttribute";

    private const string Trait = "Xunit.TraitAttribute";

    private const string CategoryName = "Category";

    public string Framework => "xunit";

    public string Namespace => "Xunit";

    public bool HasSameNameInVerificationGlue(INamedTypeSymbol attributeClass) => attributeClass.ToDisplayString() == Trait;

    public bool LeavesUsesOfItsTypes => false;

    public bool IsClassMarker(INamedTypeSymbol attributeClass) => false;

    public bool DropsArguments(INamedTypeSymbol attributeClass) => false;

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? RewriteType(IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token) =>
        attributes.Select(attribute => (IReadOnlyList<AttributeSyntax>)[
            TestAttributeCodeFix.AttributeClass(attribute, model, token)?.ToDisplayString() == Trait ? CategoryOf(attribute, model, token) ?? attribute : attribute]).ToList();

    public IReadOnlyList<IReadOnlyList<AttributeSyntax>>? Rewrite(
        MethodDeclarationSyntax method, IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token)
    {
        var classes = attributes.Select(attribute => TestAttributeCodeFix.AttributeClass(attribute, model, token)).ToList();
        var names = classes.Select(type => type?.ToDisplayString()).ToList();
        var tests = names.Count(name => name is Fact or Theory);
        var isTheory = names.Contains(Theory);
        var hasRows = names.Contains(InlineData);
        if (tests != 1 || isTheory != hasRows)
        {
            return null;
        }

        var written = new List<IReadOnlyList<AttributeSyntax>>();
        for (var index = 0; index < attributes.Count; index++)
        {
            var attribute = attributes[index];
            IReadOnlyList<AttributeSyntax>? replacement = names[index] switch
            {
                Fact or Theory => Test(attribute, model, token),
                InlineData => Row(attribute, model, token) is { } row ? [row] : null,
                Trait => [CategoryOf(attribute, model, token) ?? attribute.WithName(SyntaxFactory.IdentifierName("Trait").WithTriviaFrom(attribute.Name))],
                _ => IsXunit(classes[index]) ? null : [attribute],
            };
            if (replacement is null)
            {
                return null;
            }

            written.Add(replacement);
        }

        return written;
    }

    /// <summary><c>[Category(value)]</c> for <c>[Trait("Category", value)]</c>, or null for any other <c>[Trait]</c>.</summary>
    private static AttributeSyntax? CategoryOf(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        if (attribute.ArgumentList is { Arguments: { Count: 2 } arguments } list &&
            arguments.All(argument => argument.NameEquals is null && argument.NameColon is null) &&
            model.GetConstantValue(arguments[0].Expression, token) is { HasValue: true, Value: CategoryName })
        {
            var value = arguments[1].WithLeadingTrivia(arguments[0].GetLeadingTrivia());
            return attribute
                .WithName(SyntaxFactory.IdentifierName("Category").WithTriviaFrom(attribute.Name))
                .WithArgumentList(list.WithArguments(SyntaxFactory.SingletonSeparatedList(value)));
        }

        return null;
    }

    /// <summary><c>[VerifyTest]</c> and the attributes that <c>Skip</c>, <c>Explicit</c> and <c>Timeout</c> become.</summary>
    private static IReadOnlyList<AttributeSyntax>? Test(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var written = new List<AttributeSyntax> { SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("VerifyTest")).WithTriviaFrom(attribute) };
        foreach (var argument in attribute.ArgumentList?.Arguments ?? default)
        {
            if (argument.NameEquals is null)
            {
                return null;
            }

            var value = model.GetConstantValue(argument.Expression, token);
            switch (argument.NameEquals.Name.Identifier.ValueText)
            {
                case "Skip":
                    if (!value.HasValue || value.Value is not null)
                    {
                        written.Add(Attribute("Skip", argument.Expression));
                    }

                    break;
                case "Explicit":
                    if (!value.HasValue || value.Value is not bool explicitValue)
                    {
                        return null;
                    }

                    if (explicitValue)
                    {
                        written.Add(SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("Explicit")));
                    }

                    break;
                case "Timeout":
                    if (!value.HasValue || value.Value is not int milliseconds)
                    {
                        return null;
                    }

                    if (milliseconds != 0)
                    {
                        written.Add(Attribute("TimeLimit", argument.Expression));
                    }

                    break;
                default:
                    return null;
            }
        }

        return written;
    }

    /// <summary>The <c>[Row]</c> of an <c>[InlineData]</c>, or null when it sets a property that <c>[Row]</c> does not have.</summary>
    private static AttributeSyntax? Row(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var row = attribute.WithName(SyntaxFactory.IdentifierName("Row").WithTriviaFrom(attribute.Name));
        if (attribute.ArgumentList is not { } list)
        {
            return row;
        }

        var arguments = new List<AttributeArgumentSyntax>();
        foreach (var argument in list.Arguments)
        {
            switch (argument.NameEquals?.Name.Identifier.ValueText)
            {
                case null:
                    arguments.Add(argument.WithNameColon(null).WithTriviaFrom(argument));
                    break;
                case "Skip":
                    arguments.Add(argument);
                    break;
                case "TestDisplayName":
                    arguments.Add(argument.WithNameEquals(argument.NameEquals.WithName(
                        SyntaxFactory.IdentifierName("DisplayName").WithTriviaFrom(argument.NameEquals.Name))));
                    break;
                case "Traits":
                    if (Traits(argument.Expression, model, token) is not { } traits)
                    {
                        return null;
                    }

                    var others = traits.Where(trait => trait.Name != CategoryName).Select(trait => SyntaxFactory.Literal(trait.Name + "=" + trait.Value).ToString()).ToList();
                    var categories = traits.Where(trait => trait.Name == CategoryName).Select(trait => SyntaxFactory.Literal(trait.Value).ToString()).ToList();
                    if (others.Count > 0)
                    {
                        arguments.Add(argument.WithExpression(SyntaxFactory.ParseExpression("new[] { " + string.Join(", ", others) + " }").WithTriviaFrom(argument.Expression)));
                    }

                    if (categories.Count > 0)
                    {
                        var named = argument.NameEquals.WithName(SyntaxFactory.IdentifierName("Categories").WithTriviaFrom(argument.NameEquals.Name));
                        var written = argument.WithNameEquals(named).WithExpression(SyntaxFactory.ParseExpression("[" + string.Join(", ", categories) + "]").WithTriviaFrom(argument.Expression));
                        arguments.Add(others.Count > 0 ? written.WithLeadingTrivia(SyntaxFactory.TriviaList()) : written);
                    }

                    break;
                default:
                    return null;
            }
        }

        if (arguments.Count == 0)
        {
            return row.WithArgumentList(null);
        }

        var separators = list.Arguments.GetSeparators()
            .Concat(Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space), arguments.Count))
            .Take(arguments.Count - 1);
        return row.WithArgumentList(list.WithArguments(SyntaxFactory.SeparatedList(arguments, separators)));
    }

    /// <summary>
    /// xunit's <c>Traits</c>, alternate names and values, as pairs, or null when a value is not a constant string or the
    /// count is odd.
    /// </summary>
    private static IReadOnlyList<(string Name, string Value)>? Traits(ExpressionSyntax expression, SemanticModel model, CancellationToken token)
    {
        IReadOnlyList<ExpressionSyntax>? elements = expression switch
        {
            CollectionExpressionSyntax collection when collection.Elements.All(element => element is ExpressionElementSyntax) =>
                collection.Elements.Cast<ExpressionElementSyntax>().Select(element => element.Expression).ToList(),
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
            ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions,
            _ => null,
        };
        if (elements is null || elements.Count % 2 != 0)
        {
            return null;
        }

        var values = new List<string>();
        foreach (var element in elements)
        {
            if (model.GetConstantValue(element, token) is not { HasValue: true, Value: string value })
            {
                return null;
            }

            values.Add(value);
        }

        var traits = new List<(string Name, string Value)>();
        for (var index = 0; index < values.Count; index += 2)
        {
            traits.Add((values[index], values[index + 1]));
        }

        return traits;
    }

    private static AttributeSyntax Attribute(string name, ExpressionSyntax argument) =>
        SyntaxFactory.Attribute(
            SyntaxFactory.IdentifierName(name),
            SyntaxFactory.AttributeArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.AttributeArgument(argument.WithoutTrivia()))));

    /// <summary>True for an attribute class of xunit, or one that derives from or implements an xunit type.</summary>
    private static bool IsXunit(INamedTypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (InXunit(current))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(InXunit);
    }

    private static bool InXunit(INamedTypeSymbol type)
    {
        var name = type.ContainingNamespace?.ToDisplayString() ?? "";
        return name == "Xunit" || name.StartsWith("Xunit.", System.StringComparison.Ordinal);
    }
}
