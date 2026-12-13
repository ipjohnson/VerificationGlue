using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Fixes VGT0023 by writing the test attributes of another framework as VerificationGlue.Tests attributes, such as
/// xunit's <c>[Fact]</c> as <c>[VerifyTest]</c>. The <see cref="IAttributeMap"/> of the diagnostic's <c>Framework</c>
/// property writes each attribute. A method with an attribute the map cannot rewrite gets no fix. The fix removes a
/// class marker of the map, such as MSTest's <c>[TestClass]</c>, once no other member of the class has an attribute of
/// the framework. It adds <c>using VerificationGlue.Tests;</c> when the file needs it, and removes the using directive
/// of the framework's namespace when nothing else in the file binds to it.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TestAttributeCodeFix))]
[Shared]
public sealed class TestAttributeCodeFix : CodeFixProvider
{
    public const string Title = "Write the test with [VerifyTest]";

    private const string TestsNamespace = "VerificationGlue.Tests";

    private const string VerifyTestAttribute = "VerificationGlue.Tests.VerifyTestAttribute";

    private static readonly ImmutableDictionary<string, IAttributeMap> Maps = new IAttributeMap[]
    {
        new XunitAttributeMap(),
        new MSTestAttributeMap(),
    }.ToImmutableDictionary(map => map.Framework);

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("VGT0023");

