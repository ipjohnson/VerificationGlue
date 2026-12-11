using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// A process that runs one test for a parent runner: the record file it writes, the UID of its test,
/// and the attempt it runs. <see cref="ChildProcessOption"/> reads it from the command line.
/// </summary>
internal sealed record ChildMode(string RecordPath, string Uid, int Attempt)
{
    public const string ChildOptionName = "vg-child";

    public const string AttemptOptionName = "vg-child-attempt";

    /// <summary>MTP's option that selects tests by UID.</summary>
    public const string FilterUidOptionName = "filter-uid";

    /// <summary>
    /// True when <paramref name="test"/> is the registered test that <see cref="Uid"/> names, or the method
    /// whose runtime data sources give the row that it names, so only that method's sources run.
    /// </summary>
    public bool Selects(TestDescriptor test) =>
        string.Equals(test.Uid, Uid, StringComparison.Ordinal) ||
        (test.CreateDataSources is not null && Uid.StartsWith(test.Uid + "#", StringComparison.Ordinal));

    /// <summary>Parses <c>&lt;attempt&gt;/&lt;max&gt;</c>, two whole numbers with 1 &lt;= attempt &lt;= max.</summary>
    public static bool TryParseAttempt(string text, out int attempt)
    {
        attempt = 0;
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 &&
            int.TryParse(text.AsSpan(0, slash), NumberStyles.None, CultureInfo.InvariantCulture, out attempt) &&
            int.TryParse(text.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var max) &&
            attempt >= 1 && attempt <= max;
    }
}

/// <summary>Receives what a test writes to its output as it writes it.</summary>
internal interface ITestOutputSink
{
    void Write(string text, bool error);

    void Add(TestFile file);
}

/// <summary>
/// Writes the record file of a child process: one JSON object per line, each flushed to the operating
/// system at once, so the records survive a crash of the process. docs/design/processes.md gives the format.
/// </summary>
internal sealed class ChildRecordWriter : ITestOutputSink, IDisposable
{
    public const int Version = 1;

    private static readonly JsonWriterOptions s_options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly object _gate = new();
    private readonly FileStream _file;
    private readonly ArrayBufferWriter<byte> _buffer = new();
    private readonly StringBuilder _output = new();
    private readonly StringBuilder _error = new();
    private bool _outputClosed;

