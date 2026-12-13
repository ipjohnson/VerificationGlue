using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// The attribute rewrites of one test framework for <see cref="TestAttributeCodeFix"/>. Each framework has one map,
/// and <see cref="TestAttributeCodeFix"/> lists the maps.
/// </summary>
internal interface IAttributeMap
{
    /// <summary>The value of the <c>Framework</c> property of VGT0023 that the map fixes, such as <c>xunit</c>.</summary>
    string Framework { get; }

    /// <summary>
    /// The namespace of the framework's attributes, such as <c>Xunit</c>. The fix removes a using directive of it when
    /// nothing else in the file binds to it.
    /// </summary>
    string Namespace { get; }

    /// <summary>
    /// True for an attribute class of the framework that a VerificationGlue.Tests attribute of the same name and
    /// arguments replaces, such as xunit's <c>TraitAttribute</c>. A use of it does not keep the using directive of
    /// <see cref="Namespace"/>.
    /// </summary>
    bool HasSameNameInVerificationGlue(INamedTypeSymbol attributeClass);

    /// <summary>
    /// True for a class attribute of the framework that only marks a test class, such as MSTest's
    /// <c>TestClassAttribute</c>. The fix removes it from the class once no other member of the class has an attribute
    /// of <see cref="Namespace"/>.
    /// </summary>
    bool IsClassMarker(INamedTypeSymbol attributeClass);

    /// <summary>
    /// True for an attribute class of the framework whose arguments the map never writes, such as MSTest's
    /// <c>OSConditionAttribute</c>, whose operating systems become the condition of <c>[RunWhen]</c>. A name in its
    /// arguments, such as <c>OperatingSystems</c>, does not keep the using directive of <see cref="Namespace"/>.
    /// </summary>
    bool DropsArguments(INamedTypeSymbol attributeClass);

    /// <summary>
    /// The attributes that replace each of the <paramref name="attributes"/> of <paramref name="method"/>, in the same
    /// order, or null when one of them is an attribute the map cannot rewrite. The attributes are those of the method
    /// and then those of its parameters. A parameter attribute has exactly one replacement. An attribute of another
    /// library replaces itself.
    /// </summary>
    IReadOnlyList<IReadOnlyList<AttributeSyntax>>? Rewrite(
        MethodDeclarationSyntax method, IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token);

    /// <summary>
    /// The attributes that replace each attribute of the type that declares a method the map rewrites, in the same
    /// order, or null when the type has an attribute that leaves its methods without a fix.
    /// </summary>
    IReadOnlyList<IReadOnlyList<AttributeSyntax>>? RewriteType(IReadOnlyList<AttributeSyntax> attributes, SemanticModel model, CancellationToken token);
}
