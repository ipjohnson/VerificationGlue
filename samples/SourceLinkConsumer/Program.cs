using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VerificationGlue;
using VerificationGlue.Fluent;

// Usage: SourceLinkConsumer <VerificationGlue .snupkg> <repository root> <commit>
// Exits with 1 when the debugger could not step into VerifySyntax.Throws from the package.
if (args.Length != 3)
{
    Console.Error.WriteLine("usage: SourceLinkConsumer <VerificationGlue .snupkg> <repository root> <commit>");
    return 2;
}
var (symbolPackage, repositoryRoot, commit) = (args[0], args[1], args[2]);
var sourceUrlPrefix = $"https://raw.githubusercontent.com/ipjohnson/VerificationGlue/{commit}/";
var sourceLinkKind = new Guid("CC110556-A091-4D38-9FEC-25AB9A351A6A");
var embeddedSourceKind = new Guid("0E8A571B-6926-466E-B4AD-8AB04611F5FE");
var sha256 = new Guid("8829D00F-11B8-4213-878B-770E8597AC16");

var throws = typeof(VerifySyntax).GetMethod(nameof(VerifySyntax.Throws), 1, [typeof(Action), typeof(string), typeof(string), typeof(int)])!;
throws.DeclaringType.Should().Be(typeof(VerifySyntax));

// The debugger reads the name and ID of the PDB from the CodeView entry of the loaded assembly.
var assemblyPath = throws.Module.Assembly.Location;
using var peReader = new PEReader(File.OpenRead(assemblyPath));
var codeViewEntry = peReader.ReadDebugDirectory().Single(entry => entry.Type == DebugDirectoryEntryType.CodeView);
var codeView = peReader.ReadCodeViewDebugDirectoryData(codeViewEntry);
var pdbName = Path.GetFileName(codeView.Path.Replace('\\', '/'));
var pdbId = new BlobContentId(codeView.Guid, codeViewEntry.Stamp);

// A symbol server finds the PDB by that name and ID. nuget.org serves the PDBs of the .snupkg.
using var archive = ZipFile.OpenRead(symbolPackage);
MetadataReaderProvider? pdbProvider = null;
foreach (var entry in archive.Entries.Where(entry => entry.Name == pdbName))
{
    var bytes = new MemoryStream();
    using (var stream = entry.Open())
    {
        stream.CopyTo(bytes);
    }
    bytes.Position = 0;
    var provider = MetadataReaderProvider.FromPortablePdbStream(bytes);
    if (new BlobContentId(provider.GetMetadataReader().DebugMetadataHeader!.Id) == pdbId)
    {
        pdbProvider = provider;
        break;
    }
    provider.Dispose();
}
if (pdbProvider is null)
{
    return Fail($"{symbolPackage} has no {pdbName} with the ID in {assemblyPath}");
}
using var _ = pdbProvider;
var pdb = pdbProvider.GetMetadataReader();

string? sourceLinkJson = null;
foreach (var handle in pdb.GetCustomDebugInformation(EntityHandle.ModuleDefinition))
{
    var information = pdb.GetCustomDebugInformation(handle);
    if (pdb.GetGuid(information.Kind) == sourceLinkKind)
    {
        sourceLinkJson = Encoding.UTF8.GetString(pdb.GetBlobBytes(information.Value));
    }
}
if (sourceLinkJson is null)
{
    return Fail($"{pdbName} has no Source Link map");
}
var sourceLinkMap = JsonDocument.Parse(sourceLinkJson).RootElement.GetProperty("documents")
    .EnumerateObject().Select(pair => (Path: pair.Name, Url: pair.Value.GetString()!)).ToList();

// The debugger maps the document of the method it steps into to a URL, downloads it, and shows it
// when its SHA-256 matches the hash in the PDB. The file in the repository root stands for the download.
var method = pdb.GetMethodDebugInformation(MetadataTokens.MethodDefinitionHandle(throws.MetadataToken));
var firstLine = method.GetSequencePoints().First(point => !point.IsHidden);
var throwsDocument = pdb.GetDocument(firstLine.Document);
var throwsUrl = SourceUrl(pdb.GetString(throwsDocument.Name));
if (throwsUrl != sourceUrlPrefix + "src/VerificationGlue/VerifySyntax.cs")
{
    return Fail($"VerifySyntax.Throws maps to {throwsUrl ?? "no URL"}, not to src/VerificationGlue/VerifySyntax.cs at {commit}");
}
var throwsLines = File.ReadAllLines(Path.Combine(repositoryRoot, "src/VerificationGlue/VerifySyntax.cs"));
var stepLine = throwsLines[firstLine.StartLine - 1].Trim();
if (!stepLine.Contains("VerifyFailure.Throws<T>(action, expression, file, line);", StringComparison.Ordinal))
{
    return Fail($"the first line of VerifySyntax.Throws in the PDB is line {firstLine.StartLine}, \"{stepLine}\", which is not in its body");
}

// Every other document is in the PDB or maps to a file at the commit, so each method of the package steps into its source.
var mapped = 0;
var embedded = 0;
foreach (var handle in pdb.Documents)
{
    var document = pdb.GetDocument(handle);
    var name = pdb.GetString(document.Name);
    if (pdb.GetCustomDebugInformation(handle).Any(information => pdb.GetGuid(pdb.GetCustomDebugInformation(information).Kind) == embeddedSourceKind))
    {
        embedded++;
        continue;
    }
    var url = SourceUrl(name);
    if (url is null || !url.StartsWith(sourceUrlPrefix, StringComparison.Ordinal))
    {
        return Fail($"{name} is not in the PDB and maps to {url ?? "no URL"}, not to a file at {commit}");
    }
    var file = Path.Combine(repositoryRoot, Uri.UnescapeDataString(url[sourceUrlPrefix.Length..]));
    if (pdb.GetGuid(document.HashAlgorithm) != sha256)
    {
        return Fail($"{name} has no SHA-256 hash in the PDB");
    }
    if (!File.Exists(file) || !SHA256.HashData(File.ReadAllBytes(file)).AsSpan().SequenceEqual(pdb.GetBlobBytes(document.Hash)))
    {
        return Fail($"{url} does not match {file}, so the debugger would not show it");
    }
    mapped++;
}

Console.WriteLine($"VerifySyntax.Throws steps into {throwsUrl} at line {firstLine.StartLine}: {stepLine}");
Console.WriteLine($"{pdbName} maps {mapped} documents to {sourceUrlPrefix} and embeds {embedded}");
return 0;

string? SourceUrl(string path)
{
    path = path.Replace('\\', '/');
    var best = (Length: -1, Url: (string?)null);
    foreach (var (pattern, url) in sourceLinkMap)
    {
        var key = pattern.Replace('\\', '/');
        if (key.EndsWith('*'))
        {
            var prefix = key[..^1];
            if (path.StartsWith(prefix, StringComparison.Ordinal) && prefix.Length > best.Length)
            {
                best = (prefix.Length, url.Replace("*", path[prefix.Length..]));
            }
        }
        else if (path == key && key.Length > best.Length)
        {
            best = (key.Length, url);
        }
    }
    return best.Url;
}

static int Fail(string message)
{
    Console.Error.WriteLine($"SourceLinkConsumer: {message}");
    return 1;
}
