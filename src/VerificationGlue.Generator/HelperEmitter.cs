using System.Globalization;
using System.Linq;
using System.Text;

namespace VerificationGlue.Generator;

/// <summary>Writes the file of the interceptors that add the line of each <c>[VerifyHelper]</c> call to failures inside it.</summary>
internal static class HelperEmitter
{
    public static string Redirects(FileRedirects file)
    {
        var text = new StringBuilder(GeneratedFiles.Header).Append(GeneratedFiles.InterceptsLocationDeclaration);
        text.Append("namespace ").Append(GeneratedFiles.GeneratedNamespace).Append("\n{\n    file static class Redirects\n    {\n");
        foreach (var redirect in file.Redirects)
        {
            var helper = redirect.Helper;
            var site = redirect.Line.ToString(CultureInfo.InvariantCulture) + "_" + redirect.Column.ToString(CultureInfo.InvariantCulture);
            var returnType = redirect.ReturnType ?? "void";
            text.Append("        [global::System.Runtime.CompilerServices.InterceptsLocation(")
                .Append(redirect.LocationVersion).Append(", ").Append(GeneratedFiles.Literal(redirect.LocationData)).Append(")]\n")
                .Append("        public static ").Append(returnType).Append(' ').Append("Redirect_").Append(site).Append('(');

            var parameters = redirect.Parameters.Select((parameter, index) =>
                (index == 0 && redirect.Kind == RedirectKind.Extension ? "this " : "") + Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
            if (redirect.Kind == RedirectKind.Instance)
            {
                parameters.Insert(0, "this " + redirect.ContainingType + " @this");
            }

            var arguments = redirect.Parameters.Select((parameter, index) => Argument(parameter.RefKind) + "p" + index).ToList();
            string call;
            if (helper.Access == HelperAccess.Accessor)
            {
                arguments.Insert(0, redirect.Kind == RedirectKind.Instance ? "@this" : "default!");
                call = "Call_" + site + "(" + string.Join(", ", arguments) + ")";
            }
            else
            {
                var receiver = redirect.Kind == RedirectKind.Instance ? "@this" : redirect.ContainingType;
                call = receiver + "." + redirect.Name + redirect.TypeArguments + "(" + string.Join(", ", arguments) + ")";
            }

            text.Append(string.Join(", ", parameters)).Append(')');
            text.Append("\n        {\n            using (global::VerificationGlue.VerifyHelperCall.Enter(")
                .Append(GeneratedFiles.Literal(GeneratedFiles.DisplayPath(helper.MappedPath, file.ProjectDirectory))).Append(", ")
                .Append(helper.MappedLine.ToString(CultureInfo.InvariantCulture)).Append("))\n            {\n                ")
                .Append(redirect.ReturnType is null ? "" : "return ").Append(call).Append(";\n            }\n        }\n\n");

            if (helper.Access == HelperAccess.Accessor)
            {
                var accessorParameters = redirect.Parameters.Select((parameter, index) => Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
                accessorParameters.Insert(0, redirect.ContainingType + " target");
                text.Append("        [global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.")
                    .Append(redirect.Kind == RedirectKind.Instance ? "Method" : "StaticMethod").Append(", Name = ").Append(GeneratedFiles.Literal(redirect.Name)).Append(")]\n")
                    .Append("        private static extern ").Append(returnType).Append(" Call_").Append(site).Append('(')
                    .Append(string.Join(", ", accessorParameters)).Append(");\n\n");
            }
        }

        return text.Append("    }\n}\n").ToString();
    }

    private static string Prefix(string refKind) => refKind.Length == 0 ? "" : refKind + " ";

    private static string Argument(string refKind) => refKind switch
    {
        "" => "",
        "ref readonly" => "in ",
        _ => refKind + " ",
    };
}
