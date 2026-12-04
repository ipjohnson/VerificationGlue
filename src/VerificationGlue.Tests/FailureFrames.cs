using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace VerificationGlue.Tests;

/// <summary>
/// The stack frames a failure record keeps, by "Frames of an exception" in docs/design/failure-record.md:
/// each frame in the user's code from the frame that threw to the test method. The user's code is every
/// assembly outside the .NET shared framework and our packages. Generated registration code is left out.
/// </summary>
internal static class FailureFrames
{
    private const string GeneratedNamespace = "VerificationGlue.Tests.Generated.";

    /// <summary>The suffix of the tier 3 copy of a method, which the record leaves out of the method's name.</summary>
    private const string RewriteSuffix = "__Verified";

    private static readonly HashSet<string> s_ours = new(StringComparer.Ordinal)
    {
        "VerificationGlue",
        "VerificationGlue.Mocks",
        "VerificationGlue.Tests",
        "VerificationGlue.Tests.AspNetCore",
        "VerificationGlue.Tests.DependencyInjection",
    };

    /// <summary>One kept frame: the method as <c>Namespace.Type.Method</c>, and its file and line when the stack trace has them.</summary>
    public readonly record struct Frame(string Method, string? File, int Line, bool InTestAssembly);

    /// <summary>True for an assembly of one of our packages.</summary>
    public static bool IsOurs(string assemblyName) => s_ours.Contains(assemblyName);

    /// <summary>True for an assembly of the .NET shared framework, by its name.</summary>
    public static bool IsFramework(string assemblyName) =>
        assemblyName is "System" or "mscorlib" or "netstandard" or "WindowsBase" ||
        assemblyName.StartsWith("System.", StringComparison.Ordinal) ||
        assemblyName.StartsWith("Microsoft.", StringComparison.Ordinal);

    /// <summary>
    /// The frames of <paramref name="exception"/> in the user's code, from the frame that threw. The
    /// frame of the test method is the last one kept.
    /// </summary>
    public static List<Frame> Of(Exception exception, TestDescriptor test)
    {
        var kept = new List<Frame>();
        var testAssembly = test.TestClass.Assembly.GetName().Name;
        var testClasses = new HashSet<string>(StringComparer.Ordinal);
        for (var type = test.TestClass; type is not null && type != typeof(object); type = type.BaseType)
        {
            testClasses.Add(type.FullName ?? type.Name);
        }

        foreach (var frame in new StackTrace(exception, fNeedFileInfo: true).GetFrames())
        {
            if (Describe(frame) is not { } method)
            {
                continue;
            }

            var (assembly, type, name) = method;
            if (assembly is null || IsFramework(assembly) || IsOurs(assembly) || type.StartsWith(GeneratedNamespace, StringComparison.Ordinal))
            {
                continue;
            }

            var (outer, source) = SourceName(type, name);
            var file = frame.GetFileName();
            var written = source.EndsWith(RewriteSuffix, StringComparison.Ordinal) ? source.Substring(0, source.Length - RewriteSuffix.Length) : source;
            kept.Add(new Frame(outer.Replace('+', '.') + "." + written,string.IsNullOrEmpty(file) ? null : file, frame.GetFileLineNumber(), assembly == testAssembly));
            if (testClasses.Contains(outer) && IsTestMethod(type, name, source, test.MethodName))
            {
                break;
            }
        }

        return kept;
    }

    /// <summary>
    /// The method's own frame or the <c>MoveNext</c> of its state machine. A lambda or a local function
    /// inside the test method is not the test method, so the frames below it are kept.
    /// </summary>
    private static bool IsTestMethod(string type, string name, string source, string testMethod) =>
        (source == testMethod || source.StartsWith(testMethod + "__", StringComparison.Ordinal)) &&
        (!name.StartsWith("<", StringComparison.Ordinal) || (name == "MoveNext" && type.Contains("+<", StringComparison.Ordinal)));

    /// <summary>
    /// The type that declares the source method and the method's name as written, for a method the
    /// compiler wrote for a lambda, a local function or a state machine.
    /// </summary>
    private static (string Type, string Name) SourceName(string type, string name)
    {
        var outer = type;
        string? fromType = null;
        var nested = outer.IndexOf("+<", StringComparison.Ordinal);
        if (nested >= 0)
        {
            var close = outer.IndexOf('>', nested);
            fromType = close > nested + 2 ? outer.Substring(nested + 2, close - nested - 2) : null;
            outer = outer.Substring(0, nested);
        }

        if (name.StartsWith("<", StringComparison.Ordinal) && name.IndexOf('>') is > 1 and var end)
        {
            return (outer, name.Substring(1, end - 1));
        }

        return (outer, name == "MoveNext" && !string.IsNullOrEmpty(fromType) ? fromType! : name);
    }

#if NET9_0_OR_GREATER
    private static (string? Assembly, string Type, string Name)? Describe(StackFrame frame) =>
        DiagnosticMethodInfo.Create(frame) is { } method
            ? (method.DeclaringAssemblyName is { } assembly ? new System.Reflection.AssemblyName(assembly).Name : null, method.DeclaringTypeName ?? "", method.Name)
            : null;
#else
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A frame whose method the trimmer removed is left out of the record.")]
    private static (string? Assembly, string Type, string Name)? Describe(StackFrame frame) =>
        frame.GetMethod() is { DeclaringType: { } type } method
            ? (type.Assembly.GetName().Name, type.FullName ?? type.Name, method.Name)
            : null;
#endif

    /// <summary>A frame as a line of the record: its file and line, when it has them, before its method.</summary>
    public static string Text(Frame frame, RecordPaths paths) =>
        frame.File is null
            ? frame.Method
            : paths.Relative(frame.File) + ":" + frame.Line.ToString(CultureInfo.InvariantCulture) + "  " + frame.Method;
}
