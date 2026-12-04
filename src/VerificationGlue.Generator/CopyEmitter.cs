using System.Globalization;
using System.Linq;
using System.Text;

namespace VerificationGlue.Generator;

/// <summary>
/// Writes the file of one tier 3 copy, and the file of the interceptors that send direct calls to
/// copies and add the line of each <c>[VerifyHelper]</c> call to failures inside it.
/// </summary>
/// <remarks>
/// These files are written as text, not with CSharpAuthor. The copy is mostly user text with
/// <c>#line</c> directives, and it repeats the source file's using directives, aliases and
/// namespace nesting, which CSharpAuthor 2.0.0 does not write.
/// </remarks>
internal static class CopyEmitter
{
    public const char PathMarker = '\u0001';

    public static string Copy(MethodModel method, string projectDirectory)
    {
        var text = new StringBuilder(GeneratedFiles.Header);
        var closers = new StringBuilder();
        foreach (var ns in method.Namespaces)
        {
            if (ns.Name is not null)
            {
                text.Append("namespace ").Append(ns.Name).Append(ns.FileScoped ? ";\n" : "\n{\n");
                if (!ns.FileScoped)
                {
                    closers.Insert(0, "}\n");
                }
            }

            foreach (var directive in ns.Usings)
            {
                text.Append(directive).Append('\n');
            }
        }

        foreach (var type in method.Types)
        {
            text.Append(PartialDeclaration(type.Keyword)).Append(' ').Append(type.Name).Append("\n{\n");
            closers.Insert(0, "}\n");
        }

        text.Append(method.Signature).Append(ResolvePaths(method.Body, projectDirectory)).Append('\n').Append(closers);
        return text.ToString();
    }

    public static string Redirects(FileRedirects file)
    {
        var text = new StringBuilder(GeneratedFiles.Header).Append(GeneratedFiles.InterceptsLocationDeclaration);
        text.Append("namespace ").Append(GeneratedFiles.GeneratedNamespace).Append("\n{\n    file static class Redirects\n    {\n");
        foreach (var redirect in file.Redirects)
        {
            var site = redirect.Line.ToString(CultureInfo.InvariantCulture) + "_" + redirect.Column.ToString(CultureInfo.InvariantCulture);
            var returnType = redirect.ReturnType ?? "void";
            text.Append("        [global::System.Runtime.CompilerServices.InterceptsLocation(")
                .Append(redirect.LocationVersion).Append(", ").Append(CopyBuilder.Literal(redirect.LocationData)).Append(")]\n")
                .Append("        public static ").Append(returnType).Append(' ').Append("Redirect_").Append(site).Append('(');

            var parameters = redirect.Parameters.Select((parameter, index) =>
                (index == 0 && redirect.Kind == RedirectKind.Extension ? "this " : "") + Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
            if (redirect.Kind == RedirectKind.Instance)
            {
                parameters.Insert(0, "this " + redirect.ContainingType + " @this");
            }

            var arguments = redirect.Parameters.Select((parameter, index) => Argument(parameter.RefKind) + "p" + index).ToList();
            string call;
            if (!redirect.CallsCopy && redirect.Helper?.Access == HelperAccess.Accessor)
            {
                arguments.Insert(0, redirect.Kind == RedirectKind.Instance ? "@this" : "default!");
                call = "Call_" + site + "(" + string.Join(", ", arguments) + ")";
            }
            else
            {
                var receiver = redirect.Kind == RedirectKind.Instance ? "@this" : redirect.ContainingType;
                call = receiver + "." + redirect.Name + (redirect.CallsCopy ? Shared.VerifyRewriteRules.Suffix : "") + redirect.TypeArguments +
                       "(" + string.Join(", ", arguments) + ")";
            }

            text.Append(string.Join(", ", parameters)).Append(')');
            if (redirect.Helper is not { } helper)
            {
                text.Append(" => ").Append(call).Append(";\n\n");
                continue;
            }

            text.Append("\n        {\n            using (global::VerificationGlue.VerifyHelperCall.Enter(")
                .Append(CopyBuilder.Literal(GeneratedFiles.DisplayPath(helper.MappedPath, file.ProjectDirectory))).Append(", ")
                .Append(helper.MappedLine.ToString(CultureInfo.InvariantCulture)).Append("))\n            {\n                ")
                .Append(redirect.ReturnType is null ? "" : "return ").Append(call).Append(";\n            }\n        }\n\n");

            if (!redirect.CallsCopy && helper.Access == HelperAccess.Accessor)
            {
                var accessorParameters = redirect.Parameters.Select((parameter, index) => Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
                accessorParameters.Insert(0, redirect.ContainingType + " target");
                text.Append("        [global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.")
                    .Append(redirect.Kind == RedirectKind.Instance ? "Method" : "StaticMethod").Append(", Name = ").Append(CopyBuilder.Literal(redirect.Name)).Append(")]\n")
                    .Append("        private static extern ").Append(returnType).Append(" Call_").Append(site).Append('(')
                    .Append(string.Join(", ", accessorParameters)).Append(");\n\n");
            }
        }

        return text.Append("    }\n}\n").ToString();
    }

    /// <summary>Replaces each marked path with the literal path that a message shows.</summary>
    private static string ResolvePaths(string body, string projectDirectory)
    {
        var text = new StringBuilder(body.Length);
        var position = 0;
        while (true)
        {
            var start = body.IndexOf(PathMarker, position);
            if (start < 0)
            {
                return text.Append(body, position, body.Length - position).ToString();
            }

            var end = body.IndexOf(PathMarker, start + 1);
            text.Append(body, position, start - position);
            text.Append(CopyBuilder.Literal(GeneratedFiles.DisplayPath(body.Substring(start + 1, end - start - 1), projectDirectory)));
            position = end + 1;
        }
    }

    /// <summary><c>static</c>, <c>readonly</c> and <c>ref</c> go before <c>partial</c>, and the type keyword after it.</summary>
    private static string PartialDeclaration(string keyword)
    {
        var parts = keyword.Split(' ');
        var modifiers = parts.Where(part => part is "static" or "readonly" or "ref");
        var rest = parts.Where(part => part is not ("static" or "readonly" or "ref"));
        return string.Join(" ", modifiers.Concat(new[] { "partial" }).Concat(rest));
    }

    private static string Prefix(string refKind) => refKind.Length == 0 ? "" : refKind + " ";

    private static string Argument(string refKind) => refKind switch
    {
        "" => "",
        "ref readonly" => "in ",
        _ => refKind + " ",
    };
}
