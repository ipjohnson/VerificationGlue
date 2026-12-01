using System;
using System.Collections.Immutable;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Tests.AspNetCore.Generator;

/// <summary>
/// Makes each partial class marked <c>[WebAppEntry("App")]</c>, <c>[WebAppEntry&lt;TApp&gt;]</c> or
/// <c>[WebAppEntry]</c> implement <c>IWebAppEntry</c> for the referenced app assembly it names, and
/// reports VGA0001, VGA0002 and VGA0004.
/// </summary>
/// <remarks>
/// The entry point is read from the app's reference alone, in a stage whose input is that reference
/// and the set of names the attributes ask for. An edit to the test project changes neither, so the
/// stage does not run again. <c>[WebAppEntry]</c> without a name asks for every referenced assembly
/// that has a method named like an entry point.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class EntryGenerator : IIncrementalGenerator
{
    public const string EntriesStep = "Entries";
    public const string TypedEntriesStep = "TypedEntries";
    public const string AppsStep = "Apps";

    private const string WebAppEntryAttribute = "VerificationGlue.Tests.AspNetCore.WebAppEntryAttribute";
    private const string GenericWebAppEntryAttribute = "VerificationGlue.Tests.AspNetCore.WebAppEntryAttribute`1";

    /// <summary>
    /// VGA0001 and VGA0004 do not list these assemblies, or those whose names start with one of them and
    /// a dot, and <c>[WebAppEntry]</c> without a name does not pick them, because they are never an app.
    /// </summary>
    private static readonly string[] Unlisted = ["System", "Microsoft", "mscorlib", "netstandard", "WindowsBase", "VerificationGlue"];

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var named = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                WebAppEntryAttribute,
                static (node, _) => node is ClassDeclarationSyntax,
                static (syntax, _) => Entry((INamedTypeSymbol)syntax.TargetSymbol, (ClassDeclarationSyntax)syntax.TargetNode, syntax.Attributes[0], syntax.SemanticModel.Compilation.Assembly))
            .WithTrackingName(EntriesStep)
            .Where(static entry => entry is not null)
            .Select(static (entry, _) => entry!);

        var typed = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenericWebAppEntryAttribute,
                static (node, _) => node is ClassDeclarationSyntax,
                static (syntax, _) => Entry((INamedTypeSymbol)syntax.TargetSymbol, (ClassDeclarationSyntax)syntax.TargetNode, syntax.Attributes[0], syntax.SemanticModel.Compilation.Assembly))
            .WithTrackingName(TypedEntriesStep)
            .Where(static entry => entry is not null)
            .Select(static (entry, _) => entry!);

        var wanted = named.Collect()
            .Combine(typed.Collect())
            .Select(static (pair, _) => Wanted(pair.Left.AddRange(pair.Right)));

        var references = context.MetadataReferencesProvider
            .Select(static (reference, _) =>
            {
                var (name, hasEntryPointName) = EntryPointReader.Identify(reference);
                return (Name: name, HasEntryPointName: hasEntryPointName, Reference: reference);
            });

        var apps = references
            .Combine(wanted)
            .Where(static pair => pair.Left.Name is { } name
                && (pair.Right.Names.Contains(name) || (pair.Right.FindOne && pair.Left.HasEntryPointName && IsListed(name))))
            .Select(static (pair, _) => EntryPointReader.Read(pair.Left.Name!, pair.Left.Reference))
            .WithTrackingName(AppsStep)
            .Collect();

        var referenced = references
            .Select(static (pair, _) => pair.Name)
            .Collect()
            .Select(static (names, _) => new ReferencedAssemblies(names
                .OfType<string>()
                .Where(IsListed)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray()));

        // The lookup runs on each edit, but its result only changes with the target framework.
        var hasUnsafeAccessorType = context.CompilationProvider
            .Select(static (compilation, _) => compilation.GetTypeByMetadataName(EntryEmitter.UnsafeAccessorTypeAttribute) is not null);

        var shared = apps.Combine(referenced).Combine(hasUnsafeAccessorType);
        context.RegisterSourceOutput(named.Combine(shared), static (output, input) => Write(output, input.Left, input.Right.Left.Left, input.Right.Left.Right, input.Right.Right));
        context.RegisterSourceOutput(typed.Combine(shared), static (output, input) => Write(output, input.Left, input.Right.Left.Left, input.Right.Left.Right, input.Right.Right));
    }

    private static void Write(SourceProductionContext output, EntryClassModel entry, ImmutableArray<AppModel> found, ReferencedAssemblies referenced, bool unsafeAccessorType)
    {
        if (entry.Problem is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.InvalidEntryClass, entry.ClassLocation.ToLocation(), entry.Name, entry.Problem));
            return;
        }

        if (entry.AssemblyName is null)
        {
            var candidates = found
                .Where(app => app.EntryPoint is not null && IsListed(app.AssemblyName))
                .GroupBy(app => app.AssemblyName, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(app => app.AssemblyName, StringComparer.Ordinal)
                .ToList();
            if (candidates.Count != 1)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.NoSingleApp,
                    entry.AttributeLocation.ToLocation(),
                    candidates.Count == 0 ? NoApp(referenced) : "the project references more than one assembly with an entry point: " + string.Join(", ", candidates.Select(app => app.AssemblyName))));
                return;
            }

            output.AddSource(EntryEmitter.HintName(entry), EntryEmitter.Emit(entry with { AssemblyName = candidates[0].AssemblyName }, candidates[0].EntryPoint!, unsafeAccessorType));
            return;
        }

        var app = entry.AppProblem is null ? found.FirstOrDefault(candidate => candidate.AssemblyName == entry.AssemblyName) : null;
        if (app?.EntryPoint is null)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.EntryPointNotFound,
                entry.AttributeLocation.ToLocation(),
                entry.AssemblyName,
                entry.AppProblem ?? app?.Problem ?? NotReferenced(referenced)));
            return;
        }

        output.AddSource(EntryEmitter.HintName(entry), EntryEmitter.Emit(entry, app.EntryPoint, unsafeAccessorType));
    }

    /// <summary>
    /// The class that <paramref name="attribute"/> marks, with the app it names: by assembly name, by a
    /// type the app declares, or none. Null for a type argument the compiler cannot bind, which the
    /// compiler reports.
    /// </summary>
    private static EntryClassModel? Entry(INamedTypeSymbol type, ClassDeclarationSyntax declaration, AttributeData attribute, IAssemblySymbol testAssembly)
    {
        string? assemblyName;
        string? appProblem = null;
        if (attribute.AttributeClass is { IsGenericType: true } generic)
        {
            var app = generic.TypeArguments[0];
            while (app is IArrayTypeSymbol array)
            {
                app = array.ElementType;
            }

            if (app.TypeKind == TypeKind.Error || app.ContainingAssembly is null)
            {
                return null;
            }

            assemblyName = app.ContainingAssembly.Name;
            if (SymbolEqualityComparer.Default.Equals(app.ContainingAssembly, testAssembly))
            {
                appProblem = $"it is the test project itself, which declares '{app.ToDisplayString()}'. Name a type that the app declares";
            }
        }
        else
        {
            assemblyName = attribute.ConstructorArguments.Length == 0 ? null
                : attribute.ConstructorArguments[0].Value as string ?? "";
        }

        string? problem = !declaration.Modifiers.Any(SyntaxKind.PartialKeyword) ? "is not partial"
            : type.IsGenericType ? "is generic"
            : type.ContainingType is { } outer ? $"is nested in '{outer.ToDisplayString()}'"
            : attribute.AttributeClass is { IsGenericType: true } && type.GetAttributes().Any(other => other.AttributeClass?.ToDisplayString() == WebAppEntryAttribute)
                ? $"has both [WebAppEntry<{attribute.AttributeClass.TypeArguments[0].ToDisplayString()}>] and [WebAppEntry]"
            : null;
        var attributeLocation = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? declaration.Identifier.GetLocation();
        return new EntryClassModel(
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            type.Name,
            assemblyName,
            problem,
            LocationModel.From(declaration.Identifier.GetLocation()),
            LocationModel.From(attributeLocation),
            appProblem);
    }

    private static WantedApps Wanted(ImmutableArray<EntryClassModel> entries) =>
        new(
            new EquatableArray<string>(entries
                .Where(entry => entry.Problem is null && entry.AppProblem is null && entry.AssemblyName is not null)
                .Select(entry => entry.AssemblyName!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray()),
            entries.Any(entry => entry.Problem is null && entry.AssemblyName is null));

    private static bool IsListed(string name) =>
        !Unlisted.Any(unlisted => name == unlisted || name.StartsWith(unlisted + ".", StringComparison.Ordinal));

    private static string NotReferenced(ReferencedAssemblies referenced) =>
        referenced.Names.Count == 0
            ? "the project does not reference it. It references no assembly outside .NET and VerificationGlue"
            : "the project does not reference it. It references these assemblies outside .NET and VerificationGlue: " + string.Join(", ", referenced.Names);

    private static string NoApp(ReferencedAssemblies referenced) =>
        referenced.Names.Count == 0
            ? "the project references no assembly outside .NET and VerificationGlue"
            : "the project references no assembly with an entry point. It references these assemblies outside .NET and VerificationGlue: " + string.Join(", ", referenced.Names);
}
