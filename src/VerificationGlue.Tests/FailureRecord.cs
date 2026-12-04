using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Mocks;

namespace VerificationGlue.Tests;

/// <summary>
/// The console form of the failure record of docs/design/failure-record.md: the sections <c>FAILED</c>,
/// <c>check</c>, <c>message</c> or <c>error</c>, <c>history</c>, <c>tracked</c>, <c>class</c>, <c>params</c>,
/// <c>mocks</c>, <c>fakes</c>, <c>http</c>, <c>rerun</c> and <c>hint</c>, in that order, with the console limits.
/// A section with nothing to show is left out.
/// </summary>
internal static partial class FailureRecord
{
    public const int LineLimit = 120;
    public const int CheckLimit = 5;
    public const int FrameLimit = 8;
    public const int MockLimit = 5;
    public const int MemberLimit = 3;
    public const int CallLimit = 4;
    public const int ExchangeLimit = 3;

    /// <summary>How long the record waits for one body, such as the body of a response the app still streams.</summary>
    public static readonly TimeSpan BodyReadLimit = TimeSpan.FromSeconds(1);

    private const string Indent = "            ";
    private const string CallIndent = "              ";

    /// <summary>
    /// Reads what the runner holds for the record from <paramref name="context"/>: the parameters, the
    /// calls of each mock, the state of each fake and the requests of the container's client. The runner
    /// calls it before it disposes the test's scope, so the values are read as the failure left them.
    /// </summary>
    public static async Task<RecordState> ReadAsync(TestContext context, int attempt, bool stillRunning)
    {
        var paths = RecordPaths.For(context.TestClass.Assembly);
        var values = context.State?.Values ?? new RecordValues();
        var state = new RecordState(attempt, stillRunning);
        if (context.State is { } read)
        {
            state.Sections.AddRange(read.Sections);
        }
        else if (context.BodyPassed)
        {
            var notRead = new Section("state");
            notRead.Lines.Add(Label("state") + "not read: the test passed and its cleanup failed");
            state.Sections.Add(notRead);
        }

        try
        {
            state.Sections.Add(Parameters(context, paths, values));
            state.Sections.Add(Mocks(context, values));
            state.Sections.Add(Fakes(context, values));
            state.Sections.Add(await HttpAsync(context));
        }
        catch (Exception thrown)
        {
            state.ReadFailure = thrown;
        }

        state.Cut = values.Cut;
        return state;
    }

    /// <summary>
    /// The record of a failed test or attempt. A superseded attempt starts with <c>RETRIED</c> and not
    /// <c>FAILED</c>, because it is not the test's result. When writing the record throws, the record is
    /// one line that says so.
    /// </summary>
    public static string Write(TestDescriptor test, IReadOnlyList<Exception> failures, RecordState? state, bool superseded)
    {
        try
        {
            return Compose(test, failures, state, superseded);
        }
        catch (Exception thrown)
        {
            return "record    not built: " + thrown.GetType().FullName + ": " + thrown.Message;
        }
    }

