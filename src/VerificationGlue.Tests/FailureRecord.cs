using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Mocks;

namespace VerificationGlue.Tests;

/// <summary>
/// The failure record of docs/design/failure-record.md. The runner reads what it holds into two forms of the
/// record, one with the console limits and one with the limits of the JSON file. Each form is a JSON model with
/// the sections <c>checks</c>, <c>exceptions</c>, <c>history</c>, <c>tracked</c>, <c>class</c>, <c>params</c>,
/// <c>generated</c>, <c>mocks</c>, <c>fakes</c>, <c>http</c>, <c>data</c> and <c>rerun</c>, in that order. <see cref="RecordText"/> writes the
/// console text from a model. A section with nothing to show is left out.
/// </summary>
internal static partial class FailureRecord
{
    /// <summary>The version of the record's JSON.</summary>
    public const int Version = 1;

    /// <summary>How long the record waits for one body, such as the body of a response the app still streams.</summary>
    public static readonly TimeSpan BodyReadLimit = TimeSpan.FromSeconds(1);

    /// <summary>The options of the JSON file: indented, and with no escape of a character that a terminal shows.</summary>
    public static readonly JsonWriterOptions FileOptions = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Reads what the runner holds for the record from <paramref name="context"/>: the parameters, the values the
    /// attempt generated, the calls of each mock, the state of each fake and the requests of the container's client.
    /// The runner calls it before it disposes the test's scope, so the values are read as the failure left them. Each
    /// generated value is made again by replaying its stream, so it shows as it was generated.
    /// </summary>
    public static async Task<RecordState> ReadAsync(TestContext context, int attempt, bool stillRunning)
    {
        var paths = RecordPaths.For(context.TestClass.Assembly);
        var state = new RecordState(attempt, stillRunning, context.State ?? new TestState())
        {
            StateNotRead = context.State is null && context.BodyPassed,
        };

        try
        {
            var generated = Replay(context);
            state.Data = Data(context, generated);
            foreach (var form in state.Forms)
            {
                AddSection(form, "params", Parameters(context, paths, form, generated));
                AddSection(form, "generated", Generated(generated, paths, form));
                AddSection(form, "mocks", Mocks(context, form));
                AddSection(form, "fakes", Fakes(context, form));
            }

            var exchanges = await ReadHttpAsync(context);
            foreach (var form in state.Forms)
            {
                AddSection(form, "http", Http(exchanges, form));
            }
        }
        catch (Exception thrown)
        {
            state.ReadFailure = thrown;
        }

        return state;
    }

    private static void AddSection(RecordForm form, string name, RecordNode section)
    {
        if (section.Items.Count > 0)
        {
            form.Add(name, section);
        }
    }

    /// <summary>
    /// The console record of a failed test or attempt. A superseded attempt starts with <c>RETRIED</c> and not
    /// <c>FAILED</c>, because it is not the test's result. When building the record throws, the record is
    /// one line that says so.
    /// </summary>
    public static string Write(TestDescriptor test, IReadOnlyList<Exception> failures, RecordState? state, bool superseded) =>
        RecordText.Write(Build(test, failures, state, superseded, file: false), RecordLimits.ConsoleLines);

    /// <summary>
    /// The record of the JSON file, with its limits. A record past <see cref="RecordLimits.FileBytes"/> drops
    /// its sections from the end of the order first, and its <c>cut</c> object names each with <c>"dropped"</c>.
    /// </summary>
    public static RecordNode Json(TestDescriptor test, IReadOnlyList<Exception> failures, RecordState? state, bool superseded)
    {
        var record = Build(test, failures, state, superseded, file: true);
        var droppable = new[] { "http", "fakes", "mocks", "generated", "params", "class", "tracked", "history", "exceptions", "checks" };
        foreach (var name in droppable)
        {
            if (Size(record) <= RecordLimits.FileBytes)
            {
                break;
            }

            if (record[name] is not null)
            {
                record.Remove(name);
                var cut = record["cut"]!;
                cut.Remove(name);
                cut.Add(name, "dropped");
            }
        }

        return record;
    }