    public ChildRecordWriter(string path, int attempt)
    {
        Attempt = attempt;
        _file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete);
    }

    /// <summary>The attempt that the child runs, from 1.</summary>
    public int Attempt { get; }

    public void Start(string uid) => Write(writer =>
    {
        writer.WriteString("record", "start");
        writer.WriteNumber("version", Version);
        writer.WriteString("uid", uid);
        writer.WriteNumber("attempt", Attempt);
    });

    public void Missing(string uid) => Write(writer =>
    {
        writer.WriteString("record", "missing");
        writer.WriteNumber("version", Version);
        writer.WriteString("uid", uid);
    });

    /// <summary>
    /// Writes the result. <paramref name="record"/> is the failure record that the published explanation
    /// holds, or null when the explanation is the failure's message. <paramref name="failureRecord"/> is the
    /// record of the JSON file, or null when the test did not fail. <paramref name="checks"/> is the number of
    /// checks the test method ran.
    /// </summary>
    public void Result(string state, DateTimeOffset start, TimeSpan duration, string? skipReason, string? record, TimeSpan? timeLimit, IReadOnlyList<Exception> failures, RecordNode? failureRecord = null, int checks = 0) => Write(writer =>
    {
        writer.WriteString("record", "result");
        writer.WriteString("state", state);
        writer.WriteString("start", start.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        writer.WriteString("duration", duration.ToString("c", CultureInfo.InvariantCulture));
        writer.WriteNumber("checks", checks);
        writer.WriteString("skipReason", skipReason);
        writer.WriteString("explanation", record);
        if (timeLimit is { } limit)
        {
            writer.WriteNumber("timeLimit", (long)limit.TotalMilliseconds);
        }

        WriteFailures(writer, failures);
        if (failureRecord is not null)
        {
            writer.WritePropertyName("failureRecord");
            failureRecord.WriteTo(writer);
        }
    });

    public void Scope(string kind, string uid, IReadOnlyList<Exception> failures) => Write(writer =>
    {
        writer.WriteString("record", "scope");
        writer.WriteString("kind", kind);
        writer.WriteString("uid", uid);
        WriteFailures(writer, failures);
    });

    public void End() => Write(writer => writer.WriteString("record", "end"));

    /// <summary>Writes each complete line of output as an <c>output</c> record, and keeps the rest until the next line ends.</summary>
    public void Write(string text, bool error)
    {
        lock (_gate)
        {
            if (_outputClosed)
            {
                return;
            }

            var pending = error ? _error : _output;
            pending.Append(text);
            var lastLine = text.LastIndexOf('\n');
            if (lastLine < 0)
            {
                return;
            }

            var length = pending.Length - (text.Length - lastLine - 1);
            WriteOutput(pending.ToString(0, length), error);
            pending.Remove(0, length);
        }
    }

    public void Add(TestFile file) => Write(writer =>
    {
        writer.WriteString("record", "file");
        writer.WriteString("path", file.Path);
        writer.WriteString("description", file.Description);
    });

    /// <summary>Writes the output that does not end with a new line, and drops any output after it.</summary>
    public void CloseOutput()
    {
        lock (_gate)
        {
            if (_output.Length > 0)
            {
                WriteOutput(_output.ToString(), false);
            }

            if (_error.Length > 0)
            {
                WriteOutput(_error.ToString(), true);
            }

            _output.Clear();
            _error.Clear();
            _outputClosed = true;
        }
    }

    public void Dispose() => _file.Dispose();

    private void WriteOutput(string text, bool error) => Write(writer =>
    {
        writer.WriteString("record", "output");
        writer.WriteString("text", text);
        if (error)
        {
            writer.WriteBoolean("error", true);
        }
    });

    private static void WriteFailures(Utf8JsonWriter writer, IReadOnlyList<Exception> failures)
    {
        writer.WriteStartArray("failures");
        foreach (var failure in failures)
        {
            writer.WriteStartObject();
            writer.WriteString("type", failure.GetType().FullName);
            writer.WriteString("name", failure.GetType().Name);
            writer.WriteString("message", failure.Message);
            writer.WriteString("stackTrace", failure.StackTrace);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private void Write(Action<Utf8JsonWriter> write)
    {
        lock (_gate)
        {
            _buffer.Clear();
            using (var writer = new Utf8JsonWriter(_buffer, s_options))
            {
                writer.WriteStartObject();
                write(writer);
                writer.WriteEndObject();
            }

            _file.Write(_buffer.WrittenSpan);
            _file.WriteByte((byte)'\n');
            _file.Flush();
        }
    }
}

/// <summary>Reads the record file of a child process as the child writes it. A line the child has not finished waits for the next read.</summary>
internal sealed class ChildRecordReader(string path, TestOutput output)
{
    private readonly MemoryStream _pending = new();
    private long _offset;

    public bool Started { get; private set; }

    public bool Ended { get; private set; }

    public bool Missing { get; private set; }

    /// <summary>The version of a <c>start</c> or <c>missing</c> record that this runner does not read, or null.</summary>
    public long? UnknownVersion { get; private set; }

    public ChildResult? Result { get; private set; }

    /// <summary>The failures of each class or assembly scope whose disposal failed in the child.</summary>
    public List<Exception> ScopeFailures { get; } = [];

    /// <summary>Reads the records the child has added since the last read. Output goes to the test's output as it is read.</summary>
    public void ReadNew()
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Seek(_offset, SeekOrigin.Begin);
            stream.CopyTo(_pending);
            _offset = stream.Position;
        }
        catch (IOException)
        {
            return;
        }

        var bytes = _pending.GetBuffer().AsSpan(0, (int)_pending.Length);
        var consumed = 0;
        int newLine;
        while ((newLine = bytes[consumed..].IndexOf((byte)'\n')) >= 0)
        {
            Read(bytes.Slice(consumed, newLine));
            consumed += newLine + 1;
        }

        var rest = bytes[consumed..].ToArray();
        _pending.SetLength(0);
        _pending.Write(rest);
    }

    private void Read(ReadOnlySpan<byte> line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line.ToArray());
        }
        catch (JsonException)
        {
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            switch (root.GetProperty("record").GetString())
            {
                case "start":
                    Started = true;
                    CheckVersion(root);
                    break;
                case "missing":
                    Missing = true;
                    CheckVersion(root);
                    break;
                case "output":
                    output.Write(root.GetProperty("text").GetString() ?? "", root.TryGetProperty("error", out var error) && error.GetBoolean());
                    break;
                case "file":
                    output.Add(new TestFile(root.GetProperty("path").GetString()!, root.GetProperty("description").GetString()));
                    break;
                case "result":
                    Result = new ChildResult(
                        root.GetProperty("state").GetString()!,
                        root.GetProperty("skipReason").GetString(),
                        root.GetProperty("explanation").GetString(),
                        root.TryGetProperty("timeLimit", out var limit) ? TimeSpan.FromMilliseconds(limit.GetInt64()) : null,
                        Failures(root, null),
                        root.TryGetProperty("failureRecord", out var failureRecord) ? RecordNode.From(failureRecord) : null,
                        root.TryGetProperty("checks", out var checks) ? checks.GetInt32() : 0);
                    break;
                case "scope":
                    ScopeFailures.AddRange(Failures(root, $"Disposing the {root.GetProperty("kind").GetString()} scope {root.GetProperty("uid").GetString()} in the child process failed: "));
                    break;
                case "end":
                    Ended = true;
                    break;
            }
        }
    }

    private void CheckVersion(JsonElement root)
    {
        if (root.GetProperty("version").GetInt64() is var version && version != ChildRecordWriter.Version)
        {
            UnknownVersion = version;
        }
    }

    private static List<Exception> Failures(JsonElement root, string? prefix) =>
        root.GetProperty("failures").EnumerateArray()
            .Select(failure => (Exception)new ChildTestFailureException(
                failure.GetProperty("type").GetString() ?? "",
                failure.GetProperty("name").GetString() ?? "",
                prefix + failure.GetProperty("message").GetString(),
                failure.GetProperty("stackTrace").GetString()))
            .ToList();
}