    private static string Compose(TestDescriptor test, IReadOnlyList<Exception> failures, RecordState? state, bool superseded)
    {
        var paths = RecordPaths.For(test.TestClass.Assembly);
        var header = new StringBuilder(superseded ? "RETRIED " : "FAILED  ").Append(test.DisplayName);
        if (test.MaxAttempts > 1)
        {
            header.Append("  attempt ").Append(state?.Attempt ?? 1).Append(" of ").Append(test.MaxAttempts);
        }

        if (state is { StillRunning: true })
        {
            header.Append("  state read while the test still ran");
        }

        var sections = new List<Section> { Checks(failures, paths), Exceptions(failures, test, paths) };
        if (state is not null)
        {
            sections.AddRange(state.Sections);
        }

        var cut = (state?.Cut ?? false) || sections.Any(section => section.Cut);
        var lines = new List<string> { header.ToString() };
        var dropped = new List<string>();
        foreach (var section in sections)
        {
            if (section.Lines.Count == 0)
            {
                continue;
            }

            // The cut line, rerun and hint always follow. A section that reaches the limit keeps the
            // lines that fit and is named in the cut line with the sections after it.
            var room = LineLimit - 3 - lines.Count;
            if (dropped.Count == 0 && section.Lines.Count <= room)
            {
                lines.AddRange(section.Lines);
                continue;
            }

            if (dropped.Count == 0)
            {
                lines.AddRange(section.Lines.Take(room));
            }

            dropped.Add(section.Name);
        }

        if (state?.ReadFailure is { } readFailure)
        {
            lines.Add(Label("record") + "not read: " + readFailure.GetType().FullName + ": " + readFailure.Message);
        }

        if (dropped.Count > 0)
        {
            cut = true;
            lines.Add(Label("cut") + string.Join(", ", dropped));
        }

        var project = paths.Project;
        var uid = Quote(test.Uid);
        lines.Add(Label("rerun") + "dotnet run" + (project is null ? "" : " --project " + project) + " -- --filter-uid " + uid);

        if (cut)
        {
            lines.Add(Label("hint") + "print the full record: dotnet run" + (project is null ? "" : " --project " + project) + " -- --show-failure " + uid);
        }
        else if (!sections.Exists(section => section.Name is "tracked" or "class" && section.Lines.Count > 0))
        {
            lines.Add(Label("hint") + "add Track(...) for a local you want to see here");
        }

        return string.Join("\n", lines);
    }

    /// <summary>The <c>check</c> section: each failure of our checks, in the order they failed.</summary>
    private static Section Checks(IReadOnlyList<Exception> failures, RecordPaths paths)
    {
        var checks = new List<CheckFailure>();
        foreach (var failure in failures)
        {
            AddChecks(failure, checks);
        }

        var section = new Section("check");
        for (var i = 0; i < checks.Count; i++)
        {
            if (i == CheckLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(checks.Count - CheckLimit, "check", "checks"));
                section.Cut = true;
                break;
            }

            var check = checks[i];
            var label = checks.Count == 1 ? "check" : $"check {i + 1} of {checks.Count}";
            Add(section.Lines, label, check.Text);
            if (check.File is { } file)
            {
                section.Lines.Add(Label("at") + paths.Relative(file) + ":" + check.Line.ToString(CultureInfo.InvariantCulture));
            }

            if (check.Actual is { } actual)
            {
                Add(section.Lines, "actual", check.SubjectText is { } subject && subject != actual ? subject + " = " + actual : actual);
            }

            if (check.Expected is { } expected)
            {
                Add(section.Lines, "expected", expected);
            }

            if (check.Because is { } because)
            {
                Add(section.Lines, "because", because);
            }

            if (check.Detail.Count > 0)
            {
                Add(section.Lines, "detail", string.Join("\n", check.Detail));
            }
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
    }

    /// <summary>
    /// The <c>message</c> and <c>error</c> sections: each failure that is not one of our checks. An
    /// assertion of another library is a <c>message</c> with the first frame in the test project, and
    /// any other exception is an <c>error</c> with its frames in the user's code.
    /// </summary>
    private static Section Exceptions(IReadOnlyList<Exception> failures, TestDescriptor test, RecordPaths paths)
    {
        var section = new Section("error");
        var noLines = false;
        foreach (var failure in failures)
        {
            if (failure is VerifyException { Check: not null } or VerifyException { Failures.Count: > 0 })
            {
                continue;
            }

            var isMessage = IsAssertion(failure);
            if (isMessage && section.Lines.Count == 0)
            {
                section.Name = "message";
            }

            Add(section.Lines, isMessage ? "message" : "error", Describe(failure));
            noLines |= AddFrames(section, failure, test, paths, isMessage);
            foreach (var inner in Inner(failure))
            {
                Add(section.Lines, "inner", Describe(inner));
                noLines |= AddFrames(section, inner, test, paths, isMessage);
            }
        }

        if (noLines && !RuntimeFeature.IsDynamicCodeSupported)
        {
            section.Lines.Add(Label("frames") + "have no file and line under Native AOT");
        }

        return section;
    }

