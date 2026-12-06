using System.Globalization;
using System.Linq;
using System.Text;

namespace VerificationGlue.Generator;

/// <summary>Writes the file of the interceptors that add the line of each <c>[VerifyHelper]</c> call to failures inside it.</summary>
internal static class HelperEmitter
{
    public const string FileSuffix = "Helpers.g.cs";

    public static string Interceptors(FileHelperCalls file)
    {
        var text = new StringBuilder(GeneratedFiles.Header).Append(GeneratedFiles.InterceptsLocationDeclaration);
        text.Append("namespace ").Append(GeneratedFiles.GeneratedNamespace).Append("\n{\n    file static class HelperCalls\n    {\n");
        foreach (var call in file.Calls)
        {
            var site = call.Line.ToString(CultureInfo.InvariantCulture) + "_" + call.Column.ToString(CultureInfo.InvariantCulture);
            var returnType = call.ReturnType ?? "void";
            text.Append("        [global::System.Runtime.CompilerServices.InterceptsLocation(")
                .Append(call.LocationVersion).Append(", ").Append(GeneratedFiles.Literal(call.LocationData)).Append(")]\n")
                .Append("        public static ").Append(returnType).Append(' ').Append("Helper_").Append(site).Append('(');

            var parameters = call.Parameters.Select((parameter, index) =>
                (index == 0 && call.Kind == HelperKind.Extension ? "this " : "") + Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
            if (call.Kind == HelperKind.Instance)
            {
                parameters.Insert(0, "this " + call.ContainingType + " @this");
            }

            var arguments = call.Parameters.Select((parameter, index) => Argument(parameter.RefKind) + "p" + index).ToList();
            string target;
            if (call.Access == HelperAccess.Accessor)
            {
                arguments.Insert(0, call.Kind == HelperKind.Instance ? "@this" : "default!");
                target = "Call_" + site + "(" + string.Join(", ", arguments) + ")";
            }
            else
            {
                var receiver = call.Kind == HelperKind.Instance ? "@this" : call.ContainingType;
                target = receiver + "." + call.Name + call.TypeArguments + "(" + string.Join(", ", arguments) + ")";
            }

            text.Append(string.Join(", ", parameters)).Append(')');
            text.Append("\n        {\n            using (global::VerificationGlue.VerifyHelperCall.Enter(")
                .Append(GeneratedFiles.Literal(GeneratedFiles.DisplayPath(call.MappedPath, file.ProjectDirectory))).Append(", ")
                .Append(call.MappedLine.ToString(CultureInfo.InvariantCulture)).Append("))\n            {\n                ")
                .Append(call.ReturnType is null ? "" : "return ").Append(target).Append(";\n            }\n        }\n\n");

            if (call.Access == HelperAccess.Accessor)
            {
                var accessorParameters = call.Parameters.Select((parameter, index) => Prefix(parameter.RefKind) + parameter.Type + " p" + index).ToList();
                accessorParameters.Insert(0, call.ContainingType + " target");
                text.Append("        [global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.")
                    .Append(call.Kind == HelperKind.Instance ? "Method" : "StaticMethod").Append(", Name = ").Append(GeneratedFiles.Literal(call.Name)).Append(")]\n")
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
