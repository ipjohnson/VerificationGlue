using System.Collections.Generic;
using System.Linq;
using System.Text;
using CSharpAuthor;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Mocks.Generator;

/// <summary>Builds the <see cref="MockModel"/> for one type.</summary>
internal sealed class MockModelBuilder
{
    private static readonly SymbolDisplayFormat MessageFormat = SymbolDisplayFormat.CSharpErrorMessageFormat;

    private static readonly string[] Locals = ["__args", "__result"];

    /// <summary>An indexer parameter must not be named like the setter's implicit parameter.</summary>
    private static readonly string[] AccessorLocals = ["value"];

    private readonly Compilation _compilation;
    private readonly TypeConversion _types;
    private readonly List<MockMemberModel> _members = new();

    /// <summary>The interface that declares each member of <see cref="_members"/>, or null for a member of a class or a delegate.</summary>
    private readonly List<INamedTypeSymbol?> _contracts = new();
    private readonly List<DiagnosticModel> _diagnostics = new();
    private INamedTypeSymbol? _contract;
    private string _typeName = "";
    private int _nextId;
    private bool _needsUnsafe;
    private bool _obsolete;

    /// <summary>The override details of the class member being added, which <see cref="Add"/> puts on its model.</summary>
    private OverrideModel? _override;

    private MockModelBuilder(Compilation compilation)
    {
        _compilation = compilation;
        _types = new TypeConversion(compilation);
    }

    public static MockModel Build(INamedTypeSymbol type, Compilation compilation) =>
        new MockModelBuilder(compilation).Run(type);

    private MockModel Run(INamedTypeSymbol type)
    {
        if (type.IsUnboundGenericType)
        {
            type = type.OriginalDefinition;
        }

        _typeName = type.ToDisplayString(MessageFormat);
        var classTypeParameters = new List<ITypeParameterSymbol>();
        var isOpen = SymbolEqualityComparer.Default.Equals(type, type.OriginalDefinition);
        if (isOpen)
        {
            for (var container = type; container != null; container = container.ContainingType)
            {
                classTypeParameters.InsertRange(0, container.TypeParameters);
            }
        }

        var typeDefinition = _types.Convert(type);
        var mockName = MockName(type);

        var isClass = type.TypeKind == TypeKind.Class;
        var isDelegate = type.TypeKind == TypeKind.Delegate;
        var refusal = Refusal(type, isOpen);
        var constructors = new List<ConstructorModel>();
        if (refusal == null && isClass)
        {
            refusal = AddClassMembers(type) ?? AddConstructors(type, constructors);
        }
        else if (refusal == null && isDelegate)
        {
            refusal = type.DelegateInvokeMethod is { } invoke
                ? AddMethod(typeDefinition, invoke)
                : "the type could not be found";
        }
        else if (refusal == null)
        {
            foreach (var contract in new[] { type }.Concat(type.AllInterfaces))
            {
                refusal = AddMembers(contract);
                if (refusal != null)
                {
                    break;
                }
            }
        }

        refusal ??= WritingRefusal();
        if (refusal != null)
        {
            return new MockModel(
                _typeName,
                mockName,
                typeDefinition,
                default,
                default,
                default,
                new[] { new DiagnosticModel(MockDiagnostics.TypeCannotBeMocked.Id, new[] { _typeName, refusal }) });
        }

        var typeParameters = classTypeParameters.Select(ClassTypeParameter).ToArray();
        Track(type);
        foreach (var contract in type.AllInterfaces)
        {
            Track(contract);
        }

        for (var baseType = type.BaseType; isClass && baseType != null; baseType = baseType.BaseType)
        {
            Track(baseType);
        }

        return new MockModel(
            _typeName,
            mockName,
            typeDefinition,
            typeParameters,
            _types.UsedAliases.ToArray(),
            _members.ToArray(),
            _diagnostics.ToArray(),
            _obsolete,
            constructors.ToArray(),
            isClass,
            isClass && HasRequiredMembers(type),
            isDelegate);
    }

    /// <summary>The reason the generated file cannot be written, found after the members are added, or null.</summary>
    private string? WritingRefusal()
    {
        if (_types.Unwritable is { } unwritable)
        {
            return $"'{unwritable.ToDisplayString(MessageFormat)}' is nested in a generic type whose type arguments come from an extern-aliased assembly, and the generator cannot write its name";
        }

        return _needsUnsafe && _compilation.Options is CSharpCompilationOptions { AllowUnsafe: false }
            ? "it has members with pointer types, which need AllowUnsafeBlocks in the project"
            : null;
    }