    /// <summary>The bytes of <paramref name="record"/> as the JSON file writes it.</summary>
    public static int Size(RecordNode record)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, FileOptions))
        {
            record.WriteTo(writer);
        }

        return buffer.WrittenCount;
    }

    /// <summary>The model of one form of the record. When building it throws, the model holds <c>notBuilt</c> and the exception.</summary>
    private static RecordNode Build(TestDescriptor test, IReadOnlyList<Exception> failures, RecordState? state, bool superseded, bool file)
    {
        var header = RecordNode.Object()
            .Add("uid", test.Uid)
            .Add("name", test.DisplayName)
            .Add("attempt", state?.Attempt ?? 1)
            .Add("maxAttempts", test.MaxAttempts)
            .AddFlag("superseded", superseded)
            .AddFlag("stillRunning", state is { StillRunning: true });
        var record = RecordNode.Object().Add("version", Version).Add("test", header);
        try
        {
            var form = state is null ? new RecordForm(file ? RecordLimits.File : RecordLimits.Console) : file ? state.File : state.Console;
            var paths = RecordPaths.For(test.TestClass.Assembly);
            var checks = Checks(failures, paths, form);
            if (checks.Items.Count > 0)
            {
                record.Add("checks", checks);
            }

            var exceptions = Exceptions(failures, test, paths, form, out var noLines);
            if (exceptions.Items.Count > 0)
            {
                record.Add("exceptions", exceptions);
            }

            record.AddFlag("framesHaveNoLines", noLines);
            if (state is { StateNotRead: true })
            {
                record.Add("state", "not read: the test body passed and a later step failed");
            }

            foreach (var (name, section) in form.Sections)
            {
                record.Add(name, section);
            }

            if (state?.ReadFailure is { } readFailure)
            {
                record.Add("readFailure", Describe(readFailure));
            }

            var rerun = "dotnet run" + (paths.Project is null ? "" : " --project " + paths.Project) + " -- --filter-uid " + Quote(test.Uid);
            if (state?.Data is { } data)
            {
                record.Add("data", DataNode(data));
                if (!data.Fixed)
                {
                    rerun += " --" + TestRun.SeedOptionName + " " + data.RunSeed.ToString(CultureInfo.InvariantCulture);
                }
            }

            return record.Add("rerun", rerun).Add("cut", form.CutNode());
        }
        catch (Exception thrown)
        {
            return RecordNode.Object().Add("version", Version).Add("test", header).Add("notBuilt", Describe(thrown));
        }
    }

    /// <summary>The <c>checks</c> section: each failure of our checks, in the order they failed.</summary>
    private static RecordNode Checks(IReadOnlyList<Exception> failures, RecordPaths paths, RecordForm form)
    {
        var checks = new List<CheckFailure>();
        foreach (var failure in failures)
        {
            AddChecks(failure, checks);
        }

        var section = RecordNode.Array();
        foreach (var check in checks.Take(form.Limits.Checks))
        {
            var node = RecordNode.Object().Add("text", check.Text);
            if (check.File is { } file)
            {
                node.Add("file", paths.Relative(file)).Add("line", check.Line);
            }

            node.Add("subject", check.SubjectText).Add("actual", check.Actual).Add("expected", check.Expected).Add("because", check.Because);
            if (check.Detail.Count > 0)
            {
                node.Add("detail", Strings(check.Detail));
            }

            section.Add(node);
        }

        if (checks.Count > form.Limits.Checks)
        {
            section.Add(RecordNode.CutMarker(checks.Count - form.Limits.Checks));
            form.LeftOut("checks", checks.Count - form.Limits.Checks);
        }

        return section;
    }

    private static void AddChecks(Exception failure, List<CheckFailure> checks)
    {
        if (failure is not VerifyException verify)
        {
            return;
        }

        if (verify.Check is { } check)
        {
            checks.Add(check);
        }

        foreach (var inner in verify.Failures)
        {
            AddChecks(inner, checks);
        }

        if (verify.Failures.Count > 0 && verify.InnerException is { } thrown)
        {
            AddChecks(thrown, checks);
        }
    }

    /// <summary>
    /// The <c>exceptions</c> section: each failure that is not one of our checks. An assertion of another library
    /// has the kind <c>message</c> and the first frame in the test project, and any other exception has the kind
    /// <c>error</c> and its frames in the user's code. <paramref name="noLines"/> is true under Native AOT when a
    /// kept frame has no file and line.
    /// </summary>
    private static RecordNode Exceptions(IReadOnlyList<Exception> failures, TestDescriptor test, RecordPaths paths, RecordForm form, out bool noLines)
    {
        var section = RecordNode.Array();
        var missing = false;
        foreach (var failure in failures.SelectMany(Thrown))
        {
            var isMessage = IsAssertion(failure);
            var node = RecordNode.Object()
                .Add("kind", isMessage ? "message" : "error")
                .Add("type", TypeName(failure))
                .Add("message", failure.Message)
                .Add("frames", Frames(failure, test, paths, form, isMessage, ref missing));
            var inner = RecordNode.Array();
            foreach (var exception in Inner(failure))
            {
                inner.Add(RecordNode.Object()
                    .Add("type", TypeName(exception))
                    .Add("message", exception.Message)
                    .Add("frames", Frames(exception, test, paths, form, isMessage, ref missing)));
            }

            if (inner.Items.Count > 0)
            {
                node.Add("inner", inner);
            }

            section.Add(node);
        }

        noLines = missing && !RuntimeFeature.IsDynamicCodeSupported;
        return section;
    }

    /// <summary>The kept frames of <paramref name="exception"/>. <paramref name="missing"/> turns true when a kept frame has no file and line.</summary>
    private static RecordNode Frames(Exception exception, TestDescriptor test, RecordPaths paths, RecordForm form, bool firstTestFrameOnly, ref bool missing)
    {
        var frames = FailureFrames.Of(exception, test);
        if (firstTestFrameOnly)
        {
            var first = frames.FindIndex(frame => frame.InTestAssembly && frame.File is not null);
            frames = first < 0 ? frames.FindAll(frame => frame.InTestAssembly).Take(1).ToList() : [frames[first]];
        }

        var array = RecordNode.Array();
        foreach (var frame in frames.Take(form.Limits.Frames))
        {
            var node = RecordNode.Object().Add("method", frame.Method);
            if (frame.File is { } file)
            {
                node.Add("file", paths.Relative(file)).Add("line", frame.Line);
            }

            array.Add(node);
        }

        if (frames.Count > form.Limits.Frames)
        {
            array.Add(RecordNode.CutMarker(frames.Count - form.Limits.Frames));
            form.LeftOut("exceptions", frames.Count - form.Limits.Frames);
        }

        missing |= frames.Exists(frame => frame.File is null);
        return array;
    }

    /// <summary>
    /// <paramref name="failure"/>, or nothing when it is one of our checks. For the exception a <see cref="VerifyScope"/>
    /// throws, the exception that ended the scope, because the scope's own failures are in the <c>checks</c> section.
    /// </summary>
    private static IEnumerable<Exception> Thrown(Exception failure) => failure switch
    {
        VerifyException { Failures.Count: > 0 } scope => scope.InnerException is { } inner ? Thrown(inner) : [],
        VerifyException { Check: not null } => [],
        _ => [failure],
    };

    /// <summary>The inner exceptions in order: each of an <see cref="AggregateException"/>, and each <see cref="Exception.InnerException"/> after it.</summary>
    private static IEnumerable<Exception> Inner(Exception failure)
    {
        var roots = failure is AggregateException aggregate ? aggregate.InnerExceptions : failure.InnerException is { } single ? [single] : (IReadOnlyList<Exception>)[];
        foreach (var root in roots)
        {
            for (var inner = root; inner is not null; inner = inner.InnerException)
            {
                yield return inner;
            }
        }
    }

    private static string TypeName(Exception exception) => exception.GetType().FullName ?? exception.GetType().Name;

    private static string Describe(Exception exception) => TypeName(exception) + ": " + exception.Message;

    /// <summary>
    /// An assertion of a test library: its type, or a base type, is named <c>...AssertionException</c>
    /// or implements an interface named <c>IAssertionException</c>, as xunit's are.
    /// </summary>
    private static bool IsAssertion(Exception exception)
    {
        for (var type = exception.GetType(); type is not null && type != typeof(Exception); type = type.BaseType)
        {
            if (type.Name.EndsWith("AssertionException", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var contract in Interfaces(exception))
        {
            if (contract.Name == "IAssertionException")
            {
                return true;
            }
        }

        return false;
    }

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "An interface the trimmer removed cannot be the one this looks for, since the type is cast to it nowhere.")]
    private static Type[] Interfaces(Exception exception) => exception.GetType().GetInterfaces();

    /// <summary>
    /// The <c>params</c> section: the test method's parameters, then the class constructor's. A <c>[Generate]</c>
    /// parameter is marked <c>generated</c> and shows its value as it was generated.
    /// </summary>
    private static RecordNode Parameters(TestContext context, RecordPaths paths, RecordForm form, List<Replayed> generated)
    {
        var section = RecordNode.Array();
        var test = context.Test;
        foreach (var parameter in test.Parameters.Concat(test.ConstructorParameters))
        {
            var node = RecordNode.Object().Add("name", parameter.Name);
            if (parameter.IsMock)
            {
                node.Add("mock", TestRuntime.ShortName(parameter.Type));
            }
            else if (parameter.IsFake)
            {
                node.Add("fake", TestRuntime.ShortName(parameter.FakeService!));
            }
            else if (!context.TryGetValue(parameter, out var value))
            {
                node.AddFlag("notSupplied", true);
            }
            else if (parameter.IsGenerated && !IsRowValue(test, parameter))
            {
                node.AddFlag("generated", true);
                var entry = generated.Find(found => found.Value.Parameter == parameter.Name);
                if (entry is null)
                {
                    node.Add("value", form.Values.Write(value, parameter.Name));
                }
                else
                {
                    AddValue(node, entry, form, parameter.Name);
                }
            }
            else if (value is not null && !IsRowValue(test, parameter) && paths.ProjectOf(value.GetType()) is { } project)
            {
                node.Add("type", TestRuntime.ShortName(value.GetType()))
                    .AddFlag("underTest", true)
                    .Add("assembly", value.GetType().Assembly.GetName().Name)
                    .Add("project", project);
            }
            else
            {
                node.Add("value", form.Values.Write(value, parameter.Name));
            }

            section.Add(node);
        }

        return section;
    }

    private static bool IsRowValue(TestDescriptor test, TestParameter parameter) =>
        !parameter.IsConstructorParameter && parameter.Position < test.Arguments.Count;

    /// <summary>
    /// The <c>mocks</c> section: for each mock parameter, then each mock a field of the test class holds, each member
    /// it received calls on, and each call. A member with more calls than the limit keeps its first and its last.
    /// </summary>
    private static RecordNode Mocks(TestContext context, RecordForm form)
    {
        var section = RecordNode.Array();
        var test = context.Test;
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var mocks = new List<(string Name, Type Type, MockAdapter Adapter)>();
        foreach (var parameter in test.Parameters.Concat(test.ConstructorParameters))
        {
            if (parameter.IsMock && context.OverrideOf(parameter) is { } mock && seen.Add(mock))
            {
                mocks.Add((parameter.Name, parameter.Type, MockAdapter.Of(mock)));
            }
        }

        foreach (var (name, type, mock) in context.State?.Mocks ?? [])
        {
            if (seen.Add(mock))
            {
                mocks.Add((name, type, MockAdapter.Of(mock)));
            }
        }

        var limits = form.Limits;
        foreach (var (mockName, mockType, adapter) in mocks.Take(limits.Mocks))
        {
            var members = new List<(string Name, List<CallRecord> Calls)>();
            foreach (var call in adapter.ReceivedCalls())
            {
                var name = MemberName(call);
                var index = members.FindIndex(member => member.Name == name);
                if (index < 0)
                {
                    members.Add((name, [call]));
                }
                else
                {
                    members[index].Calls.Add(call);
                }
            }

            var memberNodes = RecordNode.Array();
            foreach (var (name, received) in members.Take(limits.Members))
            {
                var calls = RecordNode.Array();
                for (var c = 0; c < received.Count; c++)
                {
                    if (received.Count > limits.Calls && c == 1)
                    {
                        calls.Add(RecordNode.CutMarker(received.Count - 2));
                        form.LeftOut("mocks", received.Count - 2);
                        c = received.Count - 1;
                    }

                    calls.Add(Call(received[c], c + 1, adapter, form.Values));
                }

                memberNodes.Add(RecordNode.Object().Add("member", name).Add("calls", received.Count).Add("received", calls));
            }

            if (members.Count > limits.Members)
            {
                memberNodes.Add(RecordNode.CutMarker(members.Count - limits.Members));
                form.LeftOut("mocks", members.Count - limits.Members);
            }

            section.Add(RecordNode.Object().Add("name", mockName).Add("type", TestRuntime.ShortName(mockType)).Add("members", memberNodes));
        }

        if (mocks.Count > limits.Mocks)
        {
            section.Add(RecordNode.CutMarker(mocks.Count - limits.Mocks));
            form.LeftOut("mocks", mocks.Count - limits.Mocks);
        }

        return section;
    }

    /// <summary>A member as the call list names it: a property by its name, a setter or an event accessor with what it does.</summary>
    private static string MemberName(CallRecord call)
    {
        var name = call.MemberName;
        var typeArguments = call.TypeArguments.Count == 0 ? "" : "<" + string.Join(",", call.TypeArguments.Select(TestRuntime.ShortName)) + ">";
        return name switch
        {
            _ when name.StartsWith("get_", StringComparison.Ordinal) => name.Substring(4),
            _ when name.StartsWith("set_", StringComparison.Ordinal) => name.Substring(4) + " (set)",
            _ when name.StartsWith("add_", StringComparison.Ordinal) => name.Substring(4) + " (add)",
            _ when name.StartsWith("remove_", StringComparison.Ordinal) => name.Substring(7) + " (remove)",
            _ => name + typeArguments,
        };
    }

    /// <summary>One call: its number, its arguments by parameter name, then what it returned or threw.</summary>
    private static RecordNode Call(CallRecord call, int number, MockAdapter adapter, RecordValues values)
    {
        var names = adapter.ParameterNames(call);
        var arguments = RecordNode.Array();
        for (var i = 0; i < call.Arguments.Count; i++)
        {
            arguments.Add(RecordNode.Object().Add("name", names.Count > i ? names[i] : null).Add("value", values.Write(call.Arguments[i])));
        }

        var node = RecordNode.Object().Add("call", number);
        if (arguments.Items.Count > 0)
        {
            node.Add("arguments", arguments);
        }

        if (call.Threw is { } thrown)
        {
            node.Add("threw", Describe(thrown));
        }
        else if (call.HasReturned)
        {
            node.Add("returned", call.HasTaskResult || call.Returned is Task
                ? values.Task(call.Returned!, call.HasTaskResult, call.TaskResult)
                : values.Write(call.Returned));
        }

        return node;
    }

    /// <summary>The <c>fakes</c> section: each service that a <c>[Fake&lt;TService&gt;]</c> parameter replaced, with its state.</summary>
    private static RecordNode Fakes(TestContext context, RecordForm form)
    {
        var section = RecordNode.Array();
        var test = context.Test;
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var parameter in test.Parameters.Concat(test.ConstructorParameters))
        {
            if (!parameter.IsFake || context.OverrideOf(parameter) is not { } fake || !seen.Add(fake))
            {
                continue;
            }

            object? state = fake is TimeProvider time ? time.GetUtcNow() : fake;
            section.Add(RecordNode.Object()
                .Add("name", parameter.Name)
                .Add("type", TestRuntime.ShortName(fake.GetType()))
                .Add("value", form.Values.Write(state)));
        }

        return section;
    }

    /// <summary>The latest requests of the container's client, with their bodies read, as many as the JSON file keeps.</summary>
    private static async Task<List<ReadExchange>> ReadHttpAsync(TestContext context)
    {
        var read = new List<ReadExchange>();
        if (context.Container is not IRecordsHttpExchanges source)
        {
            return read;
        }

        var exchanges = source.HttpExchanges;
        for (var i = Math.Max(0, exchanges.Count - RecordLimits.File.Exchanges); i < exchanges.Count; i++)
        {
            var exchange = exchanges[i];
            read.Add(new ReadExchange(i + 1, exchanges.Count, exchange, await ReadBodyAsync(exchange.Request.Content), await ReadBodyAsync(exchange.Response?.Content)));
        }

        return read;
    }

    /// <summary>
    /// The <c>http</c> section: the latest requests of the container's client, each with its method, path and query and
    /// status, then the content type and the start of the request body and the response body. When it left out earlier
    /// requests, the first item is <c>{ "$cut": n }</c>.
    /// </summary>
    private static RecordNode Http(List<ReadExchange> exchanges, RecordForm form)
    {
        var section = RecordNode.Array();
        if (exchanges.Count == 0)
        {
            return section;
        }

        var kept = exchanges.Skip(Math.Max(0, exchanges.Count - form.Limits.Exchanges)).ToList();
        var earlier = kept[0].Number - 1;
        if (earlier > 0)
        {
            section.Add(RecordNode.CutMarker(earlier));
            form.LeftOut("http", earlier);
        }

        foreach (var read in kept)
        {
            var exchange = read.Exchange;
            var request = exchange.Request;
            var node = RecordNode.Object().Add("number", read.Number).Add("method", request.Method.Method).Add("path", PathAndQuery(request));
            if (exchange.Response is { } response)
            {
                node.Add("status", (int)response.StatusCode).Add("reason", string.IsNullOrEmpty(response.ReasonPhrase) ? response.StatusCode.ToString() : response.ReasonPhrase);
            }
            else if (exchange.Exception is { } thrown)
            {
                node.Add("threw", Describe(thrown));
            }

            if (read.Request?.Node(form) is { } requestBody)
            {
                node.Add("request", requestBody);
            }

            if (read.Response?.Node(form) is { } responseBody)
            {
                node.Add("response", responseBody);
            }

            section.Add(node);
        }

        return section;
    }

    private static string PathAndQuery(HttpRequestMessage request) =>
        request.RequestUri is not { } uri ? "" : uri.IsAbsoluteUri ? uri.PathAndQuery : uri.OriginalString;

    /// <summary>
    /// Reads a body: its text, its size or why it was not read. A body with no content type and no text is null.
    /// A body the test disposed or read as a stream can no longer be read, and the note says so.
    /// </summary>
    private static async Task<ReadBody?> ReadBodyAsync(HttpContent? content)
    {
        if (content is null)
        {
            return null;
        }

        var type = content.Headers.ContentType;
        using var limit = new CancellationTokenSource(BodyReadLimit);
        try
        {
            // ContentLength asks the content, and a disposed StreamContent throws.
            if (type is null && content.Headers.ContentLength == 0)
            {
                return null;
            }

            if (IsText(type))
            {
                var text = await content.ReadAsStringAsync(limit.Token);
                if (text.Length == 0 && type is null)
                {
                    return null;
                }

                return text.Length == 0 ? new ReadBody(type?.ToString(), null, "empty") : new ReadBody(type?.ToString(), text, null);
            }

            var bytes = await content.ReadAsByteArrayAsync(limit.Token);
            return new ReadBody(type?.ToString(), null, More(bytes.Length, "byte", "bytes"));
        }
        catch (ObjectDisposedException)
        {
            return new ReadBody(type?.ToString(), null, "not read: the content was disposed");
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            return new ReadBody(type?.ToString(), null, "not read within " + BodyReadLimit.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s");
        }
        catch (Exception thrown)
        {
            return new ReadBody(type?.ToString(), null, "not read: " + Describe(thrown));
        }
    }

    /// <summary>True for a body that is text: no content type, a <c>text/*</c> type, JSON, XML, a form, or a type with a charset.</summary>
    private static bool IsText(MediaTypeHeaderValue? type)
    {
        if (type?.MediaType is not { } media || type.CharSet is not null)
        {
            return true;
        }

        return media.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || media.EndsWith("json", StringComparison.OrdinalIgnoreCase)
            || media.EndsWith("xml", StringComparison.OrdinalIgnoreCase)
            || media.Contains("javascript", StringComparison.OrdinalIgnoreCase)
            || media.Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
    }

    private static RecordNode Strings(IEnumerable<string> texts)
    {
        var array = RecordNode.Array();
        foreach (var text in texts)
        {
            array.Add(RecordNode.String(text));
        }

        return array;
    }

    internal static string More(long count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);

    private static string Quote(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary>One request of the container's client, its number from 1 among all of them, and its bodies as read.</summary>
    private sealed record ReadExchange(int Number, int Count, HttpExchange Exchange, ReadBody? Request, ReadBody? Response);

    /// <summary>A body as read: its content type, and its text or a note on what it is, such as <c>12 bytes</c>.</summary>
    private sealed record ReadBody(string? ContentType, string? Text, string? Note)
    {
        /// <summary>The body in <paramref name="form"/>: its text cut to the form's limit, which says how much it left out.</summary>
        public RecordNode Node(RecordForm form)
        {
            var node = RecordNode.Object().Add("contentType", ContentType);
            if (Text is not { } text)
            {
                return node.Add("note", Note);
            }

            var limit = form.Limits.BodyCharacters;
            if (text.Length > limit)
            {
                form.TextCut = true;
                text = text.Substring(0, limit) + "... " + More(text.Length - limit, "more character", "more characters");
            }

            return node.Add("text", text);
        }
    }
}

/// <summary>What the runner held for the record when the test failed, read before it disposed the test's scope.</summary>
internal sealed class RecordState(int attempt, bool stillRunning, TestState state)
{
    public int Attempt { get; } = attempt;

    public bool StillRunning { get; } = stillRunning;

    /// <summary>The form of the record with the console limits.</summary>
    public RecordForm Console => state.Console;

    /// <summary>The form of the record with the limits of the JSON file.</summary>
    public RecordForm File => state.File;

    public RecordForm[] Forms => state.Forms;

    /// <summary>
    /// True when the test body passed and only a later step failed, such as its cleanup or a container's
    /// check at the end of the test, so the tracked values and the class state were not read.
    /// </summary>
    public bool StateNotRead { get; init; }

    /// <summary>The exception that reading the sections threw, or null.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>The seed and language of the attempt's generated data, or null when it generated none.</summary>
    public GeneratedRun? Data { get; set; }
}
