using System;
using System.Threading.Tasks;
using CSharpAuthor;

namespace VerificationGlue.Generator;

internal static class KnownTypes
{
    public static readonly ITypeDefinition VerifyFailure = TypeDefinition.Get("VerificationGlue", "VerifyFailure");
    public static readonly ITypeDefinition VerifyException = TypeDefinition.Get("VerificationGlue", "VerifyException");
    public static readonly ITypeDefinition VerifyResult =TypeDefinition.Get("VerificationGlue", "VerifyResult");
    public static readonly ITypeDefinition VerifyMessageHandler = TypeDefinition.Get("VerificationGlue", "VerifyMessageHandler");
    public static readonly ITypeDefinition InterceptsLocationAttribute = TypeDefinition.Get("System.Runtime.CompilerServices", "InterceptsLocationAttribute");

    public static readonly ITypeDefinition String = TypeDefinition.Get(typeof(string));
    public static readonly ITypeDefinition Object = TypeDefinition.Get(typeof(object));
    public static readonly ITypeDefinition Bool = TypeDefinition.Get(typeof(bool));
    public static readonly ITypeDefinition Exception = TypeDefinition.Get(typeof(Exception));
    public static readonly ITypeDefinition Action = TypeDefinition.Get(typeof(Action));
    public static readonly ITypeDefinition FuncOfTask = TypeDefinition.Get(typeof(Func<Task>));
    public static readonly ITypeDefinition Attribute = TypeDefinition.Get(typeof(Attribute));
    public static readonly ITypeDefinition AttributeUsageAttribute = TypeDefinition.Get(typeof(AttributeUsageAttribute));
    public static readonly ITypeDefinition AttributeTargets = TypeDefinition.Get(typeof(AttributeTargets));
}