    /// <summary>
    /// Builds the model of one mock that implements each of <paramref name="types"/>, for
    /// <c>Mock.Of&lt;T1, T2&gt;()</c> and <c>Mock.Of&lt;T1, T2, T3&gt;()</c>. The mock implements each
    /// member of the interfaces and their base interfaces once. It is refused when a type is not an
    /// interface or when the mock of one of the types alone is refused.
    /// </summary>
    public static MockModel BuildCombined(IReadOnlyList<INamedTypeSymbol> types, Compilation compilation) =>
        new MockModelBuilder(compilation).RunCombined(types);

    /// <summary>
    /// The reason <paramref name="types"/> cannot share one mock because one of them is not an
    /// interface, or null. A type that could not be found is left to the refusal of its own mock.
    /// </summary>
    public static string? CombinationRefusal(IEnumerable<INamedTypeSymbol> types)
    {
        foreach (var type in types)
        {
            var kind = type.TypeKind switch
            {
                TypeKind.Interface or TypeKind.Error => null,
                TypeKind.Class => "a class",
                TypeKind.Delegate => "a delegate",
                TypeKind.Struct => "a struct",
                _ => "not an interface",
            };
            if (kind != null)
            {
                return $"one mock of several types implements only interfaces, and '{type.ToDisplayString(MessageFormat)}' is {kind}";
            }
        }

        return null;
    }

    private MockModel RunCombined(IReadOnlyList<INamedTypeSymbol> types)
    {
        _typeName = string.Join(", ", types.Select(type => type.ToDisplayString(MessageFormat)));
        var mockName = string.Join("_And_", types.Select(type => BaseName(MockName(type)))) + "_Mock";
        var typeDefinition = _types.Convert(types[0]);
        var otherTypes = types.Skip(1).Select(_types.Convert).ToArray();

        var refusal = CombinationRefusal(types);
        var singles = new List<MockModelBuilder>();
        foreach (var type in types)
        {
            if (refusal != null)
            {
                break;
            }

            var single = new MockModelBuilder(_compilation);
            var model = single.Run(type);
            refusal = model.IsRefused ? model.Diagnostics[0].Arguments[1] : null;
            singles.Add(single);
        }

        var contracts = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var contract in types.SelectMany(type => new[] { type }.Concat(type.AllInterfaces)))
        {
            if (refusal != null)
            {
                break;
            }

            if (contracts.Add(contract))
            {
                refusal = AddMembers(contract);
            }
        }

        refusal ??= WritingRefusal();
        if (refusal != null)
        {
            return new MockModel(
                _typeName,
                mockName,
                typeDefinition,
                default,
                default,
                default,
                new[] { new DiagnosticModel(MockDiagnostics.TypeCannotBeMocked.Id, new[] { _typeName, refusal }) },
                OtherTypes: otherTypes);
        }

        foreach (var contract in contracts)
        {
            Track(contract);
        }

        var surfaceIds = new List<SurfaceIdsModel>();
        for (var i = 0; i < types.Count; i++)
        {
            var name = MockName(types[i]);
            if (surfaceIds.All(surface => surface.MockName != name))
            {
                surfaceIds.Add(new SurfaceIdsModel(name, SurfaceIds(singles[i])));
            }
        }