    /// <summary>Adds the kept frames of <paramref name="exception"/>, and returns true when a kept frame has no file and line.</summary>
    private static bool AddFrames(Section section, Exception exception, TestDescriptor test, RecordPaths paths, bool firstTestFrameOnly)
    {
        var frames = FailureFrames.Of(exception, test);
        if (firstTestFrameOnly)
        {
            var first = frames.FindIndex(frame => frame.InTestAssembly && frame.File is not null);
            frames = first < 0 ? frames.FindAll(frame => frame.InTestAssembly).Take(1).ToList() : [frames[first]];
        }

        for (var i = 0; i < frames.Count; i++)
        {
            if (i == FrameLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(frames.Count - FrameLimit, "frame", "frames"));
                section.Cut = true;
                break;
            }

            section.Lines.Add(Label("at") + FailureFrames.Text(frames[i], paths));
        }

        return frames.Exists(frame => frame.File is null);
    }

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

    private static string Describe(Exception exception) => (exception.GetType().FullName ?? exception.GetType().Name) + ": " + exception.Message;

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

    /// <summary>The <c>params</c> section: the test method's parameters, then the class constructor's.</summary>
    private static Section Parameters(TestContext context, RecordPaths paths, RecordValues values)
    {
        var section = new Section("params");
        var test = context.Test;
        foreach (var parameter in test.Parameters.Concat(test.ConstructorParameters))
        {
            string text;
            if (parameter.IsMock)
            {
                text = "mock of " + TestRuntime.ShortName(parameter.Type);
            }
            else if (parameter.IsFake)
            {
                text = "fake of " + TestRuntime.ShortName(parameter.FakeService!);
            }
            else if (!context.TryGetValue(parameter, out var value))
            {
                text = "not supplied";
            }
            else if (value is not null && !IsRowValue(test, parameter) && paths.ProjectOf(value.GetType()) is { } project)
            {
                text = TestRuntime.ShortName(value.GetType()) + " (under test)    project " + project;
            }
            else
            {
                AddValue(section.Lines, section.Lines.Count == 0 ? "params" : "", parameter.Name + " = ", value, values, parameter.Name);
                continue;
            }

            section.Lines.Add(Label(section.Lines.Count == 0 ? "params" : "") + parameter.Name + " = " + text);
        }

        return section;
    }

    private static bool IsRowValue(TestDescriptor test, TestParameter parameter) =>
        !parameter.IsConstructorParameter && parameter.Position < test.Arguments.Count;

    /// <summary>
    /// The <c>mocks</c> section: for each mock parameter, then each mock a field of the test class holds, each member
    /// it received calls on, and each call.
    /// </summary>
    private static Section Mocks(TestContext context, RecordValues values)
    {
        var section = new Section("mocks");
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

        for (var m = 0; m < mocks.Count; m++)
        {
            if (m == MockLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(mocks.Count - MockLimit, "mock", "mocks"));
                section.Cut = true;
                break;
            }

            var (mockName, mockType, adapter) = mocks[m];
            var type = TestRuntime.ShortName(mockType);
            var calls = adapter.ReceivedCalls();
            var label = section.Lines.Count == 0 ? "mocks" : "";
            if (calls.Count == 0)
            {
                section.Lines.Add(Label(label) + mockName + "  " + type + "  no calls");
                continue;
            }

            var members = new List<(string Name, List<CallRecord> Calls)>();
            foreach (var call in calls)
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

            for (var i = 0; i < members.Count; i++)
            {
                if (i == MemberLimit)
                {
                    section.Lines.Add(Indent + "... " + MoreLeftOut(members.Count - MemberLimit, "member", "members") + " of " + mockName);
                    section.Cut = true;
                    break;
                }

                var (name, received) = members[i];
                section.Lines.Add(Label(section.Lines.Count == 0 ? "mocks" : "") + mockName + "  " + type + "." + name + "  " + More(received.Count, "call", "calls"));
                for (var c = 0; c < received.Count; c++)
                {
                    if (received.Count > CallLimit && c == 1)
                    {
                        section.Lines.Add(CallIndent + "... " + MoreLeftOut(received.Count - 2, "call", "calls"));
                        section.Cut = true;
                        c = received.Count - 1;
                    }

                    section.Lines.Add(CallIndent + (c + 1).ToString(CultureInfo.InvariantCulture) + "  " + Call(received[c], adapter, values));
                }
            }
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

    /// <summary>One call: its arguments by parameter name, then what it returned or threw.</summary>
    private static string Call(CallRecord call, MockAdapter adapter, RecordValues values)
    {
        var names = adapter.ParameterNames(call);
        var parts = new List<string>();
        for (var i = 0; i < call.Arguments.Count; i++)
        {
            parts.Add((names.Count > i ? names[i] + " = " : "") + values.Compact(call.Arguments[i]));
        }

        var text = string.Join(", ", parts);
        var outcome = call.Threw is { } thrown
            ? "threw " + Describe(thrown)
            : call.HasReturned
                ? "returned " + (call.HasTaskResult || call.Returned is System.Threading.Tasks.Task
                    ? values.Task(call.Returned!, call.HasTaskResult, call.TaskResult)
                    : values.Compact(call.Returned))
                : "";
        return text.Length == 0 && outcome.Length == 0 ? "called" : text.Length == 0 ? outcome : outcome.Length == 0 ? text : text + "  " + outcome;
    }

    /// <summary>The <c>fakes</c> section: each service that a <c>[Fake&lt;TService&gt;]</c> parameter replaced, with its state.</summary>
    private static Section Fakes(TestContext context, RecordValues values)
    {
        var section = new Section("fakes");
        var test = context.Test;
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var parameter in test.Parameters.Concat(test.ConstructorParameters))
        {
            if (!parameter.IsFake || context.OverrideOf(parameter) is not { } fake || !seen.Add(fake))
            {
                continue;
            }

            object? state = fake is TimeProvider time ? time.GetUtcNow() : fake;
            AddValue(section.Lines, section.Lines.Count == 0 ? "fakes" : "", parameter.Name + "  " + TestRuntime.ShortName(fake.GetType()) + " = ", state, values);
        }

        return section;
    }

    /// <summary>
    /// The <c>http</c> section: the latest requests of the container's client, each with its method, path
    /// and query and status, then the content type and the start of the request body and the response body.
    /// </summary>
    private static async Task<Section> HttpAsync(TestContext context)
    {
        var section = new Section("http");
        if (context.Container is not IRecordsHttpExchanges source)
        {
            return section;
        }

        var exchanges = source.HttpExchanges;
        var first = Math.Max(0, exchanges.Count - ExchangeLimit);
        if (first > 0)
        {
            section.Lines.Add(Label("http") + "... " + first.ToString("N0", CultureInfo.InvariantCulture) + " earlier " + (first == 1 ? "request" : "requests"));
            section.Cut = true;
        }

        for (var i = first; i < exchanges.Count; i++)
        {
            var exchange = exchanges[i];
            var request = exchange.Request;
            var outcome = exchange.Response is { } response
                ? ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture) + " " + (string.IsNullOrEmpty(response.ReasonPhrase) ? response.StatusCode.ToString() : response.ReasonPhrase)
                : exchange.Exception is { } thrown ? "threw " + Describe(thrown) : "no response";
            Add(section.Lines, section.Lines.Count == 0 ? "http" : "", (i + 1).ToString(CultureInfo.InvariantCulture) + "  " + request.Method.Method + " " + PathAndQuery(request) + "  " + outcome);
            await AddBodyAsync(section, "request", request.Content);
            await AddBodyAsync(section, "response", exchange.Response?.Content);
        }

        return section;
    }

    private static string PathAndQuery(HttpRequestMessage request) =>
        request.RequestUri is not { } uri ? "" : uri.IsAbsoluteUri ? uri.PathAndQuery : uri.OriginalString;

    /// <summary>
    /// Adds the content type and the start of a body. A body with no content type and no text adds nothing.
    /// A body the test disposed or read as a stream can no longer be read, and the line says so.
    /// </summary>
    private static async Task AddBodyAsync(Section section, string label, HttpContent? content)
    {
        if (content is null)
        {
            return;
        }

        var type = content.Headers.ContentType;
        string body;
        using (var limit = new CancellationTokenSource(BodyReadLimit))
        {
            try
            {
                // ContentLength asks the content, and a disposed StreamContent throws.
                if (type is null && content.Headers.ContentLength == 0)
                {
                    return;
                }

                if (IsText(type))
                {
                    var text = await content.ReadAsStringAsync(limit.Token);
                    if (text.Length == 0 && type is null)
                    {
                        return;
                    }

                    body = text.Length == 0 ? "(empty)" : Body(text, section);
                }
                else
                {
                    var bytes = await content.ReadAsByteArrayAsync(limit.Token);
                    body = "(" + More(bytes.Length, "byte", "bytes") + ")";
                }
            }
            catch (ObjectDisposedException)
            {
                body = "(not read: the content was disposed)";
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                body = "(not read within " + BodyReadLimit.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s)";
            }
            catch (Exception thrown)
            {
                body = "(not read: " + Describe(thrown) + ")";
            }
        }

        section.Lines.Add(CallIndent + label.PadRight(10) + (type is null ? "" : type + "  ") + body);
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

    /// <summary>The start of a body on one line, with its control characters escaped and the count of the characters it left out.</summary>
    private static string Body(string text, Section section)
    {
        var rest = 0;
        if (text.Length > RecordValues.StringLimit)
        {
            rest = text.Length - RecordValues.StringLimit;
            text = text.Substring(0, RecordValues.StringLimit);
            section.Cut = true;
        }

        var written = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            _ = character switch
            {
                '\n' => written.Append("\\n"),
                '\r' => written.Append("\\r"),
                '\t' => written.Append("\\t"),
                < ' ' => written.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture)),
                _ => written.Append(character),
            };
        }

        return rest == 0 ? written.ToString() : written.Append("... ").Append(MoreLeftOut(rest, "character", "characters")).ToString();
    }

    /// <summary>Adds <paramref name="prefix"/> and a value, on the same line or, when it is long, on indented lines below.</summary>
    private static void AddValue(List<string> lines, string label, string prefix, object? value, RecordValues values, string path = "value")
    {
        var written = values.Lines(value, RecordValues.LineWidth - Indent.Length - prefix.Length, path);
        if (written.Count == 1)
        {
            lines.Add(Label(label) + prefix + written[0]);
            return;
        }

        lines.Add(Label(label) + prefix.TrimEnd());
        foreach (var line in written)
        {
            lines.Add(CallIndent + line);
        }
    }

    /// <summary>Adds a labelled value whose later lines are indented under the first.</summary>
    private static void Add(List<string> lines, string label, string value)
    {
        var parts = value.Replace("\r\n", "\n").Split('\n');
        lines.Add(Label(label) + parts[0]);
        for (var i = 1; i < parts.Length; i++)
        {
            lines.Add(Indent + parts[i]);
        }
    }

    /// <summary>A label padded to ten columns after the two-space indent. A longer label is followed by two spaces.</summary>
    private static string Label(string label) => "  " + (label.Length < 10 ? label.PadRight(10) : label + "  ");

    private static string More(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);

    /// <summary>The count of the entries a section left out, such as <c>3 more calls</c>.</summary>
    private static string MoreLeftOut(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " more " + (count == 1 ? one : many);

    private static string Quote(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary>One section of the record: its console label and its lines.</summary>
    internal sealed class Section(string name)
    {
        public string Name { get; set; } = name;

        public List<string> Lines { get; } = [];

        /// <summary>True when the section left out entries or cut a value.</summary>
        public bool Cut { get; set; }
    }
}

/// <summary>What the runner held for the record when the test failed, read before it disposed the test's scope.</summary>
internal sealed class RecordState(int attempt, bool stillRunning)
{
    public int Attempt { get; } = attempt;

    public bool StillRunning { get; } = stillRunning;

    public List<FailureRecord.Section> Sections { get; } = [];

    /// <summary>True when a value of the sections was cut.</summary>
    public bool Cut { get; set; }

    /// <summary>The exception that reading the sections threw, or null.</summary>
    public Exception? ReadFailure { get; set; }
}
