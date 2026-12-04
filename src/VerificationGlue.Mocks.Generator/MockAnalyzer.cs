using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using VerificationGlue.Shared;

namespace VerificationGlue.Mocks.Generator;

/// <summary>
/// Reports VGM0001 to VGM0008 at the code that causes them: the place that names a type to mock, a
/// misplaced <c>Arg</c> matcher, a setup on a value that no mock call returned, a check that no mock
/// call follows, a setup or check on a member a class mock does not override, or constructor
/// arguments that no constructor takes.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MockAnalyzer : DiagnosticAnalyzer
{
    private const string OpenGenericReason = "it is an open generic type. Name a closed type, such as typeof(IRepository<Order>)";

    private static readonly SymbolDisplayFormat MessageFormat = SymbolDisplayFormat.CSharpErrorMessageFormat;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        MockDiagnostics.TypeCannotBeMocked,
        MockDiagnostics.MatcherWithoutPosition,
        MockDiagnostics.MatcherInTypedSurface,
        MockDiagnostics.MemberCannotBeMocked,
        MockDiagnostics.TypeNotDiscovered,
        MockDiagnostics.SetupWithoutMockCall,
        MockDiagnostics.CheckWithoutMockCall,
        MockDiagnostics.SetupOnNonVirtual,
        MockDiagnostics.CheckOnNonVirtual,
        MockDiagnostics.NoConstructorFits,
        MockDiagnostics.ArgumentsForInterface,
        MockDiagnostics.BeyondRecursionDepth);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var depth = RecursiveMocks.ReadDepth(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            var hostAttributes = MockDiscovery.ReadMockAttributes(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            var state = new CompilationState(start.Compilation, depth, hostAttributes);
            start.RegisterOperationAction(operation => AnalyzeInvocation(operation, state), OperationKind.Invocation);
            start.RegisterSyntaxNodeAction(node => AnalyzeAttribute(node, state), SyntaxKind.Attribute);
            start.RegisterCompilationEndAction(end =>
            {
                state.ReportUndiscovered(end);
                state.ReportBeyondDepth(end);
            });
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, CompilationState state)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (MockDiscovery.IsMockOf(method))
        {
            var type = method.TypeArguments[0];
            if (type is ITypeParameterSymbol { DeclaringMethod: { } helper } parameter)
            {
                state.OpenSites.Add(new OpenSite(helper.OriginalDefinition, parameter.Ordinal, parameter.Name, invocation.Syntax.GetLocation()));
            }
            else
            {
                state.Discover(type, invocation.Syntax.GetLocation(), context.ReportDiagnostic);
                if (ConstructorArguments(invocation) is { } arguments)
                {
                    CheckConstructorArguments(type, arguments, invocation.Syntax.GetLocation(), state.Compilation, context.ReportDiagnostic);
                }
            }
        }
        else if (MockDiscovery.IsMockOfSeveral(method))
        {
            // Each type alone reports its own diagnostics, so the combination adds only its own refusal.
            var location = invocation.Syntax.GetLocation();
            var mockable = true;
            foreach (var type in method.TypeArguments)
            {
                mockable &= state.Discover(type, location, context.ReportDiagnostic) is { IsRefused: false };
            }

            var types = method.TypeArguments.Select(MockDiscovery.Closed).ToArray();
            if (mockable && MockModelBuilder.CombinationRefusal(types!) is { } reason)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    MockDiagnostics.TypeCannotBeMocked,
                    location,
                    string.Join(", ", types.Select(type => type!.ToDisplayString(MessageFormat))),
                    reason));
            }
        }
        else if (method.IsGenericMethod && !method.IsDefinition && method.OriginalDefinition.Locations.Any(location => location.IsInSource))
        {
            state.GenericCalls.Add(new GenericCall(method.OriginalDefinition, method.TypeArguments, invocation.Syntax.GetLocation()));
        }

        if (MockDiscovery.ArgKindOf(method) is { } kind)
        {
            if (ArgumentOf(invocation) is IArgumentOperation { Parameter: { } parameter } && MockDiscovery.IsTypedArg(parameter.Type))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    MockDiagnostics.MatcherInTypedSurface, invocation.Syntax.GetLocation(), invocation.Syntax.ToString(), TypedReplacement(invocation, kind)));
            }
            else if (!IsMockArgument(invocation))
            {
                context.ReportDiagnostic(Diagnostic.Create(MockDiagnostics.MatcherWithoutPosition, invocation.Syntax.GetLocation(), invocation.Syntax.ToString()));
            }
        }

        if (MockDiscovery.IsSetup(method) && invocation.Arguments.FirstOrDefault()?.Value is { } receiver && !IsMockCall(Unwrap(receiver)))
        {
            var nonVirtual = NonVirtualMember(Unwrap(receiver));
            context.ReportDiagnostic(Diagnostic.Create(
                nonVirtual != null ? MockDiagnostics.SetupOnNonVirtual : MockDiagnostics.SetupWithoutMockCall,
                receiver.Syntax.GetLocation(),
                nonVirtual?.ToDisplayString(MessageFormat) ?? receiver.Syntax.ToString(),
                (method.ReducedFrom ?? method).Name));
        }

        if (MockDiscovery.IsCheck(method) && !IsMockMemberOf(Outermost(invocation)))
        {
            var nonVirtual = Outermost(invocation) is var check && check.Parent is { } parent && InstanceOf(parent) == check
                ? NonVirtualMember(parent)
                : null;
            context.ReportDiagnostic(Diagnostic.Create(
                nonVirtual != null ? MockDiagnostics.CheckOnNonVirtual : MockDiagnostics.CheckWithoutMockCall,
                invocation.Syntax.GetLocation(),
                nonVirtual?.ToDisplayString(MessageFormat) ?? invocation.Syntax.ToString(),
                (method.ReducedFrom ?? method).Name));
        }
    }

    /// <summary>The member <paramref name="operation"/> calls or reads, when it is a member of a class that a class mock cannot override.</summary>
    private static ISymbol? NonVirtualMember(IOperation operation)
    {
        var (member, instance) = operation switch
        {
            IInvocationOperation invocation => ((ISymbol?)invocation.TargetMethod, invocation.Instance),
            IPropertyReferenceOperation property => (property.Property, property.Instance),
            IEventReferenceOperation @event => (@event.Event, @event.Instance),
            _ => (null, null),
        };

        return MockDiscovery.IsNonVirtualClassMember(member, instance?.Type) ? member : null;
    }

    private static IOperation? InstanceOf(IOperation operation) => operation switch
    {
        IInvocationOperation invocation => invocation.Instance,
        IPropertyReferenceOperation property => property.Instance,
        IEventReferenceOperation @event => @event.Instance,
        _ => null,
    };

    /// <summary>
    /// The constructor arguments of a <c>Mock.Of&lt;T&gt;()</c> call, each without its conversion to
    /// <see cref="object"/>, or null when the call passes an array the analyzer cannot see into.
    /// </summary>
    private static List<IOperation>? ConstructorArguments(IInvocationOperation invocation)
    {
        if (invocation.Arguments.Length == 0)
        {
            return [];
        }

        if (invocation.Arguments[invocation.Arguments.Length - 1] is not { ArgumentKind: ArgumentKind.ParamArray, Value: IArrayCreationOperation creation })
        {
            return null;
        }

        if (creation.Initializer is { } initializer)
        {
            return initializer.ElementValues.Select(Unwrap).ToList();
        }

        return creation.DimensionSizes.Length == 1 && creation.DimensionSizes[0].ConstantValue is { HasValue: true, Value: 0 } ? [] : null;
    }

    /// <summary>
    /// Reports VGM0008 when no constructor the class mock repeats could take <paramref name="arguments"/>,
    /// or when arguments are passed for an interface or a delegate. A refused class gets VGM0001 instead.
    /// </summary>
    private static void CheckConstructorArguments(ITypeSymbol type, List<IOperation> arguments, Location location, Compilation compilation, System.Action<Diagnostic> report)
    {
        if (MockDiscovery.Closed(type) is not { } named)
        {
            return;
        }

        var name = named.ToDisplayString(MessageFormat);
        if (named.TypeKind is TypeKind.Interface or TypeKind.Delegate)
        {
            if (arguments.Count > 0)
            {
                report(Diagnostic.Create(
                    MockDiagnostics.ArgumentsForInterface, location, name, named.TypeKind == TypeKind.Delegate ? "a delegate" : "an interface"));
            }

            return;
        }

        if (named.TypeKind != TypeKind.Class || compilation is not CSharpCompilation csharp)
        {
            return;
        }

        var constructors = MockModelBuilder.CallableConstructors(named, compilation).ToList();
        if (constructors.Count == 0 ||
            constructors.Any(constructor =>
                constructor.Parameters.Length == arguments.Count &&
                constructor.Parameters.Select((parameter, i) => MayFit(arguments[i], parameter.Type, csharp)).All(fits => fits)))
        {
            return;
        }

        report(Diagnostic.Create(
            MockDiagnostics.NoConstructorFits,
            location,
            name,
            string.Join(", ", arguments.Select(argument => argument.Type?.ToDisplayString(MessageFormat) ?? "null")),
            string.Join("; ", constructors.Select(constructor =>
                named.Name + "(" + string.Join(", ", constructor.Parameters.Select(p => p.Type.ToDisplayString(MessageFormat) + " " + p.Name)) + ")"))));
    }

    /// <summary>
    /// True when a value of the argument's static type could be an instance of <paramref name="parameter"/>
    /// when the code runs: the types are the same, or a reference, boxing or unboxing conversion joins
    /// them. A numeric conversion, such as from <c>int</c> to <c>long</c>, does not, because the
    /// argument arrives boxed.
    /// </summary>
    private static bool MayFit(IOperation argument, ITypeSymbol parameter, CSharpCompilation compilation)
    {
        if (parameter is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return argument.Type is null || MayFit(argument, nullable.TypeArguments[0], compilation);
        }

        if (argument.Type is not { } source)
        {
            return argument.ConstantValue is not { HasValue: true, Value: null } || !parameter.IsValueType;
        }

        if (source.TypeKind is TypeKind.Error or TypeKind.Dynamic or TypeKind.TypeParameter ||
            parameter.TypeKind is TypeKind.Error or TypeKind.TypeParameter)
        {
            return true;
        }

        var conversion = compilation.ClassifyConversion(source, parameter);
        return conversion.IsIdentity || conversion.IsReference || conversion.IsBoxing || conversion.IsUnboxing;
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, CompilationState state)
    {
        var attribute = (AttributeSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol is not IMethodSymbol { ContainingType: { } attributeType })
        {
            return;
        }

        var name = attributeType.ToDisplayString();
        if (name == MockDiscovery.GenerateMockAttribute)
        {
            if (attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is TypeOfExpressionSyntax typeOf &&
                context.SemanticModel.GetTypeInfo(typeOf.Type, context.CancellationToken).Type is { } type)
            {
                if (type is INamedTypeSymbol { IsUnboundGenericType: true })
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MockDiagnostics.TypeCannotBeMocked, attribute.GetLocation(), type.ToDisplayString(MessageFormat), OpenGenericReason));
                    return;
                }

                state.Discover(type, attribute.GetLocation(), context.ReportDiagnostic);
            }

            return;
        }

        if ((!MockAttributeNames.IsMockAttribute(name) && !state.HostAttributes.Contains(name)) || !MockDiscovery.IsAttributeOnMockTarget(attribute))
        {
            return;
        }

        var symbol = MockDiscovery.TargetOf(attribute, context.SemanticModel, context.CancellationToken);
        if (MockDiscovery.TypeOfTarget(symbol) is { } targetType && !MockDiscovery.ContainsTypeParameter(targetType))
        {
            state.Discover(targetType, attribute.GetLocation(), context.ReportDiagnostic);
            CheckConstructorArguments(targetType, [], attribute.GetLocation(), state.Compilation, context.ReportDiagnostic);
        }
    }

    /// <summary>The operation that takes the matcher's value, past implicit conversions such as the one to <c>Arg&lt;T&gt;</c>.</summary>
    private static IOperation? ArgumentOf(IOperation matcher) => Outermost(matcher).Parent;

    private static IOperation Outermost(IOperation matcher)
    {
        var current = matcher;
        while (current.Parent is IConversionOperation { IsImplicit: true } conversion)
        {
            current = conversion;
        }

        return current;
    }

    /// <summary>The <c>Arg&lt;T&gt;</c> form of an NSubstitute-style matcher, such as <c>Arg&lt;int&gt;.Any()</c> for <c>Arg.Any&lt;int&gt;()</c>.</summary>
    private static string TypedReplacement(IInvocationOperation invocation, ArgKind kind)
    {
        var type = "Arg<" + invocation.TargetMethod.TypeArguments[0].ToDisplayString(MessageFormat) + ">";
        return kind switch
        {
            ArgKind.Any => type + ".Any()",
            ArgKind.Do => type + ".Do(" + invocation.Arguments[0].Syntax + ")",
            _ => type + ".Is(" + invocation.Arguments[0].Syntax + ")",
        };
    }

    /// <summary>True when the matcher is passed directly to a mock member, or assigned directly to a mock property.</summary>
    private static bool IsMockArgument(IOperation matcher)
    {
        var current = Outermost(matcher);
        return current.Parent switch
        {
            IArgumentOperation { Parameter: { } parameter } => MockDiscovery.IsMockableMember(parameter.ContainingSymbol),
            ISimpleAssignmentOperation { Target: IPropertyReferenceOperation property } assignment when assignment.Value == current =>
                MockDiscovery.IsMockableMember(property.Property),
            _ => false,
        };
    }

    private static bool IsMockCall(IOperation operation) => operation switch
    {
        IInvocationOperation invocation => MockDiscovery.IsMockableMember(invocation.TargetMethod),
        IPropertyReferenceOperation property => MockDiscovery.IsMockableMember(property.Property),
        _ => false,
    };

    /// <summary>True when <paramref name="check"/> is the instance of a call to a mock member, or of a mock property or event.</summary>
    private static bool IsMockMemberOf(IOperation check) => check.Parent switch
    {
        IInvocationOperation invocation when invocation.Instance == check => MockDiscovery.IsMockableMember(invocation.TargetMethod),
        IPropertyReferenceOperation property when property.Instance == check => MockDiscovery.IsMockableMember(property.Property),
        IEventReferenceOperation @event when @event.Instance == check => MockDiscovery.IsMockableMember(@event.Event),
        _ => false,
    };

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private sealed record OpenSite(IMethodSymbol Helper, int Ordinal, string Name, Location Location);

    private sealed record GenericCall(IMethodSymbol Definition, ImmutableArray<ITypeSymbol> TypeArguments, Location Location);

    /// <summary>What one compilation's analysis has seen, for VGM0004 and VGM0007 at its end.</summary>
    private sealed class CompilationState(Compilation compilation, int depth, CSharpAuthor.Collections.EquatableArray<string> hostAttributes)
    {
        /// <summary>The <c>VerificationGlueMockAttribute</c> names, which mark a mock like <c>[Mock]</c>.</summary>
        public CSharpAuthor.Collections.EquatableArray<string> HostAttributes { get; } = hostAttributes;

        public Compilation Compilation { get; } = compilation;

        private readonly ConcurrentDictionary<ITypeSymbol, MockModel> _models = new(SymbolEqualityComparer.Default);

        private readonly ConcurrentBag<(string MockName, Location Location)> _sites = new();

        public ConcurrentBag<OpenSite> OpenSites { get; } = new();

        public ConcurrentBag<GenericCall> GenericCalls { get; } = new();

        /// <summary>
        /// Records a type the generator mocks, and reports why it, or one of its members, cannot be
        /// mocked. Returns its model, or null when the type is not closed.
        /// </summary>
        public MockModel? Discover(ITypeSymbol type, Location location, System.Action<Diagnostic> report)
        {
            if (MockDiscovery.Closed(type) is not { } closed)
            {
                return null;
            }

            var model = _models.GetOrAdd(closed, key => MockModelBuilder.Build((INamedTypeSymbol)key, Compilation));
            _sites.Add((model.MockName, location));
            foreach (var diagnostic in model.Diagnostics)
            {
                report(Diagnostic.Create(MockDiagnostics.Find(diagnostic.Id), location, diagnostic.Arguments.ToArray()));
            }

            return model;
        }

        /// <summary>
        /// Walks every discovered type as the generator does, and reports each member beyond the
        /// depth at the places that name the discovered type whose walk reached it.
        /// </summary>
        public void ReportBeyondDepth(CompilationAnalysisContext context)
        {
            if (_models.IsEmpty)
            {
                return;
            }

            var walk = RecursiveMocks.Walk(_models.Values, depth, Compilation);
            var sites = _sites.ToLookup(site => site.MockName, site => site.Location);
            foreach (var (node, member) in walk.BeyondDepth())
            {
                foreach (var location in sites[node.Root].Distinct())
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MockDiagnostics.BeyondRecursionDepth,
                        location,
                        node.Model.TypeName,
                        member.Kind == MemberKind.Indexer ? "this[]" : member.Name,
                        member.MockReturn!.TypeName,
                        depth));
                }
            }
        }

        public void ReportUndiscovered(CompilationAnalysisContext context)
        {
            if (OpenSites.IsEmpty)
            {
                return;
            }

            var reported = new HashSet<(Location, string)>();
            foreach (var call in GenericCalls)
            {
                foreach (var site in OpenSites)
                {
                    if (!SymbolEqualityComparer.Default.Equals(call.Definition, site.Helper) ||
                        MockDiscovery.Closed(call.TypeArguments[site.Ordinal]) is not { } argument ||
                        _models.ContainsKey(argument))
                    {
                        continue;
                    }

                    var name = argument.ToDisplayString(MessageFormat);
                    if (reported.Add((site.Location, name)))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            MockDiagnostics.TypeNotDiscovered,
                            site.Location,
                            [call.Location],
                            site.Helper.ToDisplayString(MessageFormat),
                            site.Name,
                            name));
                    }
                }
            }
        }
    }
}