        return new MockModel(
            _typeName,
            mockName,
            typeDefinition,
            default,
            _types.UsedAliases.ToArray(),
            _members.ToArray(),
            _diagnostics.ToArray(),
            _obsolete,
            OtherTypes: otherTypes,
            SurfaceIds: surfaceIds.ToArray());
    }

    /// <summary>
    /// At each member ID of the mock <paramref name="single"/> built, the ID of the same member in
    /// this mock. Both add the members of one interface in the same order, so the member at the same
    /// position among those its interface declares is the same member.
    /// </summary>
    private EquatableArray<int> SurfaceIds(MockModelBuilder single)
    {
        var byContract = new Dictionary<INamedTypeSymbol, List<MockMemberModel>>(SymbolEqualityComparer.Default);
        for (var i = 0; i < _members.Count; i++)
        {
            if (!byContract.TryGetValue(_contracts[i]!, out var list))
            {
                byContract[_contracts[i]!] = list = new List<MockMemberModel>();
            }

            list.Add(_members[i]);
        }

        var ids = new int[single._nextId];
        var positions = new Dictionary<INamedTypeSymbol, int>(SymbolEqualityComparer.Default);
        for (var i = 0; i < single._members.Count; i++)
        {
            var contract = single._contracts[i]!;
            positions.TryGetValue(contract, out var position);
            positions[contract] = position + 1;

            var member = single._members[i];
            var same = byContract[contract][position];
            ids[member.Id] = same.Id;
            if (member.Kind != MemberKind.Method)
            {
                ids[member.Id + 1] = same.Id + 1;
            }
        }

        return ids;
    }

    private static string BaseName(string mockName) =>
        mockName.EndsWith("_Mock", System.StringComparison.Ordinal) ? mockName.Substring(0, mockName.Length - "_Mock".Length) : mockName;

    /// <summary>
    /// Adds the members a class mock overrides: each instance member of the class and its base classes
    /// that is abstract, virtual or a non-sealed override, that this assembly can override, and that a
    /// more derived class does not override or hide. Members that override a member of <see cref="object"/>
    /// keep their behaviour, so a mock stays usable as a dictionary key and in messages. Returns the
    /// reason the class cannot be mocked, or null.
    /// </summary>
    private string? AddClassMembers(INamedTypeSymbol type)
    {
        var hiddenSignatures = new HashSet<string>();
        var hiddenNames = new HashSet<string>();
        var hiddenNonMethods = new HashSet<string>();
        for (var current = type; current is { SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            var contract = _types.Convert(current);
            var members = current.GetMembers();
            foreach (var member in members)
            {
                if (member.IsStatic ||
                    member.IsImplicitlyDeclared ||
                    (!member.IsAbstract && !member.IsVirtual && !member.IsOverride) ||
                    member.IsSealed ||
                    member is not (IMethodSymbol { MethodKind: MethodKind.Ordinary } or IPropertySymbol or IEventSymbol) ||
                    hiddenNames.Contains(member.Name) ||
                    (member is not IMethodSymbol && hiddenNonMethods.Contains(member.Name)) ||
                    hiddenSignatures.Contains(Signature(member)) ||
                    MockDiscovery.OverridesObject(member))
                {
                    continue;
                }

                if (Access(member) is not { } access || (member is not IPropertySymbol { IsIndexer: true } && !member.CanBeReferencedByName))
                {
                    if (member.IsAbstract)
                    {
                        return $"'{member.Name}' is abstract and cannot be overridden from this assembly";
                    }

                    continue;
                }

                _override = new OverrideModel(
                    access,
                    !member.IsAbstract,
                    member is IPropertySymbol { GetMethod: { } getter } ? AccessorAccess(getter, access) : null,
                    member is IPropertySymbol { SetMethod: { } setter } ? AccessorAccess(setter, access) : null,
                    member is IPropertySymbol { IsRequired: true },
                    SignatureTypes(member).All(t => _compilation.IsSymbolAccessibleWithin(t, _compilation.Assembly)));
                var refusal = member switch
                {
                    IMethodSymbol method => AddMethod(contract, method),
                    IPropertySymbol property => AddProperty(contract, property),
                    IEventSymbol @event => AddEvent(contract, @event),
                    _ => null,
                };
                _override = null;

                if (refusal != null)
                {
                    return refusal;
                }
            }

            foreach (var member in members)
            {
                switch (member)
                {
                    case IMethodSymbol { MethodKind: MethodKind.Ordinary }:
                        hiddenSignatures.Add(Signature(member));
                        hiddenNonMethods.Add(member.Name);
                        break;
                    case IPropertySymbol { IsIndexer: true }:
                        hiddenSignatures.Add(Signature(member));
                        break;
                    case IPropertySymbol or IEventSymbol or IFieldSymbol or INamedTypeSymbol:
                        hiddenNames.Add(member.Name);
                        break;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Adds each constructor the mock can call: one this assembly can see, whose parameters can be
    /// passed from an argument array, and that is not obsolete as an error. Returns the reason the
    /// class cannot be mocked when there is none.
    /// </summary>
    private string? AddConstructors(INamedTypeSymbol type, List<ConstructorModel> constructors)
    {
        foreach (var constructor in CallableConstructors(type, _compilation))
        {
            foreach (var parameter in constructor.Parameters)
            {
                Track(parameter.Type);
            }

            constructors.Add(new ConstructorModel(
                Parameters(constructor.Parameters, new HashSet<string>()),
                type.Name + "(" + string.Join(", ", constructor.Parameters.Select(p => p.Type.ToDisplayString(MessageFormat) + " " + p.Name)) + ")"));
        }

        return constructors.Count == 0
            ? "it has no constructor that a class in this assembly can call with arguments from Mock.Of<T>()"
            : null;
    }

    /// <summary>
    /// The constructors of <paramref name="type"/> a class mock repeats: those a derived class in
    /// <paramref name="compilation"/> can call, that are not obsolete as an error, and whose parameters
    /// take a value from an argument array. The analyzer checks <c>Mock.Of&lt;T&gt;()</c> arguments against them.
    /// </summary>
    public static IEnumerable<IMethodSymbol> CallableConstructors(INamedTypeSymbol type, Compilation compilation) =>
        type.InstanceConstructors.Where(constructor =>
            Access(constructor, compilation) != null &&
            !constructor.IsVararg &&
            !IsObsoleteError(constructor) &&
            !constructor.Parameters.Any(p =>
                p.RefKind is RefKind.Ref or RefKind.Out || IsRefLike(p.Type) || HasPointer(p.Type) || ContainsError(p.Type) ||
                !compilation.IsSymbolAccessibleWithin(p.Type, compilation.Assembly)));

    /// <summary>The accessibility an override of <paramref name="member"/> repeats, or null when this assembly cannot override it.</summary>
    private string? Access(ISymbol member) => Access(member, _compilation);

    private static string? Access(ISymbol member, Compilation compilation)
    {
        var sameAssembly = SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, compilation.Assembly);
        var seesInternals = sameAssembly || member.ContainingAssembly.GivesAccessTo(compilation.Assembly);
        return member.DeclaredAccessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => seesInternals ? "protected internal" : "protected",
            Accessibility.Internal when seesInternals => "internal",
            Accessibility.ProtectedAndInternal when seesInternals => "private protected",
            _ => null,
        };
    }

    /// <summary>
    /// The accessibility of a property accessor when it differs from the property's, or null.
    /// <c>private</c> stands for an accessor this assembly cannot override, which the override leaves out.
    /// </summary>
    private string? AccessorAccess(IMethodSymbol accessor, string propertyAccess) =>
        accessor.DeclaredAccessibility == Accessibility.Private || Access(accessor) is not { } access ? "private" :
        access != propertyAccess ? access : null;


    /// <summary>The return type and parameter types of a method or property, and the type of an event.</summary>
    private static IEnumerable<ITypeSymbol> SignatureTypes(ISymbol member) => member switch
    {
        IMethodSymbol method => new[] { method.ReturnType }.Concat(method.Parameters.Select(p => p.Type)),
        IPropertySymbol property => new[] { property.Type }.Concat(property.Parameters.Select(p => p.Type)),
        IEventSymbol @event => new[] { @event.Type },
        _ => Enumerable.Empty<ITypeSymbol>(),
    };

    /// <summary>The key two members share when one overrides or hides the other by signature.</summary>
    private static string Signature(ISymbol member) => member switch
    {
        IMethodSymbol method => "M:" + method.Name + "`" + method.Arity + "(" + ParameterKeys(method.Parameters) + ")",
        IPropertySymbol { IsIndexer: true } indexer => "I:" + ParameterKeys(indexer.Parameters),
        _ => member.Kind + ":" + member.Name,
    };

    private static bool IsObsoleteError(ISymbol symbol) =>
        symbol.GetAttributes().Any(attribute =>
            attribute.AttributeClass is { Name: "ObsoleteAttribute", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } &&
            attribute.ConstructorArguments.Length == 2 &&
            attribute.ConstructorArguments[1].Value is true);

    private static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            if (current.GetMembers().Any(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Notes whether a type in the mock's signatures is obsolete.</summary>
    private void Track(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                Track(array.ElementType);
                break;
            case IPointerTypeSymbol pointer:
                Track(pointer.PointedAtType);
                break;
            case INamedTypeSymbol named:
                for (var container = named; container != null; container = container.ContainingType)
                {
                    _obsolete |= container.GetAttributes().Any(attribute => attribute.AttributeClass is
                    {
                        Name: "ObsoleteAttribute",
                        ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true },
                    });
                }

                foreach (var argument in named.TypeArguments)
                {
                    Track(argument);
                }

                break;
        }
    }

    private string? Refusal(INamedTypeSymbol type, bool isOpen)
    {
        if (type.TypeKind == TypeKind.Error)
        {
            return "the type could not be found";
        }

        var classRefusal = type.TypeKind switch
        {
            TypeKind.Interface => null,
            TypeKind.Struct => "it is a struct",
            TypeKind.Class when type.IsStatic => "it is a static class",
            TypeKind.Class when type.IsSealed => "it is a sealed class, so the mock cannot derive from it",
            TypeKind.Class when type.IsRecord => "it is a record, and only a record can derive from a record",
            TypeKind.Class => null,
            TypeKind.Delegate => null,
            _ => "only interfaces, classes and delegates can be mocked",
        };
        if (classRefusal != null)
        {
            return classRefusal;
        }

        if (!_compilation.IsSymbolAccessibleWithin(type, _compilation.Assembly))
        {
            return "it is not accessible from this assembly";
        }

        if (!isOpen && ContainsTypeParameter(type))
        {
            return "its type arguments are type parameters that are not known at compile time";
        }

        return null;
    }

    private string? AddMembers(INamedTypeSymbol contract)
    {
        var contractDefinition = _types.Convert(contract);
        _contract = contract;

        foreach (var member in contract.GetMembers())
        {
            if (member.IsStatic)
            {
                if (member.IsAbstract)
                {
                    return $"'{member.Name}' is a static abstract member";
                }

                continue;
            }

            if (!member.IsAbstract && !member.IsVirtual)
            {
                continue;
            }

            if (!_compilation.IsSymbolAccessibleWithin(member, _compilation.Assembly))
            {
                if (member.IsAbstract)
                {
                    return $"'{member.Name}' is not accessible from this assembly, so it cannot be implemented";
                }

                continue;
            }

            var refusal = member switch
            {
                IMethodSymbol { MethodKind: MethodKind.Ordinary } method => AddMethod(contractDefinition, method),
                IPropertySymbol { ExplicitInterfaceImplementations.Length: 0 } property => AddProperty(contractDefinition, property),
                IEventSymbol { ExplicitInterfaceImplementations.Length: 0 } @event => AddEvent(contractDefinition, @event),
                _ => null,
            };

            if (refusal != null)
            {
                return refusal;
            }
        }

        return null;
    }

    private string? AddMethod(ITypeDefinition contract, IMethodSymbol method)
    {
        if (CannotName(method.Name) is { } refusal)
        {
            return refusal;
        }

        if (method.IsVararg)
        {
            return $"'{method.Name}' takes __arglist";
        }

        if (MissingType(method.ReturnType, method.Parameters) is { } missing)
        {
            return missing;
        }

        var typeParameters = method.TypeParameters.Select(MethodTypeParameter).ToArray();
        var reserved = new HashSet<string>(method.TypeParameters.Select(t => t.Name).Concat(Locals));
        var parameters = Parameters(method.Parameters, reserved);
        var refReturn = method.ReturnsByRefReadonly ? RefReturn.RefReadonly : method.ReturnsByRef ? RefReturn.Ref : RefReturn.None;
        var unsupported = method.ReturnsVoid ? null : ValueProblem(method.ReturnType, "it returns", refReturn != RefReturn.None);
        unsupported ??= ParameterProblem(method.Parameters);

        var (returnKind, awaited) = Classify(method.ReturnType, refReturn);
        var isUnsafe = HasPointer(method.ReturnType) || method.Parameters.Any(p => HasPointer(p.Type));

        Add(new MockMemberModel(
            MemberKind.Method,
            _nextId++,
            method.Name,
            contract,
            method.ReturnsVoid ? null : _types.Convert(method.ReturnType),
            returnKind,
            refReturn,
            awaited,
            parameters,
            typeParameters,
            false,
            false,
            false,
            isUnsafe,
            false,
            unsupported,
            "M:" + method.Name + "`" + method.Arity + "(" + ParameterKeys(method.Parameters) + ")",
            returnKind == ReturnKind.Value && unsupported == null ? MockReturn(method.ReturnType) : null,
            AutoValue: unsupported == null ? AutoValue(method.ReturnType, returnKind) : null,
            SpanItem: unsupported == null && !method.ReturnsVoid ? ConvertSpanItem(method.ReturnType) : null));
        return null;
    }

    private string? AddProperty(ITypeDefinition contract, IPropertySymbol property)
    {
        if (!property.IsIndexer && CannotName(property.Name) is { } refusal)
        {
            return refusal;
        }

        if (MissingType(property.Type, property.Parameters) is { } missing)
        {
            return missing;
        }

        var refReturn = property.ReturnsByRefReadonly ? RefReturn.RefReadonly : property.ReturnsByRef ? RefReturn.Ref : RefReturn.None;
        var (returnKind, awaited) = Classify(property.Type, refReturn);
        var unsupported = ValueProblem(property.Type, "its type is", refReturn != RefReturn.None);
        unsupported ??= ParameterProblem(property.Parameters);
        var isUnsafe = HasPointer(property.Type) || property.Parameters.Any(p => HasPointer(p.Type));

        Add(new MockMemberModel(
            property.IsIndexer ? MemberKind.Indexer : MemberKind.Property,
            _nextId,
            property.MetadataName,
            contract,
            _types.Convert(property.Type),
            returnKind,
            refReturn,
            awaited,
            Parameters(property.Parameters, new HashSet<string>(AccessorLocals)),
            default,
            property.GetMethod != null,
            property.SetMethod != null,
            property.SetMethod is { IsInitOnly: true },
            isUnsafe,
            false,
            unsupported,
            property.IsIndexer ? "I:" + ParameterKeys(property.Parameters) : "P:" + property.MetadataName,
            returnKind == ReturnKind.Value && unsupported == null && property.GetMethod != null ? MockReturn(property.Type) : null,
            AutoValue: unsupported == null && property.GetMethod != null ? AutoValue(property.Type, returnKind) : null,
            SpanItem: unsupported == null ? ConvertSpanItem(property.Type) : null));
        _nextId += 2;
        return null;
    }

    private string? AddEvent(ITypeDefinition contract, IEventSymbol @event)
    {
        if (CannotName(@event.Name) is { } refusal)
        {
            return refusal;
        }

        if (@event.Type is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke } || @event.Type.TypeKind == TypeKind.Error)
        {
            return $"the type of event '{@event.Name}' could not be found";
        }

        Track(@event.Type);
        var canRaise = ParameterProblem(invoke.Parameters) == null;
        var parameters = invoke.Parameters
            .Select((p, i) => new ParameterModel("__a" + i, _types.Convert(p.Type), Modifier(p.RefKind), false, false, ConvertSpanItem(p.Type), IsWritableSpan(p.Type)))
            .ToArray();

        Add(new MockMemberModel(
            MemberKind.Event,
            _nextId,
            @event.Name,
            contract,
            _types.Convert(@event.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)),
            ReturnKind.Void,
            RefReturn.None,
            null,
            parameters,
            default,
            false,
            false,
            false,
            false,
            canRaise,
            null,
            "E:" + @event.Name));
        _nextId += 2;
        return null;
    }

    private void Add(MockMemberModel member)
    {
        if (_override is { } details)
        {
            member = member with
            {
                Override = details,
                HasGetter = member.HasGetter && details.GetterAccess != "private",
                HasSetter = member.HasSetter && details.SetterAccess != "private",
            };
        }

        _needsUnsafe |= member.IsUnsafe;
        _members.Add(member);
        _contracts.Add(_contract);
        if (member.Unsupported != null)
        {
            _diagnostics.Add(new DiagnosticModel(
                MockDiagnostics.MemberCannotBeMocked.Id,
                new[] { _typeName, member.Kind == MemberKind.Indexer ? "this[]" : member.Name, member.Unsupported }));
        }
    }

    private EquatableArray<ParameterModel> Parameters(IEnumerable<IParameterSymbol> parameters, HashSet<string> reserved)
    {
        var result = new List<ParameterModel>();
        var index = 0;
        foreach (var parameter in parameters)
        {
            var name = SyntaxFacts.IsValidIdentifier(parameter.Name) ? parameter.Name : "arg" + index;
            while (!reserved.Add(name))
            {
                name += "_";
            }

            result.Add(new ParameterModel(
                name,
                _types.Convert(parameter.Type),
                Modifier(parameter.RefKind),
                parameter.IsParams,
                parameter.ScopedKind != ScopedKind.None && parameter.RefKind != RefKind.Out && !parameter.IsParams,
                ConvertSpanItem(parameter.Type),
                IsWritableSpan(parameter.Type)));
            index++;
        }

        return result.ToArray();
    }

    private static ParameterModifier Modifier(RefKind refKind) => refKind switch
    {
        RefKind.Ref => ParameterModifier.Ref,
        RefKind.Out => ParameterModifier.Out,
        RefKind.In => ParameterModifier.In,
        RefKind.RefReadOnlyParameter => ParameterModifier.RefReadOnly,
        _ => ParameterModifier.None,
    };

    /// <summary>
    /// The constraints C# allows on an explicit implementation. Without one, <c>T?</c> in the
    /// signature means <c>Nullable&lt;T&gt;</c>, even when a base class constraint makes T a
    /// reference type. <c>class</c> and <c>default</c> make it mean the annotated T.
    /// </summary>
    private static TypeParameterModel MethodTypeParameter(ITypeParameterSymbol parameter)
    {
        var primary = parameter.IsReferenceType ? "class" : parameter.IsValueType ? "struct" : "default";
        return new TypeParameterModel(parameter.Name, primary, default, false);
    }

    /// <summary>
    /// The mock class repeats the interface's constraints but not <c>allows ref struct</c>, so the
    /// class can box its type arguments into the argument array.
    /// </summary>
    private TypeParameterModel ClassTypeParameter(ITypeParameterSymbol parameter)
    {
        string? primary = parameter.HasReferenceTypeConstraint
            ? parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class"
            : parameter.HasUnmanagedTypeConstraint ? "unmanaged"
            : parameter.HasValueTypeConstraint ? "struct"
            : parameter.HasNotNullConstraint ? "notnull"
            : null;
        foreach (var constraint in parameter.ConstraintTypes)
        {
            Track(constraint);
        }

        var types = parameter.ConstraintTypes.Select(_types.Convert).ToArray();
        return new TypeParameterModel(parameter.Name, primary, types, parameter.HasConstructorConstraint && !parameter.HasValueTypeConstraint);
    }

    private (ReturnKind, ITypeDefinition?) Classify(ITypeSymbol type, RefReturn refReturn)
    {
        if (type.SpecialType == SpecialType.System_Void)
        {
            return (ReturnKind.Void, null);
        }

        if (refReturn != RefReturn.None)
        {
            return (ReturnKind.Ref, null);
        }

        if (type is INamedTypeSymbol
            {
                ContainingNamespace: { Name: "Tasks", ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } },
            } named)
        {
            switch (named.MetadataName)
            {
                case "Task":
                    return (ReturnKind.Task, null);
                case "Task`1":
                    return (ReturnKind.TaskOfT, _types.Convert(named.TypeArguments[0]));
                case "ValueTask":
                    return (ReturnKind.ValueTask, null);
                case "ValueTask`1":
                    return (ReturnKind.ValueTaskOfT, _types.Convert(named.TypeArguments[0]));
            }
        }

        return (ReturnKind.Value, null);
    }

    /// <summary>The return type as a recursive mock target: a closed, accessible interface outside the <c>System</c> namespaces.</summary>
    private MockReturnModel? MockReturn(ITypeSymbol type)
    {
        if (MockDiscovery.Closed(type) is not { TypeKind: TypeKind.Interface } named ||
            IsInSystem(named.ContainingNamespace) ||
            named.ContainingAssembly is not { } assembly ||
            !_compilation.IsSymbolAccessibleWithin(named, _compilation.Assembly) ||
            DocumentationCommentId.CreateReferenceId(named) is not { Length: > 0 } id)
        {
            return null;
        }

        return new MockReturnModel(named.ToDisplayString(MessageFormat), MockName(named), id, assembly.Identity.GetDisplayName());
    }

    /// <summary>
    /// The empty value of a member that returns a one-dimensional array, a collection type from
    /// <c>System.Collections.Generic</c>, or a <c>Task&lt;T&gt;</c> or <c>ValueTask&lt;T&gt;</c> of
    /// one. A by-ref return, and a collection of a ref struct, keep <c>default</c>.
    /// </summary>
    private AutoValueModel? AutoValue(ITypeSymbol type, ReturnKind returnKind)
    {
        switch (returnKind)
        {
            case ReturnKind.Value:
                break;
            case ReturnKind.TaskOfT or ReturnKind.ValueTaskOfT when type is INamedTypeSymbol { TypeArguments.Length: 1 } task:
                type = task.TypeArguments[0];
                break;
            default:
                return null;
        }

        if (type is IArrayTypeSymbol { IsSZArray: true } array)
        {
            return new AutoValueModel(AutoValueKind.Array, new[] { _types.Convert(array.ElementType) });
        }

        if (type is not INamedTypeSymbol
            {
                IsGenericType: true,
                ContainingNamespace: { Name: "Generic", ContainingNamespace: { Name: "Collections", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } },
            } named)
        {
            return null;
        }

        AutoValueKind? kind = named.MetadataName switch
        {
            "IEnumerable`1" or "IReadOnlyCollection`1" or "IReadOnlyList`1" => AutoValueKind.Array,
            "ICollection`1" or "IList`1" or "List`1" => AutoValueKind.List,
            "ISet`1" or "IReadOnlySet`1" or "HashSet`1" => AutoValueKind.HashSet,
            "IDictionary`2" or "IReadOnlyDictionary`2" or "Dictionary`2" => AutoValueKind.Dictionary,
            "IAsyncEnumerable`1" => AutoValueKind.AsyncEnumerable,
            _ => null,
        };

        // Array.Empty<T>, the collections and the empty async sequence do not take a ref struct.
        return kind is { } found && !named.TypeArguments.Any(IsRefLike)
            ? new AutoValueModel(found, named.TypeArguments.Select(_types.Convert).ToArray())
            : null;
    }

    private static bool IsInSystem(INamespaceSymbol? ns)
    {
        while (ns is { ContainingNamespace.IsGlobalNamespace: false })
        {
            ns = ns.ContainingNamespace;
        }

        return ns is { Name: "System" };
    }

    /// <summary>
    /// The reason a value of <paramref name="type"/> cannot travel through the argument array, or null.
    /// A <c>Span&lt;T&gt;</c> or <c>ReadOnlySpan&lt;T&gt;</c> travels as a copy in a <c>T[]</c>, except
    /// when it is returned by reference.
    /// </summary>
    private string? ValueProblem(ITypeSymbol type, string what, bool byRef = false)
    {
        if (IsRefLike(type) && byRef && SpanItem(type) != null)
        {
            return $"it returns the ref struct '{type.ToDisplayString(MessageFormat)}' by reference";
        }

        if (IsRefLike(type) && SpanItem(type) == null)
        {
            return $"{what} the ref struct '{type.ToDisplayString(MessageFormat)}'";
        }

        if (HasPointer(type))
        {
            return $"{what} the pointer type '{type.ToDisplayString(MessageFormat)}'";
        }

        return null;
    }

    private string? ParameterProblem(IEnumerable<IParameterSymbol> parameters)
    {
        foreach (var parameter in parameters)
        {
            if (ValueProblem(parameter.Type, $"parameter '{parameter.Name}' is") is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    /// <summary>The item type T of a <c>System.Span&lt;T&gt;</c> or <c>System.ReadOnlySpan&lt;T&gt;</c>, or null for another type.</summary>
    private static ITypeSymbol? SpanItem(ITypeSymbol type) =>
        type is INamedTypeSymbol
        {
            MetadataName: "Span`1" or "ReadOnlySpan`1",
            ContainingType: null,
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true },
        } named
            ? named.TypeArguments[0]
            : null;

    private static bool IsWritableSpan(ITypeSymbol type) => SpanItem(type) != null && type.MetadataName == "Span`1";

    private ITypeDefinition? ConvertSpanItem(ITypeSymbol type) => SpanItem(type) is { } item ? _types.Convert(item) : null;

    /// <summary>
    /// A ref struct cannot be boxed into the argument array. A type parameter that allows ref
    /// structs counts only when it belongs to a method, because the mock class drops the
    /// anti-constraint from its own type parameters.
    /// </summary>
    private static bool IsRefLike(ITypeSymbol type) =>
        type.IsRefLikeType ||
        type is ITypeParameterSymbol { AllowsRefLikeType: true, TypeParameterKind: TypeParameterKind.Method };

    private static bool HasPointer(ITypeSymbol type) => type switch
    {
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => true,
        IArrayTypeSymbol array => HasPointer(array.ElementType),
        _ => false,
    };

    private string? MissingType(ITypeSymbol type, IEnumerable<IParameterSymbol> parameters)
    {
        foreach (var candidate in new[] { type }.Concat(parameters.Select(p => p.Type)))
        {
            Track(candidate);

            if (ContainsError(candidate))
            {
                return $"the type '{candidate.ToDisplayString(MessageFormat)}' could not be found";
            }
        }

        return null;
    }

    private static string? CannotName(string name) =>
        SyntaxFacts.IsValidIdentifier(name) ? null : $"the member name '{name}' cannot be written in C#";

    private static bool ContainsError(ITypeSymbol type) => type switch
    {
        { TypeKind: TypeKind.Error } => true,
        IArrayTypeSymbol array => ContainsError(array.ElementType),
        IPointerTypeSymbol pointer => ContainsError(pointer.PointedAtType),
        INamedTypeSymbol named => named.TypeArguments.Any(ContainsError),
        _ => false,
    };

    private static bool ContainsTypeParameter(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol => true,
        IArrayTypeSymbol array => ContainsTypeParameter(array.ElementType),
        IPointerTypeSymbol pointer => ContainsTypeParameter(pointer.PointedAtType),
        INamedTypeSymbol named => named.TypeArguments.Any(ContainsTypeParameter) ||
            (named.ContainingType != null && ContainsTypeParameter(named.ContainingType)),
        _ => false,
    };

    private static string ParameterKeys(IEnumerable<IParameterSymbol> parameters) =>
        string.Join(",", parameters.Select(parameter => TypeKey(parameter.Type)));

    /// <summary>
    /// The type as C# compares it in a signature: no nullable reference annotations, no tuple element
    /// names, <c>dynamic</c> as <c>object</c>, and a method type parameter by its position.
    /// </summary>
    private static string TypeKey(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } parameter => "!!" + parameter.Ordinal,
        ITypeParameterSymbol parameter => "!" + parameter.Name,
        IArrayTypeSymbol array => TypeKey(array.ElementType) + "[" + array.Rank + "]",
        IPointerTypeSymbol pointer => TypeKey(pointer.PointedAtType) + "*",
        IDynamicTypeSymbol => "System.Object",
        INamedTypeSymbol named => NamedKey(named.TupleUnderlyingType ?? named),
        _ => type.ToDisplayString(),
    };

    private static string NamedKey(INamedTypeSymbol type)
    {
        var container = type.ContainingType != null
            ? NamedKey(type.ContainingType) + "+"
            : type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString() + ".";
        var arguments = type.TypeArguments.Length == 0 ? "" : "<" + string.Join(",", type.TypeArguments.Select(TypeKey)) + ">";
        return container + type.MetadataName + arguments;
    }

    private string MockName(INamedTypeSymbol type)
    {
        var builder = new StringBuilder();
        AppendName(builder, type);
        var name = new StringBuilder();
        foreach (var character in builder.ToString())
        {
            name.Append(char.IsLetterOrDigit(character) ? character : '_');
        }

        var alias = _types.Convert(type) is AliasedTypeDefinition aliased ? aliased.Alias + "_" : "";
        return alias + name + "_Mock";
    }

    private static void AppendName(StringBuilder builder, ITypeSymbol type)
    {
        switch (type)
        {
            case INamedTypeSymbol named:
                if (named.ContainingType != null)
                {
                    AppendName(builder, named.ContainingType);
                    builder.Append('_');
                }
                else if (!named.ContainingNamespace.IsGlobalNamespace)
                {
                    builder.Append(named.ContainingNamespace.ToDisplayString()).Append('_');
                }

                builder.Append(named.MetadataName);
                if (!SymbolEqualityComparer.Default.Equals(named, named.OriginalDefinition))
                {
                    foreach (var argument in named.TypeArguments)
                    {
                        builder.Append('_');
                        AppendName(builder, argument);
                    }
                }

                break;
            case IArrayTypeSymbol array:
                AppendName(builder, array.ElementType);
                builder.Append("Array");
                break;
            default:
                builder.Append(type.Name);
                break;
        }
    }
}