/// <summary>The <c>result</c> record of a child process.</summary>
internal sealed record ChildResult(string State, string? SkipReason, string? Explanation, TimeSpan? TimeLimit, IReadOnlyList<Exception> Failures, RecordNode? FailureRecord, int Checks);

/// <summary>
/// The state that a child process reported for its test, or that the runner decided when the child did
/// not report one: <c>passed</c>, <c>failed</c>, <c>error</c>, <c>skipped</c> or <c>timedOut</c>.
/// <see cref="Record"/> is the explanation to publish in place of the failure's message, or null.
/// <see cref="FailureRecord"/> is the record of the JSON file that the child wrote, or null.
/// <see cref="Checks"/> is the number of checks the test method ran in the child.
/// </summary>
internal sealed record ChildReport(string State, string? Record, TimeSpan? TimeLimit, RecordNode? FailureRecord = null, int Checks = 0);

/// <summary>
/// A failure that a child process read from its test. <see cref="TypeName"/> is the full name of the
/// exception's type in the child, and <see cref="Name"/> its name without the namespace.
/// </summary>
internal sealed class ChildTestFailureException(string typeName, string name, string message, string? stackTrace) : Exception(message)
{
    public string TypeName => typeName;

    public string Name => name;

    public override string? StackTrace => stackTrace;
}

/// <summary>A failure that the runner found in a child process, such as a crash, rather than one the test reported.</summary>
internal sealed class ChildProcessException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Starts a child process of the test executable for each attempt of a test with <c>[OwnProcess]</c> and
/// turns its records into the test's outcome. It holds the environment and the directory of the runner
/// from the start of the session, and the folder of the record files.
/// </summary>
internal sealed class ChildProcesses
{
    /// <summary>How much of each of the child's standard output and error a crash report keeps: the first half and the last half.</summary>
    private const int TailLength = 16 * 1024;

    private static readonly TimeSpan s_poll = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan s_exitAfterEnd = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_exitAfterCancel = TimeSpan.FromSeconds(10);

    private readonly string _fileName;
    private readonly string[] _leadingArguments;
    private readonly KeyValuePair<string, string>[] _environment;
    private readonly KeyValuePair<string, string>[] _runParameters;
    private readonly string _directory;
    private readonly string _resultsDirectory;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "vg-children-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

