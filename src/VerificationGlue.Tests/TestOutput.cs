using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace VerificationGlue.Tests;

/// <summary>
/// Collects what one test writes through <see cref="ITestOutput"/>, <see cref="Console.Out"/> and
/// <see cref="Console.Error"/>, and the files it adds. Writes after <see cref="End"/> are dropped,
/// because the result has been published.
/// </summary>
internal sealed class TestOutput : ITestOutput
{
    private static readonly AsyncLocal<TestOutput?> s_current = new();
    private static TestOutput? s_process;

    private readonly StringBuilder _text = new();
    private readonly StringBuilder _error = new();
    private readonly List<TestFile> _files = [];
    private volatile bool _ended;

    /// <summary>
    /// The output of the test whose code runs on this flow, or null. A flow the test started, such as the
    /// build of a shared container, keeps it. It is null once the test has ended. In a child process every
    /// flow has the output of the child's test.
    /// </summary>
    public static TestOutput? Current => (s_current.Value ?? s_process) is { _ended: false } current ? current : null;

    /// <summary>Receives each write as it is made, or is null. A child process writes it to its record file.</summary>
    public ITestOutputSink? Sink { get; init; }

    /// <summary>The text written to standard output and through <see cref="ITestOutput"/>.</summary>
    public string Text
    {
        get
        {
            lock (_text)
            {
                return _text.ToString();
            }
        }
    }

    /// <summary>The text written to standard error.</summary>
    public string Error
    {
        get
        {
            lock (_text)
            {
                return _error.ToString();
            }
        }
    }

    /// <summary>The copies of the files the test added, in the order it added them.</summary>
    public IReadOnlyList<TestFile> Files
    {
        get
        {
            lock (_text)
            {
                return [.. _files];
            }
        }
    }

    /// <summary>Makes this output <see cref="Current"/> on the calling flow.</summary>
    public void Enter() => s_current.Value = this;

    /// <summary>Makes this output <see cref="Current"/> on every flow that has no output of its own, until it ends.</summary>
    public void EnterProcess() => s_process = this;

    /// <summary>Stops collecting, and clears <see cref="Current"/> on the calling flow.</summary>
    public void End()
    {
        _ended = true;
        s_current.Value = null;
    }

    public void WriteLine(string message)
    {
        lock (_text)
        {
            if (!_ended)
            {
                _text.Append(message).Append('\n');
                Sink?.Write(message + "\n", false);
            }
        }
    }

    public void Write(ReadOnlySpan<char> text, bool error)
    {
        lock (_text)
        {
            if (!_ended)
            {
                (error ? _error : _text).Append(text);
                Sink?.Write(text.ToString(), error);
            }
        }
    }

    public void Add(TestFile file)
    {
        lock (_text)
        {
            _files.Add(file);
            Sink?.Add(file);
        }
    }

    /// <summary>An ended copy of this output with <paramref name="lines"/> after the first <paramref name="after"/> lines of its text.</summary>
    public TestOutput Insert(string lines, int after)
    {
        var text = Text;
        var at = 0;
        for (var line = 0; line < after && at < text.Length; line++)
        {
            var end = text.IndexOf('\n', at);
            at = end < 0 ? text.Length : end + 1;
        }

        var copy = new TestOutput();
        copy.Write(text[..at] + lines + text[at..], error: false);
        if (Error is { Length: > 0 } error)
        {
            copy.Write(error, error: true);
        }

        foreach (var file in Files)
        {
            copy.Add(file);
        }

        copy.End();
        return copy;
    }
}

/// <summary>A copy of a file that a test added to its result, under the results directory.</summary>
internal sealed record TestFile(string Path, string? Description);

/// <summary>Copies the files that tests add under the results directory.</summary>
internal static class TestFiles
{
    private const int MaxFolderLength = 80;

    /// <summary>
    /// Copies <paramref name="path"/> to <c>files/&lt;test&gt;/</c> under <paramref name="resultsDirectory"/>
    /// and returns the copy's full path. A name the folder already has gets <c>_1</c>, <c>_2</c> and so on
    /// before its extension, so no copy replaces another.
    /// </summary>
    public static string Copy(string resultsDirectory, string uid, string path)
    {
        var source = new FileInfo(path);
        if (!source.Exists)
        {
            throw new FileNotFoundException($"AddFile cannot attach {path} to the test's result, because the file does not exist.", path);
        }

        var directory = Directory.CreateDirectory(Path.Combine(Path.GetFullPath(resultsDirectory), "files", FolderName(uid)));
        var name = source.Name;
        for (var attempt = 1; ; attempt++)
        {
            var target = Path.Combine(directory.FullName, name);
            try
            {
                source.CopyTo(target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target))
            {
                name = Path.GetFileNameWithoutExtension(source.Name) + "_" + attempt + source.Extension;
            }
        }
    }