    public override FixAllProvider GetFixAllProvider() =>
        FixAllProvider.Create(async (context, document, diagnostics) => await Rewrite(document, diagnostics, context.CancellationToken).ConfigureAwait(false));

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            if (Fixable(root!, model!, diagnostic, context.CancellationToken) is not null)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(Title, token => Rewrite(context.Document, ImmutableArray.Create(diagnostic), token), equivalenceKey: Title),
                    diagnostic);
            }
        }
    }

    /// <summary>The class of the attribute that <paramref name="attribute"/> applies, or null when it does not bind.</summary>
    internal static INamedTypeSymbol? AttributeClass(AttributeSyntax attribute, SemanticModel model, CancellationToken token)
    {
        var info = model.GetSymbolInfo(attribute, token);
        var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
        return symbol switch
        {
            IMethodSymbol constructor => constructor.ContainingType,
            INamedTypeSymbol type => type,
            _ => null,
        };
    }

    private static (MethodDeclarationSyntax Method, IAttributeMap Map, SyntaxList<AttributeListSyntax> Lists)? Fixable(
        SyntaxNode root, SemanticModel model, Diagnostic diagnostic, CancellationToken token)
    {
        if (!diagnostic.Properties.TryGetValue("Framework", out var framework) ||
            framework is null ||
            !Maps.TryGetValue(framework, out var map) ||
            root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } method)
        {
            return null;
        }

        var attributes = method.AttributeLists.SelectMany(list => list.Attributes).ToList();
        if (map.Rewrite(attributes, model, token) is not { } replacements)
        {
            return null;
        }

        var replacement = new Dictionary<AttributeSyntax, IReadOnlyList<AttributeSyntax>>();
        for (var index = 0; index < attributes.Count; index++)
        {
            replacement[attributes[index]] = replacements[index];
        }

        return (method, map, Layout(method.AttributeLists, replacement));
    }

    private static async Task<Document> Rewrite(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken token)
    {
        var root = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync(token).ConfigureAwait(false))!;
        var model = (await document.GetSemanticModelAsync(token).ConfigureAwait(false))!;
        var fixes = new Dictionary<MethodDeclarationSyntax, (IAttributeMap Map, SyntaxList<AttributeListSyntax> Lists)>();
        foreach (var diagnostic in diagnostics)
        {
            if (Fixable(root, model, diagnostic, token) is { } fix)
            {
                fixes[fix.Method] = (fix.Map, fix.Lists);
            }
        }

        if (fixes.Count == 0)
        {
            return document;
        }

        var addUsing = fixes.Keys.Any(method => !VerifyTestResolves(model, method.SpanStart));
        var rewritten = new HashSet<AttributeSyntax>(fixes.Keys.SelectMany(method => method.AttributeLists.SelectMany(list => list.Attributes)));
        var classes = WithoutClassMarkers(root, model, fixes.ToDictionary(fix => fix.Key, fix => fix.Value.Map), rewritten, token);
        var unused = fixes.Values
            .Select(fix => fix.Map)
            .Distinct()
            .Where(map => !BindsToNamespace(root, model, map, rewritten, token))
            .Select(map => map.Namespace)
            .ToList();

        root = root.ReplaceNodes(
            fixes.Keys.Cast<MemberDeclarationSyntax>().Concat(classes.Keys),
            (original, current) => original switch
            {
                MethodDeclarationSyntax method => current.WithAttributeLists(fixes[method].Lists),
                TypeDeclarationSyntax type when classes[type].Count == 0 => current.WithAttributeLists(default).WithLeadingTrivia(original.GetLeadingTrivia()),
                _ => current.WithAttributeLists(classes[(TypeDeclarationSyntax)original]),
            });
        if (addUsing)
        {
            root = AddUsing(root);
        }

        foreach (var name in unused)
        {
            root = RemoveUsings(root, name);
        }

        return document.WithSyntaxRoot(root);
    }

    /// <summary>
    /// The attribute lists, without the class markers of the map, of each class declaration in the document whose
    /// members other than the fixed methods have no attribute of the map's namespace. Adds each marker it removes to
    /// <paramref name="rewritten"/>.
    /// </summary>
    private static Dictionary<TypeDeclarationSyntax, SyntaxList<AttributeListSyntax>> WithoutClassMarkers(
        SyntaxNode root, SemanticModel model, Dictionary<MethodDeclarationSyntax, IAttributeMap> fixes, HashSet<AttributeSyntax> rewritten, CancellationToken token)
    {
        var fixedMethods = new Dictionary<ISymbol, IAttributeMap>(SymbolEqualityComparer.Default);
        foreach (var fix in fixes)
        {
            if (model.GetDeclaredSymbol(fix.Key, token) is { } symbol)
            {
                fixedMethods[symbol] = fix.Value;
            }
        }

        var classes = new Dictionary<TypeDeclarationSyntax, SyntaxList<AttributeListSyntax>>();
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var fix in fixedMethods)
        {
            var type = fix.Key.ContainingType;
            var map = fix.Value;
            if (!seen.Add(type) ||
                type.GetMembers().Any(member => member is not INamedTypeSymbol &&
                                                !fixedMethods.ContainsKey(member) &&
                                                member.GetAttributes().Any(attribute => attribute.AttributeClass is { } attributeClass && InNamespace(attributeClass, map.Namespace))))
            {
                continue;
            }

            foreach (var reference in type.DeclaringSyntaxReferences)
            {
                if (reference.SyntaxTree != root.SyntaxTree || reference.GetSyntax(token) is not TypeDeclarationSyntax declaration)
                {
                    continue;
                }

                var replacement = new Dictionary<AttributeSyntax, IReadOnlyList<AttributeSyntax>>();
                var removed = false;
                foreach (var attribute in declaration.AttributeLists.SelectMany(list => list.Attributes))
                {
                    if (AttributeClass(attribute, model, token) is { } attributeClass && map.IsClassMarker(attributeClass))
                    {
                        replacement[attribute] = [];
                        rewritten.Add(attribute);
                        removed = true;
                    }
                    else
                    {
                        replacement[attribute] = [attribute];
                    }
                }

                if (removed)
                {
                    classes[declaration] = Layout(declaration.AttributeLists, replacement);
                }
            }
        }

        return classes;
    }

    /// <summary>
    /// Writes the method's attribute lists with each attribute replaced. An attribute alone in its list that becomes
    /// several attributes becomes one list for each, on lines of their own when the list ended its line.
    /// </summary>
    private static SyntaxList<AttributeListSyntax> Layout(SyntaxList<AttributeListSyntax> lists, Dictionary<AttributeSyntax, IReadOnlyList<AttributeSyntax>> replacement)
    {
        var written = new List<AttributeListSyntax>();
        SyntaxTriviaList? carried = null;
        for (var index = 0; index < lists.Count; index++)
        {
            var list = lists[index];
            var attributes = list.Attributes.SelectMany(attribute => replacement[attribute]).ToList();
            if (attributes.Count == 0)
            {
                if (index == 0)
                {
                    carried = list.GetLeadingTrivia();
                }

                continue;
            }

            var replaced = new List<AttributeListSyntax>();
            if (list.Attributes.Count == 1)
            {
                var ownLine = list.GetTrailingTrivia().Any(SyntaxKind.EndOfLineTrivia);
                var indentation = ownLine ? Indentation(list.GetLeadingTrivia()) : SyntaxFactory.TriviaList();
                replaced.Add(list.WithAttributes(SyntaxFactory.SingletonSeparatedList(attributes[0])));
                foreach (var attribute in attributes.Skip(1))
                {
                    replaced.Add(SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(attribute))
                        .WithLeadingTrivia(indentation)
                        .WithTrailingTrivia(list.GetTrailingTrivia()));
                }
            }
            else
            {
                var separators = list.Attributes.GetSeparators()
                    .Concat(Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space), attributes.Count))
                    .Take(attributes.Count - 1);
                replaced.Add(list.WithAttributes(SyntaxFactory.SeparatedList(attributes, separators)));
            }

            if (carried is { } trivia)
            {
                replaced[0] = replaced[0].WithLeadingTrivia(trivia);
                carried = null;
            }

            written.AddRange(replaced);
        }

        return SyntaxFactory.List(written);
    }

    private static SyntaxTriviaList Indentation(SyntaxTriviaList leading)
    {
        var last = leading.LastOrDefault();
        return last.IsKind(SyntaxKind.WhitespaceTrivia) ? SyntaxFactory.TriviaList(last) : SyntaxFactory.TriviaList();
    }

    private static bool VerifyTestResolves(SemanticModel model, int position)
    {
        var found = model.LookupNamespacesAndTypes(position, name: "VerifyTestAttribute");
        return found.Length == 1 && found[0].ToDisplayString() == VerifyTestAttribute;
    }

    /// <summary>
    /// True when a name in the file outside the attributes the fix rewrites binds, through a using directive, to a type
    /// or an extension method of the map's namespace.
    /// </summary>
    private static bool BindsToNamespace(SyntaxNode root, SemanticModel model, IAttributeMap map, HashSet<AttributeSyntax> rewritten, CancellationToken token)
    {
        foreach (var name in root.DescendantNodes(node => node is not UsingDirectiveSyntax).OfType<SimpleNameSyntax>())
        {
            var info = model.GetSymbolInfo(name, token);
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (symbol is IMethodSymbol { ReducedFrom: { } extension })
            {
                if (InNamespace(extension.ContainingType, map.Namespace))
                {
                    return true;
                }

                continue;
            }

            if (Qualified(name))
            {
                continue;
            }

            var type = symbol switch
            {
                IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.ContainingType,
                INamedTypeSymbol named => named,
                _ => null,
            };
            if (type is null || type.ContainingType is not null || !InNamespace(type, map.Namespace))
            {
                continue;
            }

            if (name.Parent is AttributeSyntax attribute && (rewritten.Contains(attribute) || map.HasSameNameInVerificationGlue(type)))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool InNamespace(INamedTypeSymbol type, string name) => type.ContainingNamespace?.ToDisplayString() == name;

    private static bool Qualified(SimpleNameSyntax name) => name.Parent switch
    {
        QualifiedNameSyntax qualified => qualified.Right == name,
        MemberAccessExpressionSyntax access => access.Name == name,
        AliasQualifiedNameSyntax alias => alias.Name == name,
        MemberBindingExpressionSyntax => true,
        _ => false,
    };

    private static bool IsNamespaceUsing(UsingDirectiveSyntax directive, string name) =>
        directive.Alias is null &&
        directive.StaticKeyword.RawKind == 0 &&
        directive.GlobalKeyword.RawKind == 0 &&
        directive.Name?.ToString().Replace("global::", "") == name;

    private static CompilationUnitSyntax RemoveUsings(CompilationUnitSyntax root, string name)
    {
        var directives = root.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .OfType<UsingDirectiveSyntax>()
            .Where(directive => IsNamespaceUsing(directive, name))
            .ToList();
        foreach (var directive in directives)
        {
            var current = root.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                .OfType<UsingDirectiveSyntax>()
                .First(candidate => IsNamespaceUsing(candidate, name));
            var keepLeading = current.GetLeadingTrivia().Any(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia));
            root = root.RemoveNode(current, keepLeading ? SyntaxRemoveOptions.KeepLeadingTrivia : SyntaxRemoveOptions.KeepNoTrivia)!;
        }

        if (root.Usings.Count == 0 && root.Externs.Count == 0)
        {
            var first = root.GetFirstToken();
            root = root.ReplaceToken(first, first.WithLeadingTrivia(first.LeadingTrivia.SkipWhile(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))));
        }

        return root;
    }

    /// <summary>Adds <c>using VerificationGlue.Tests;</c> before the first namespace using that sorts after it.</summary>
    private static CompilationUnitSyntax AddUsing(CompilationUnitSyntax root)
    {
        var directive = SyntaxFactory.ParseCompilationUnit("using " + TestsNamespace + ";\n").Usings[0];
        var usings = root.Usings;
        if (usings.Count == 0)
        {
            return root.WithUsings(usings.Add(directive.WithTrailingTrivia(SyntaxFactory.EndOfLine("\n"), SyntaxFactory.EndOfLine("\n"))));
        }

        var index = 0;
        while (index < usings.Count && usings[index].GlobalKeyword.RawKind != 0)
        {
            index++;
        }

        while (index < usings.Count &&
               usings[index].Alias is null &&
               usings[index].StaticKeyword.RawKind == 0 &&
               string.CompareOrdinal(usings[index].Name?.ToString(), TestsNamespace) < 0)
        {
            index++;
        }

        if (index == 0)
        {
            directive = directive.WithLeadingTrivia(usings[0].GetLeadingTrivia());
            usings = usings.Replace(usings[0], usings[0].WithLeadingTrivia(SyntaxFactory.TriviaList()));
        }

        return root.WithUsings(usings.Insert(index, directive));
    }
}