    private ChildProcesses(
        string fileName, string[] leadingArguments, KeyValuePair<string, string>[] environment, KeyValuePair<string, string>[] runParameters, string directory, string resultsDirectory)
    {
        _fileName = fileName;
        _leadingArguments = leadingArguments;
        _environment = environment;
        _runParameters = runParameters;
        _directory = directory;
        _resultsDirectory = resultsDirectory;
    }

    /// <summary>
    /// Reads the executable, the environment and the current directory of this process, and the run
    /// parameters that each child gets as a <c>--test-parameter</c>. When the process is the <c>dotnet</c>
    /// host, the child gets the entry assembly as its first argument. The variables whose names start with
    /// <c>TESTINGPLATFORM_</c> are left out, because MTP sets them to connect its own processes, and a child
    /// that inherits them would connect to the runner's host.
    /// </summary>
    public static ChildProcesses Snapshot(string resultsDirectory, IReadOnlyDictionary<string, string> runParameters)
    {
        var fileName = Environment.ProcessPath ?? throw new InvalidOperationException("The runner cannot start a child process, because Environment.ProcessPath is null.");
        var leading = Path.GetFileNameWithoutExtension(fileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? new[] { Path.Combine(AppContext.BaseDirectory, Assembly.GetEntryAssembly()?.GetName().Name + ".dll") }
            : [];
        var environment = new List<KeyValuePair<string, string>>();
        foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
        {
            if (variable.Key is string name && variable.Value is string value && !name.StartsWith("TESTINGPLATFORM_", StringComparison.OrdinalIgnoreCase))
            {
                environment.Add(new(name, value));
            }
        }

        return new ChildProcesses(fileName, leading, [.. environment], [.. runParameters], Directory.GetCurrentDirectory(), Path.GetFullPath(resultsDirectory));
    }

    /// <summary>Deletes the folder of the record files.</summary>
    public void Delete()
    {
        try
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file a child still holds keeps the folder. The temporary directory is cleaned elsewhere.
        }
    }