    /// <summary>
    /// The test's folder: its UID with each character other than an ASCII letter, a digit, <c>.</c>,
    /// <c>-</c> and <c>_</c> replaced by <c>_</c>. A long UID is cut and ends with a hash of the whole
    /// UID, so two tests that share a long prefix get different folders.
    /// </summary>
    internal static string FolderName(string uid)
    {
        var text = new StringBuilder(uid.Length);
        foreach (var character in uid)
        {
            text.Append(char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_' ? character : '_');
        }

        if (text.Length > MaxFolderLength)
        {
            var hash = 2166136261u;
            foreach (var character in uid)
            {
                hash = (hash ^ character) * 16777619u;
            }

            text.Length = MaxFolderLength - 9;
            text.Append('-').Append(hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture));
        }

        return text.ToString().TrimEnd('.');
    }
}

/// <summary>
/// The writer that <see cref="Console.Out"/> or <see cref="Console.Error"/> is set to while tests run.
/// A write from a test's flow goes to that test's output. Any other write goes to the console.
/// </summary>
internal sealed class TestConsoleWriter(TextWriter console, bool error) : TextWriter
{
    public override Encoding Encoding => console.Encoding;

    public override IFormatProvider FormatProvider => console.FormatProvider;

    public override void Write(char value)
    {
        if (TestOutput.Current is { } output)
        {
            output.Write(new ReadOnlySpan<char>(in value), error);
        }
        else
        {
            console.Write(value);
        }
    }

    public override void Write(char[] buffer, int index, int count) => Write(new ReadOnlySpan<char>(buffer, index, count));

    public override void Write(ReadOnlySpan<char> buffer)
    {
        if (TestOutput.Current is { } output)
        {
            output.Write(buffer, error);
        }
        else
        {
            console.Write(buffer);
        }
    }

    public override void Write(string? value)
    {
        if (TestOutput.Current is { } output)
        {
            output.Write(value, error);
        }
        else
        {
            console.Write(value);
        }
    }

    public override void WriteLine()
    {
        if (TestOutput.Current is { } output)
        {
            output.Write("\n", error);
        }
        else
        {
            console.WriteLine();
        }
    }

    public override void WriteLine(ReadOnlySpan<char> buffer)
    {
        if (TestOutput.Current is { } output)
        {
            output.Write(buffer, error);
            output.Write("\n", error);
        }
        else
        {
            console.WriteLine(buffer);
        }
    }

    public override void WriteLine(string? value)
    {
        if (TestOutput.Current is { } output)
        {
            output.Write(value, error);
            output.Write("\n", error);
        }
        else
        {
            console.WriteLine(value);
        }
    }

    public override void Flush() => console.Flush();
}

/// <summary>Sets <see cref="Console.Out"/> and <see cref="Console.Error"/> to a <see cref="TestConsoleWriter"/> while tests run.</summary>
internal static class TestConsole
{
    private static readonly object s_gate = new();
    private static int s_runs;
    private static TextWriter? s_out;
    private static TextWriter? s_error;

    /// <summary>
    /// Routes console writes to the tests until the result is disposed, and then restores the writers
    /// the console had. Runs that overlap share one router.
    /// </summary>
    public static IDisposable Capture()
    {
        lock (s_gate)
        {
            if (s_runs++ == 0)
            {
                s_out = Console.Out;
                s_error = Console.Error;
                Console.SetOut(new TestConsoleWriter(s_out, error: false));
                Console.SetError(new TestConsoleWriter(s_error, error: true));
            }
        }

        return new Release();
    }

    private sealed class Release : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0)
            {
                return;
            }

            lock (s_gate)
            {
                if (--s_runs == 0)
                {
                    Console.SetOut(s_out!);
                    Console.SetError(s_error!);
                    s_out = null;
                    s_error = null;
                }
            }
        }
    }
}
