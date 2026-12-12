using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The generator of <c>VerificationGlue.Data</c>. It writes a plan for each type that a <c>Generate.A&lt;T&gt;()</c>,
/// <c>Many&lt;T&gt;</c>, <c>Populate&lt;T&gt;</c>, <c>EachInvalid&lt;T&gt;</c> or <c>Pairwise&lt;T&gt;</c> call, the first parameter of an
/// <c>[InvalidData]</c> test of VerificationGlue.Tests or <c>[assembly: GenerateType(typeof(T))]</c> names, and
/// for each type those plans reach, and registers each in <c>Plans&lt;T&gt;</c> from a module initializer. A call in
/// a generic method, whose type is a type parameter, names no type. A class or struct that a
/// <c>[JsonSerializable(typeof(T))]</c> of a <c>JsonSerializerContext</c> in the compilation lists also gets a plan.
/// Each <c>[Generate]</c> parameter gets a plan of its own, made from its type, its name and its attributes, which the
/// registration adds to <c>ParameterPlans</c> under the key of <see cref="PlanReader.ParameterKey"/>.
/// The registration class of the file calls the registration of each reference with <c>[assembly: GeneratedData]</c>
/// first, and the file writes its own plan for each type that two such references both have a plan for, as
/// <see cref="Registrations"/> reads them. It then puts each class of the compilation with <c>[LanguagePack]</c> in
/// <c>Locales</c>, so an assembly with only a language pack gets a registration too, and last makes the profile of
/// <c>[assembly: GenerateProfile]</c> the default, so an assembly with only that attribute gets one as well.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class PlanGenerator : IIncrementalGenerator
{
    public const string CallsStep = "Calls";
    public const string InvalidDataStep = "InvalidData";
    public const string TypesStep = "Types";
    public const string HandPlansStep = "HandPlans";
    public const string ParametersStep = "Parameters";
    public const string SerializableStep = "Serializable";
    public const string PlansStep = "Plans";
    public const string AssemblyStep = "Assembly";
    public const string PacksStep = "Packs";

    private const string GenerateClass = "VerificationGlue.Data.Generate";
    private const string GenerateTypeAttribute = "VerificationGlue.Data.GenerateTypeAttribute";
    internal const string GenerateAttribute = "VerificationGlue.Data.GenerateAttribute";
    private const string GeneratePlanClass = "VerificationGlue.Data.GeneratePlan<T>";
    internal const string InvalidDataAttribute = "VerificationGlue.Tests.InvalidDataAttribute";
    private const string InvalidCaseClass = "VerificationGlue.Data.InvalidCase<T>";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var calls = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => IsCall(node), static (syntax, token) => ReadCall(syntax, token))
            .Where(static set => set is not null)
            .Select(static (set, _) => set!)
            .WithTrackingName(CallsStep);

        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(GenerateTypeAttribute, static (node, _) => node is CompilationUnitSyntax, static (syntax, _) => ReadAttributes(syntax, objectsOnly: false))
            .SelectMany(static (sets, _) => sets)
            .WithTrackingName(TypesStep);

        var serializable = context.SyntaxProvider
            .ForAttributeWithMetadataName(JsonContracts.SerializableAttribute, static (node, _) => node is ClassDeclarationSyntax, static (syntax, _) => ReadAttributes(syntax, objectsOnly: true))
            .SelectMany(static (sets, _) => sets)
            .WithTrackingName(SerializableStep);

        var invalidData = context.SyntaxProvider
            .ForAttributeWithMetadataName(InvalidDataAttribute, static (node, _) => node is MethodDeclarationSyntax, static (syntax, _) => ReadInvalidData(syntax))
            .Where(static set => set is not null)
            .Select(static (set, _) => set!)
            .WithTrackingName(InvalidDataStep);

        var parameters = context.SyntaxProvider
            .ForAttributeWithMetadataName(GenerateAttribute, static (node, _) => node is ParameterSyntax, static (syntax, _) => ReadParameter(syntax))
            .Where(static set => set is not null)
            .Select(static (set, _) => set!)
            .WithTrackingName(ParametersStep);

        var handPlans = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => node is ClassDeclarationSyntax { BaseList: not null }, static (syntax, token) => ReadHandPlan(syntax, token))
            .Where(static key => key is not null)
            .Select(static (key, _) => key!)
            .WithTrackingName(HandPlansStep);

        var packs = context.SyntaxProvider
            .ForAttributeWithMetadataName(LanguagePacks.LanguagePackAttribute, static (node, _) => node is ClassDeclarationSyntax, static (syntax, _) => ReadPack(syntax))
            .Where(static pack => pack is not null)
            .Select(static (pack, _) => pack!)
            .Collect()
            .Select(static (all, _) => all.OrderBy(pack => pack.TypeName, StringComparer.Ordinal).ToEquatable())
            .WithTrackingName(PacksStep);

        var assembly = context.CompilationProvider
            .Select(static (compilation, token) => Registrations.Read(compilation, token))
            .WithTrackingName(AssemblyStep);

        var plans = calls.Collect()
            .Combine(types.Collect())
            .Combine(serializable.Collect())
            .Combine(handPlans.Collect())
            .Combine(assembly)
            .Combine(parameters.Collect())
            .Combine(invalidData.Collect())
            .Select(static (all, _) => PlanMerger.Merge(
                all.Left.Left.Left.Left.Left.Left
                    .Concat(all.Left.Left.Left.Left.Left.Right)
                    .Concat(all.Left.Left.Left.Left.Right)
                    .Concat(all.Left.Left.Right.Conflicts)
                    .Concat(all.Left.Right)
                    .Concat(all.Right),
                all.Left.Left.Left.Right))
            .WithTrackingName(PlansStep);

        context.RegisterSourceOutput(plans.Combine(assembly).Combine(packs), static (output, all) =>
        {
            var ((file, data), languages) = all;
            if (file.Types.Count > 0 || file.Parameters.Count > 0 || data.References.Count > 0 || languages.Count > 0 || data.Profile is not null)
            {
                output.AddSource(PlanEmitter.HintName, PlanEmitter.Emit(file, data, languages));
            }
        });
    }

    /// <summary>The pack of a class with <c>[LanguagePack]</c>, or null when <see cref="LanguagePackAnalyzer"/> reports it.</summary>
    private static LanguagePack? ReadPack(GeneratorAttributeSyntaxContext syntax) =>
        syntax.TargetSymbol is INamedTypeSymbol type && syntax.Attributes.Length == 1
            ? LanguagePacks.Read(type, syntax.Attributes[0], syntax.SemanticModel.Compilation)
            : null;

    private static bool IsCall(SyntaxNode node) =>
        node is InvocationExpressionSyntax invocation &&
        (invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            SimpleNameSyntax name => name.Identifier.ValueText,
            _ => null,
        }) is "A" or "Many" or "Populate" or "EachInvalid" or "Pairwise";

    private static PlanSet? ReadCall(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        if (syntax.SemanticModel.GetSymbolInfo(syntax.Node, token).Symbol is not IMethodSymbol { TypeArguments.Length: 1 } method ||
            method.ContainingType.ToDisplayString() != GenerateClass)
        {
            return null;
        }

        return PlanReader.Read(method.TypeArguments[0], syntax.SemanticModel.Compilation);
    }

    /// <summary>The plan of the cases of an <c>[InvalidData]</c> test, or null when its first parameter names no type.</summary>
    private static PlanSet? ReadInvalidData(GeneratorAttributeSyntaxContext syntax) =>
        syntax.TargetSymbol is IMethodSymbol method && InvalidDataType(method) is { } type
            ? PlanReader.Read(type, syntax.SemanticModel.Compilation)
            : null;

    /// <summary>
    /// The <c>T</c> of the cases of an <c>[InvalidData]</c> test: the <c>T</c> of a first parameter of type
    /// <c>InvalidCase&lt;T&gt;</c>, or else the type of the first parameter. Null when it has none or the type is a type parameter.
    /// </summary>
    internal static ITypeSymbol? InvalidDataType(IMethodSymbol method)
    {
        if (method.Parameters.Length == 0)
        {
            return null;
        }

        var type = method.Parameters[0].Type;
        if (type is INamedTypeSymbol { IsGenericType: true } generic && generic.ConstructedFrom.ToDisplayString() == InvalidCaseClass)
        {
            type = generic.TypeArguments[0];
        }

        return type is ITypeParameterSymbol ? null : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
    }

    /// <summary>The plan of a <c>[Generate]</c> parameter of a method or constructor, or null when it has none.</summary>
    private static PlanSet? ReadParameter(GeneratorAttributeSyntaxContext syntax)
    {
        if (syntax.TargetSymbol is not IParameterSymbol { ContainingSymbol: IMethodSymbol } parameter)
        {
            return null;
        }

        return PlanReader.ReadParameter(parameter, PlanReader.ParameterKey(parameter), As(syntax.Attributes[0]), syntax.SemanticModel.Compilation);
    }

    /// <summary>The <c>As</c> of a <c>[Generate]</c>, or null.</summary>
    internal static string? As(AttributeData attribute)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "As")
            {
                return argument.Value.Value as string;
            }
        }

        return null;
    }

    /// <summary>The plans of the types that the attributes name. With <paramref name="objectsOnly"/>, a type that is not a class or struct the generated file can construct, or an interface or abstract class, is skipped.</summary>
    private static EquatableArray<PlanSet> ReadAttributes(GeneratorAttributeSyntaxContext syntax, bool objectsOnly)
    {
        var sets = new List<PlanSet>();
        foreach (var attribute in syntax.Attributes)
        {
            if (attribute.ConstructorArguments.Length == 1 &&
                attribute.ConstructorArguments[0] is { Kind: TypedConstantKind.Type, Value: ITypeSymbol type } &&
                PlanReader.Read(type, syntax.SemanticModel.Compilation, objectsOnly) is { } set)
            {
                sets.Add(set);
            }
        }

        return sets.ToEquatable();
    }

    /// <summary>The key of <c>T</c> when the class derives from <c>GeneratePlan&lt;T&gt;</c>, or null.</summary>
    private static string? ReadHandPlan(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        if (syntax.SemanticModel.GetDeclaredSymbol(syntax.Node, token) is not INamedTypeSymbol type)
        {
            return null;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.ToDisplayString() == GeneratePlanClass)
            {
                return TypeNames.Name(current.TypeArguments[0]);
            }
        }

        return null;
    }
}