    /// <summary>
    /// Runs one attempt of <paramref name="test"/> in a child process, inside each <see cref="IOwnProcessMiddleware"/>
    /// of the test, and waits for the middleware to return. The child's output goes to <paramref name="output"/> as
    /// the child writes it. The outcome's timing covers the middleware and the child.
    /// </summary>
    public async Task<TestOutcome> RunAsync(TestDescriptor test, int attempt, TestOutput output, DateTimeOffset start, Stopwatch watch, CancellationToken cancellationToken)
    {
        var context = new OwnProcessContext(test, attempt, output, ChildEnvironment(), _directory, cancellationToken);
        var started = false;
        (ChildReport Report, List<Exception> Failures, string? SkipReason)? child = null;
        Func<ValueTask> next = async () =>
        {
            if (started)
            {
                throw new InvalidOperationException("An IOwnProcessMiddleware called next more than once. Each attempt of a test runs one child process.");
            }

            started = true;
            child = await RunChildAsync(test, attempt, output, context, cancellationToken);
        };
        var middleware = Middleware(test);
        for (var i = middleware.Count - 1; i >= 0; i--)
        {
            var current = middleware[i];
            var inner = next;
            next = () => current.InvokeAsync(context, inner);
        }

        var failures = new List<Exception>();
        try
        {
            await next();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        output.End();
        if (child is not { } ran)
        {
            if (failures.Count == 0)
            {
                failures.Add(new ChildProcessException("No child process started, because an IOwnProcessMiddleware returned without calling next."));
            }

            return Outcome(new ChildReport("error", null, null), failures, null);
        }

        var (report, testFailures, skipReason) = ran;
        if (failures.Count > 0)
        {
            report = report with
            {
                State = report.State is "passed" or "skipped" ? "error" : report.State,
                Record = report.Record is { } record ? record + string.Concat(failures.Select(failure => "\n\n" + failure.FailureTypeName() + ": " + failure.Message)) : null,
            };
            testFailures.AddRange(failures);
        }

        return Outcome(report, testFailures, skipReason);

        TestOutcome Outcome(ChildReport childReport, List<Exception> all, string? skip) =>
            new(all, output, all.Count == 0 ? skip : null) { Start = start, Duration = watch.Elapsed, Child = childReport, Checks = childReport.Checks };
    }

    /// <summary>
    /// The environment of the runner at the start of the run, which a child starts with unless middleware
    /// changes it. Names ignore case on Windows, as they do in its environment.
    /// </summary>
    private Dictionary<string, string?> ChildEnvironment()
    {
        var environment = new Dictionary<string, string?>(_environment.Length, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var (name, value) in _environment)
        {
            environment[name] = value;
        }

        return environment;
    }

    /// <summary>
    /// Each <see cref="IOwnProcessMiddleware"/> attribute of the assembly, the class and the method, in that order.
    /// None when an attribute cannot be created, because the child creates the same attributes for its scopes
    /// and fails the test with that failure.
    /// </summary>
    private static List<IOwnProcessMiddleware> Middleware(TestDescriptor test)
    {
        try
        {
            return [.. TestRegistry.CreateAssemblyAttributes().Concat(test.CreateClassAttributes()).Concat(test.CreateMethodAttributes()).OfType<IOwnProcessMiddleware>()];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>
    /// Starts the child process for one attempt of <paramref name="test"/> with the environment and the
    /// directory of <paramref name="context"/>, waits for it to exit, and reads the test's state and failures
    /// from its records.
    /// </summary>
    private async Task<(ChildReport Report, List<Exception> Failures, string? SkipReason)> RunChildAsync(
        TestDescriptor test, int attempt, TestOutput output, OwnProcessContext context, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        var recordPath = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".jsonl");
        var info = new ProcessStartInfo(_fileName)
        {
            WorkingDirectory = context.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in Arguments(test, attempt, recordPath))
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Clear();
        foreach (var (name, value) in context.Environment)
        {
            if (value is not null)
            {
                info.Environment[name] = value;
            }
        }

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException("Process.Start returned no process.");
        }
        catch (Exception failure)
        {
            return (new ChildReport("error", null, null), [new ChildProcessException($"The runner could not start the child process {_fileName}: {failure.Message}", failure)], null);
        }

        var records = new ChildRecordReader(recordPath, output);
        int exitCode;
        string standardOutput;
        string standardError;
        var timedOut = false;
        var lingered = false;
        using (process)
        {
            var stdout = new Tail();
            var stderr = new Tail();
            var reading = Task.WhenAll(stdout.ReadAsync(process.StandardOutput), stderr.ReadAsync(process.StandardError));
            var exited = process.WaitForExitAsync(CancellationToken.None);
            var clock = Stopwatch.StartNew();
            TimeSpan? deadline = null;
            TimeSpan? endedAt = null;
            TimeSpan? cancelledAt = null;
            using (cancellationToken.Register(() => Cancel(process)))
            {
                while (!exited.IsCompleted)
                {
                    await Task.WhenAny(exited, Task.Delay(s_poll, CancellationToken.None));
                    records.ReadNew();
                    var now = clock.Elapsed;
                    if (records.Started && deadline is null && test.TimeLimit > 0 && !Debugger.IsAttached)
                    {
                        deadline = now + Deadline(test.TimeLimit);
                    }

                    if (records.Ended)
                    {
                        endedAt ??= now;
                    }

                    if (cancellationToken.IsCancellationRequested)
                    {
                        cancelledAt ??= now;
                    }

                    if (exited.IsCompleted)
                    {
                        break;
                    }

                    if (now > deadline)
                    {
                        timedOut = !records.Ended;
                        Kill(process);
                        break;
                    }

                    if (now > endedAt + s_exitAfterEnd)
                    {
                        lingered = true;
                        Kill(process);
                        break;
                    }

                    if (now > cancelledAt + s_exitAfterCancel)
                    {
                        Kill(process);
                        break;
                    }
                }

                await exited;
            }

            // A process that the child started can hold the pipes open after the child exits.
            await Task.WhenAny(reading, Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None));
            exitCode = process.ExitCode;
            standardOutput = stdout.ToString();
            standardError = stderr.ToString();
        }

        records.ReadNew();
        try
        {
            File.Delete(recordPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Delete removes the folder at the end of the session.
        }

        if (lingered)
        {
            output.WriteLine($"The child process did not exit within {s_exitAfterEnd.TotalSeconds:0} s of the end of the test, so the runner ended it.");
        }

        var decided = Decide(test, records, timedOut, exitCode, standardOutput, standardError);
        if (cancellationToken.IsCancellationRequested && decided.Failures.Count > 0)
        {
            decided.Failures.Insert(0, new ChildProcessException("The child process was cancelled with the run."));
        }

        return decided;
    }

    /// <summary>
    /// How long after its <c>start</c> record the runner waits for a child whose test has a time limit:
    /// twice the limit and 15 seconds. The child needs the limit, 2 seconds for the code to stop, and one
    /// cleanup window of the larger of the limit and 2 seconds.
    /// </summary>
    internal static TimeSpan Deadline(int timeLimit) => TimeSpan.FromMilliseconds(2.0 * timeLimit) + TimeSpan.FromSeconds(15);

    private IEnumerable<string> Arguments(TestDescriptor test, int attempt, string recordPath)
    {
        foreach (var argument in _leadingArguments)
        {
            yield return argument;
        }

        yield return "--" + ChildMode.FilterUidOptionName;
        yield return test.Uid;
        yield return "--" + ChildMode.ChildOptionName;
        yield return recordPath;
        if (test.HasAttempts)
        {
            yield return "--" + ChildMode.AttemptOptionName;
            yield return attempt.ToString(CultureInfo.InvariantCulture) + "/" + test.MaxAttempts.ToString(CultureInfo.InvariantCulture);
        }

        foreach (var (key, value) in _runParameters)
        {
            yield return "--" + TestRun.ParameterOptionName;
            yield return key + "=" + value;
        }

        yield return "--" + TestRun.SeedOptionName;
        yield return TestRun.Seed.ToString(CultureInfo.InvariantCulture);

        yield return "--results-directory";
        yield return _resultsDirectory;
        yield return "--no-banner";
    }

    /// <summary>
    /// The test's state and failures from the child's records. The exit code counts only when the records
    /// end early, and then the message holds the end of the child's standard error and output.
    /// </summary>
    private static (ChildReport Report, List<Exception> Failures, string? SkipReason) Decide(
        TestDescriptor test, ChildRecordReader records, bool timedOut, int exitCode, string standardOutput, string standardError)
    {
        var failures = new List<Exception>();
        if (records.UnknownVersion is { } version)
        {
            failures.Add(new ChildProcessException(
                $"The child process wrote records of version {version}, and this runner reads version {ChildRecordWriter.Version}. " +
                "The runner and the child are the same executable, so this is a bug in VerificationGlue.Tests."));
            return (new ChildReport("error", null, null), failures, null);
        }

        if (records.Missing)
        {
            failures.Add(new ChildProcessException($"The child process found no test with the ID {test.Uid}. A runtime data source may return other rows in a new process."));
            return (new ChildReport("error", null, null), failures, null);
        }

        var crash = "";
        if (standardError.Length > 0)
        {
            crash += "\n\nStandard error of the child process:\n" + standardError.TrimEnd();
        }

        if (standardOutput.Length > 0)
        {
            crash += "\n\nStandard output of the child process:\n" + standardOutput.TrimEnd();
        }

        var deadline = $"The child process for this test did not end within 2 × {test.TimeLimit} ms + 15 s of the test's start, so the runner ended it.";
        var limit = TimeSpan.FromMilliseconds(test.TimeLimit);
        if (records.Result is not { } result)
        {
            var message = timedOut
                ? deadline
                : records.Started
                    ? $"The child process for this test exited with code {ExitCode(exitCode)} before the test ended."
                    : $"The child process exited with code {ExitCode(exitCode)} before the test started.";
            failures.Add(new ChildProcessException(message + crash));
            return (new ChildReport(timedOut ? "timedOut" : "error", null, timedOut ? limit : null), failures, null);
        }

        var state = result.State;
        var stateLimit = result.TimeLimit;
        failures.AddRange(result.Failures);
        var extra = new List<Exception>(records.ScopeFailures);
        if (extra.Count > 0 && state is "passed" or "skipped")
        {
            state = "error";
        }

        if (timedOut)
        {
            extra.Add(new ChildProcessException(deadline + crash));
            state = "timedOut";
            stateLimit = limit;
        }
        else if (!records.Ended)
        {
            extra.Add(new ChildProcessException($"The child process exited with code {ExitCode(exitCode)} after the test ended and before its class and assembly scopes were disposed." + crash));
            if (state is "passed" or "skipped")
            {
                state = "failed";
            }
        }

        failures.AddRange(extra);
        var record = result.Explanation;
        if (record is not null && extra.Count > 0)
        {
            record += string.Concat(extra.Select(failure => "\n\n" + failure.FailureTypeName() + ": " + failure.Message));
        }

        return (new ChildReport(state, record, stateLimit, result.FailureRecord, result.Checks), failures, failures.Count == 0 ? result.SkipReason : null);
    }

    /// <summary>The exit code, and on Windows also in hexadecimal, as an NTSTATUS such as 0xC00000FD reads.</summary>
    private static string ExitCode(int code) =>
        OperatingSystem.IsWindows() ? $"{code} (0x{code:X8})" : code.ToString(CultureInfo.InvariantCulture);

    /// <summary>Asks the child to cancel its run, and closes its input so a child that missed the line cancels on the end of the stream.</summary>
    private static void Cancel(Process process)
    {
        try
        {
            process.StandardInput.WriteLine("cancel");
            process.StandardInput.Close();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The child has exited.
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // The child has exited.
        }
    }

    /// <summary>
    /// The first and the last half of <see cref="TailLength"/> characters of a stream of the child. The start
    /// holds the message of <c>Environment.FailFast</c> or of an unhandled exception, and the end the last
    /// thing the child wrote.
    /// </summary>
    private sealed class Tail
    {
        private const int Half = TailLength / 2;

        private readonly StringBuilder _head = new();
        private readonly StringBuilder _tail = new();
        private long _dropped;

        public async Task ReadAsync(StreamReader reader)
        {
            var buffer = new char[4096];
            try
            {
                int read;
                while ((read = await reader.ReadAsync(buffer.AsMemory())) > 0)
                {
                    lock (_tail)
                    {
                        var toHead = Math.Min(read, Half - _head.Length);
                        _head.Append(buffer, 0, toHead);
                        _tail.Append(buffer, toHead, read - toHead);
                        if (_tail.Length > Half)
                        {
                            _dropped += _tail.Length - Half;
                            _tail.Remove(0, _tail.Length - Half);
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                // The pipe closed with the process.
            }
        }

        public override string ToString()
        {
            lock (_tail)
            {
                return _dropped == 0
                    ? _head.ToString() + _tail
                    : $"{_head}\n[{_dropped} characters left out]\n{_tail}";
            }
        }
    }
}

/// <summary>
/// The standard input of a child process. The runner writes <c>cancel</c> to it when its run is cancelled,
/// and closes it. The child cancels its run on that line or on the end of the stream, which it also gets
/// when the runner dies. Test code reads no input.
/// </summary>
internal static class ChildInput
{
    /// <summary>Starts reading the input on a background thread, and returns a token that it cancels, linked to <paramref name="run"/>.</summary>
    public static CancellationToken Listen(CancellationToken run)
    {
        // The source lives as long as the process, so the thread never cancels a disposed source.
        var source = CancellationTokenSource.CreateLinkedTokenSource(run);
        var input = Console.OpenStandardInput();
        Console.SetIn(TextReader.Null);
        var thread = new Thread(() =>
        {
            try
            {
                using var reader = new StreamReader(input);
                while (reader.ReadLine() is { } line && line != "cancel")
                {
                }
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                // A closed input cancels the run as its end does.
            }

            source.Cancel();
        })
        {
            IsBackground = true,
            Name = "VerificationGlue.Tests child input",
        };
        thread.Start();
        return source.Token;
    }
}

/// <summary>The names that results give for a failure's type.</summary>
internal static class FailureNames
{
    /// <summary>The name of the failure's type without its namespace. For a failure read from a child process, the name of its type in the child.</summary>
    public static string FailureTypeName(this Exception failure) =>
        failure is ChildTestFailureException child ? child.Name : failure.GetType().Name;
}
