using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Shop.Tests;

// begin-snippet: own-process-middleware
/// <summary>
/// Creates a folder in the runner's process before the child starts, passes its path to the child in
/// <c>SHOP_EXPORT_FOLDER</c>, and deletes the folder after the child exits.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TempFolderAttribute : Attribute, IOwnProcessMiddleware
{
    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        var folder = Directory.CreateTempSubdirectory("shop-export-");
        context.Environment["SHOP_EXPORT_FOLDER"] = folder.FullName;
        context.Output.WriteLine($"Created {folder.FullName}");
        try
        {
            await next();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
// end-snippet

// begin-snippet: own-process-middleware-test
public partial class ExportTests
{
    [VerifyTest]
    [OwnProcess]
    [TempFolder]
    public void Writes_the_export_to_the_folder_from_the_environment()
    {
        var folder = Environment.GetEnvironmentVariable("SHOP_EXPORT_FOLDER")!;
        File.WriteAllText(Path.Combine(folder, "orders.csv"), "id,total\n1,10\n");

        Verify(File.ReadAllText(Path.Combine(folder, "orders.csv")) == "id,total\n1,10\n");
    }
}
// end-snippet
