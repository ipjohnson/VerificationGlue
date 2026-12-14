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
/// property writes the attributes of the method, of its parameters and of the type that declares it. A method with an
/// attribute the map cannot rewrite gets no fix. The fix removes a class marker of the map, such as MSTest's
/// <c>[TestClass]</c>, once no other member of the class has an attribute of the framework. It adds
/// <c>using VerificationGlue.Tests;</c> when the file needs it, and removes the using directive of the framework's
/// namespace when nothing else in the file binds to it. While the namespace stays imported, a written attribute whose
/// name the namespace also has, such as NUnit's <c>[Explicit]</c>, is written as <c>[VerificationGlue.Tests.Explicit]</c>
/// so that it does not bind to both. When the fix adds the using directive of VerificationGlue.Tests, the other uses of
/// such a name are written in full as well. For a map whose <see cref="IAttributeMap.LeavesUsesOfItsTypes"/> is true,
/// such as TUnit's, so are the other names of a framework type that VerificationGlue.Tests also declares, such as
/// <c>Skip</c> in <c>Skip.Unless(...)</c>, which become <c>TUnit.Core.Skip</c>.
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
        new NUnitAttributeMap(),
        new TUnitAttributeMap(),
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

    /// <summary>
    /// <c>[RunWhen&lt;T&gt;]</c> with the shipped condition <paramref name="condition"/>, such as <c>OnLinux</c>, and the
    /// reason when there is one.
    /// </summary>
    internal static AttributeSyntax RunWhen(string condition, ExpressionSyntax? reason)
    {
        var name = SyntaxFactory.GenericName(
            SyntaxFactory.Identifier("RunWhen"),
            SyntaxFactory.TypeArgumentList(SyntaxFactory.SingletonSeparatedList<TypeSyntax>(SyntaxFactory.IdentifierName(condition))));
        return reason is null
            ? SyntaxFactory.Attribute(name)
            : SyntaxFactory.Attribute(name, SyntaxFactory.AttributeArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.AttributeArgument(reason.WithoutTrivia()))));
    }

    private static Fix? Fixable(SyntaxNode root, SemanticModel model, Diagnostic diagnostic, CancellationToken token)
    {
        if (!diagnostic.Properties.TryGetValue("Framework", out var framework) ||
            framework is null ||
            !Maps.TryGetValue(framework, out var map) ||
            root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } method)
        {
            return null;
        }

        var own = method.AttributeLists.SelectMany(list => list.Attributes).ToList();
        var parameters = method.ParameterList.Parameters.SelectMany(parameter => parameter.AttributeLists.SelectMany(list => list.Attributes)).ToList();
        if (map.Rewrite(method, [.. own, .. parameters], model, token) is not { } replacements ||
            replacements.Skip(own.Count).Any(replacement => replacement.Count != 1))
        {
            return null;
        }

        var replacement = new Dictionary<AttributeSyntax, IReadOnlyList<AttributeSyntax>>();
        for (var index = 0; index < own.Count; index++)
        {
            replacement[own[index]] = replacements[index];
        }

        var parameterList = method.ParameterList.ReplaceNodes(
            parameters,
            (original, _) => replacements[own.Count + parameters.IndexOf(original)][0]);

        var type = method.Parent as TypeDeclarationSyntax;
        var typeAttributes = type?.AttributeLists.SelectMany(list => list.Attributes).ToList() ?? [];
        SyntaxList<AttributeListSyntax>? typeLists = null;
        if (typeAttributes.Count > 0)
        {
            if (map.RewriteType(typeAttributes, model, token) is not { } typeReplacements)
            {
                return null;
            }

            if (typeReplacements.Select((written, index) => written.Count != 1 || written[0] != typeAttributes[index]).Any(changed => changed))
            {
                var typeReplacement = new Dictionary<AttributeSyntax, IReadOnlyList<AttributeSyntax>>();
                for (var index = 0; index < typeAttributes.Count; index++)
                {
                    typeReplacement[typeAttributes[index]] = typeReplacements[index];
                }

                typeLists = Layout(type!.AttributeLists, typeReplacement);
            }
        }

        return new Fix(method, map, Layout(method.AttributeLists, replacement), parameterList, typeLists is null ? null : type, typeLists ?? default);
    }

    private static async Task<Document> Rewrite(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken token)
    {
        var root = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync(token).ConfigureAwait(false))!;
        var model = (await document.GetSemanticModelAsync(token).ConfigureAwait(false))!;
        var fixes = new Dictionary<MethodDeclarationSyntax, Fix>();
        var types = new Dictionary<TypeDeclarationSyntax, Fix>();
        foreach (var diagnostic in diagnostics)
        {
            if (Fixable(root, model, diagnostic, token) is { } fix)
            {
                fixes[fix.Method] = fix;
                if (fix.Type is not null)
                {
                    types[fix.Type] = fix;
                }
            }
        }

        if (fixes.Count == 0)
        {
            return document;
        }

        var addUsing = fixes.Keys.Any(method => !VerifyTestResolves(model, method.SpanStart));
        var rewritten = new HashSet<AttributeSyntax>(fixes.Keys
            .SelectMany(method => method.AttributeLists.Concat(method.ParameterList.Parameters.SelectMany(parameter => parameter.AttributeLists)))
            .Concat(types.Keys.SelectMany(type => type.AttributeLists))
            .SelectMany(list => list.Attributes));
        var classes = WithoutClassMarkers(root, model, fixes.ToDictionary(fix => fix.Key, fix => fix.Value.Map), rewritten, token);
        var maps = fixes.Values.Select(fix => fix.Map).Distinct().ToList();
        var unused = maps.Where(map => !BindsToNamespace(root, model, map, rewritten, token)).ToList();
        var imported = maps.Where(map => !unused.Contains(map) || HasGlobalUsing(model.Compilation, map.Namespace)).ToList();

        var writtenLists = new HashSet<AttributeListSyntax>(fixes.Keys
            .SelectMany(method => method.AttributeLists.Concat(method.ParameterList.Parameters.SelectMany(parameter => parameter.AttributeLists)))
            .Concat(types.Keys.Concat(classes.Keys).SelectMany(type => type.AttributeLists)));
        var others = addUsing ? Shadowed(root, model, imported, rewritten, writtenLists, token) : new Dictionary<SyntaxNode, string>();

        root = root.ReplaceNodes(
            fixes.Keys.Cast<SyntaxNode>().Concat(types.Keys).Concat(classes.Keys.Where(type => !types.ContainsKey(type))).Concat(others.Keys),
            (original, current) => original switch
            {
                MethodDeclarationSyntax method => Apply(fixes[method], (MethodDeclarationSyntax)current, imported, model.Compilation),
                TypeDeclarationSyntax type when types.ContainsKey(type) => WithAttributeLists((TypeDeclarationSyntax)current, type, types[type], imported, model.Compilation),
                TypeDeclarationSyntax type when classes[type].Count == 0 => ((TypeDeclarationSyntax)current).WithAttributeLists(default).WithLeadingTrivia(original.GetLeadingTrivia()),
                TypeDeclarationSyntax type => ((TypeDeclarationSyntax)current).WithAttributeLists(classes[type]),
                AttributeSyntax attribute => ((AttributeSyntax)current).WithName(InFull(others[attribute], (SimpleNameSyntax)((AttributeSyntax)current).Name)),
                SimpleNameSyntax name => InFull(others[name], (SimpleNameSyntax)current),
                _ => current,
            });
        if (addUsing)
        {
            root = AddUsing(root);
        }

        foreach (var map in unused)
        {
            root = RemoveUsings(root, map.Namespace);
        }

        return document.WithSyntaxRoot(root);
    }

    /// <summary>
    /// The method with its written attributes. While the framework's namespace stays imported, an attribute whose
    /// name is also an attribute of that namespace is written with <c>VerificationGlue.Tests.</c> before it.
    /// </summary>
    private static MethodDeclarationSyntax Apply(Fix fix, MethodDeclarationSyntax current, List<IAttributeMap> imported, Compilation compilation)
    {
        var method = current.WithAttributeLists(fix.Lists).WithParameterList(fix.Parameters);
        if (!imported.Contains(fix.Map))
        {
            return method;
        }

        var attributes = method.AttributeLists.Concat(method.ParameterList.Parameters.SelectMany(parameter => parameter.AttributeLists)).SelectMany(list => list.Attributes);
        return method.ReplaceNodes(attributes, (_, attribute) => Qualify(attribute, fix.Map, compilation));
    }

    private static AttributeSyntax Qualify(AttributeSyntax attribute, IAttributeMap map, Compilation compilation)
    {
        if (attribute.Name is not IdentifierNameSyntax { Identifier.ValueText: var name } ||
            compilation.GetTypeByMetadataName(map.Namespace + "." + name + "Attribute") is null ||
            compilation.GetTypeByMetadataName(TestsNamespace + "." + name + "Attribute") is null)
        {
            return attribute;
        }

        return attribute.WithName(SyntaxFactory.ParseName(TestsNamespace + "." + name).WithTriviaFrom(attribute.Name));
    }

    /// <summary>
    /// The attributes outside the rewritten ones whose name would bind to both the framework and VerificationGlue.Tests
    /// once the fix adds <c>using VerificationGlue.Tests;</c> and the framework's namespace stays imported, such as
    /// NUnit's <c>[Retry]</c> on a test the map cannot rewrite, with the namespace to write each in full. That is the
    /// namespace of VerificationGlue.Tests when <see cref="IAttributeMap.HasSameNameInVerificationGlue"/> says that its
    /// attribute replaces the framework's, and the framework's otherwise. For a map whose
    /// <see cref="IAttributeMap.LeavesUsesOfItsTypes"/> is true, it holds the other names of such a type outside
    /// <paramref name="writtenLists"/> as well, such as TUnit's <c>Skip</c> in <c>Skip.Unless(...)</c>, with the
    /// framework's namespace.
    /// </summary>
    private static Dictionary<SyntaxNode, string> Shadowed(
        SyntaxNode root,
        SemanticModel model,
        List<IAttributeMap> imported,
        HashSet<AttributeSyntax> rewritten,
        HashSet<AttributeListSyntax> writtenLists,
        CancellationToken token)
    {
        var shadowed = new Dictionary<SyntaxNode, string>();
        foreach (var attribute in root.DescendantNodes().OfType<AttributeSyntax>())
        {
            if (rewritten.Contains(attribute) ||
                attribute.Name is not IdentifierNameSyntax ||
                AttributeClass(attribute, model, token) is not { ContainingType: null } type ||
                imported.FirstOrDefault(map => InNamespace(type, map.Namespace)) is not { } map ||
                !InVerificationGlue(model.Compilation, type))
            {
                continue;
            }

            shadowed[attribute] = map.HasSameNameInVerificationGlue(type) ? TestsNamespace : map.Namespace;
        }

        var leaving = imported.Where(map => map.LeavesUsesOfItsTypes).ToList();
        if (leaving.Count == 0)
        {
            return shadowed;
        }

        foreach (var name in root.DescendantNodes(node => node is not UsingDirectiveSyntax).OfType<SimpleNameSyntax>())
        {
            if (name.Parent is AttributeSyntax || Qualified(name))
            {
                continue;
            }

            var info = model.GetSymbolInfo(name, token);
            if ((info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is not INamedTypeSymbol { ContainingType: null } type ||
                name.Identifier.ValueText != type.Name ||
                leaving.FirstOrDefault(map => InNamespace(type, map.Namespace)) is not { } map ||
                !InVerificationGlue(model.Compilation, type) ||
                name.Ancestors().OfType<AttributeListSyntax>().Any(writtenLists.Contains))
            {
                continue;
            }

            shadowed[name] = map.Namespace;
        }

        return shadowed;
    }

    /// <summary>True when VerificationGlue.Tests declares a public type with the metadata name of <paramref name="type"/>.</summary>
    private static bool InVerificationGlue(Compilation compilation, INamedTypeSymbol type) =>
        compilation.GetTypeByMetadataName(TestsNamespace + "." + type.MetadataName) is { DeclaredAccessibility: Accessibility.Public };

    private static QualifiedNameSyntax InFull(string space, SimpleNameSyntax name) =>
        SyntaxFactory.QualifiedName(SyntaxFactory.ParseName(space), name.WithoutTrivia()).WithTriviaFrom(name);

    /// <summary>
    /// The type with its written attribute lists, qualified as <see cref="Apply"/> qualifies the method's. When none is
    /// left, the type keeps the leading trivia of the first.
    /// </summary>
    private static TypeDeclarationSyntax WithAttributeLists(
        TypeDeclarationSyntax current, TypeDeclarationSyntax original, Fix fix, List<IAttributeMap> imported, Compilation compilation)
    {
        var lists = fix.TypeLists;
        if (imported.Contains(fix.Map))
        {
            lists = SyntaxFactory.List(lists.Select(list => list.ReplaceNodes(list.Attributes, (_, attribute) => Qualify(attribute, fix.Map, compilation))));
        }

        var type = current.WithAttributeLists(lists);
        return lists.Count == 0 ? type.WithLeadingTrivia(original.AttributeLists[0].GetLeadingTrivia()) : type;
    }

    private static bool HasGlobalUsing(Compilation compilation, string name) =>
        compilation.SyntaxTrees.Any(tree => tree.GetCompilationUnitRoot().Usings.Any(directive =>
            directive.GlobalKeyword.RawKind != 0 &&
            directive.Alias is null &&
            directive.StaticKeyword.RawKind == 0 &&
            directive.Name?.ToString().Replace("global::", "") == name));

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

            if (Qualified(name) || InDroppedArguments(name, model, map, rewritten, token))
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

    /// <summary>True for a name in the arguments of a rewritten attribute whose arguments the map does not write.</summary>
    private static bool InDroppedArguments(SimpleNameSyntax name, SemanticModel model, IAttributeMap map, HashSet<AttributeSyntax> rewritten, CancellationToken token) =>
        name.FirstAncestorOrSelf<AttributeArgumentSyntax>()?.Parent?.Parent is AttributeSyntax attribute &&
        rewritten.Contains(attribute) &&
        AttributeClass(attribute, model, token) is { } type &&
        map.DropsArguments(type);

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

    /// <summary>
    /// The written attribute lists of a method and its parameters, and of the type that declares it when they change.
    /// </summary>
    private sealed class Fix(
        MethodDeclarationSyntax method,
        IAttributeMap map,
        SyntaxList<AttributeListSyntax> lists,
        ParameterListSyntax parameters,
        TypeDeclarationSyntax? type,
        SyntaxList<AttributeListSyntax> typeLists)
    {
        public MethodDeclarationSyntax Method { get; } = method;

        public IAttributeMap Map { get; } = map;

        public SyntaxList<AttributeListSyntax> Lists { get; } = lists;

        public ParameterListSyntax Parameters { get; } = parameters;

        public TypeDeclarationSyntax? Type { get; } = type;

        public SyntaxList<AttributeListSyntax> TypeLists { get; } = typeLists;
    }
}
