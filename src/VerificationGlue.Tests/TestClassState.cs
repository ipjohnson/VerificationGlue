using System;
using System.Collections.Generic;
using System.ComponentModel;
using VerificationGlue.Mocks;

namespace VerificationGlue.Tests;

/// <summary>
/// A <c>partial</c> test class gets an explicit implementation from the registration generator, which writes its
/// fields and auto-properties to the failure record.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ITestClassState
{
    /// <summary>Adds each field and auto-property of the instance, then each static one, to <paramref name="state"/>.</summary>
    /// <param name="state">The class state of the record.</param>
    void WriteState(TestClassState state);
}

/// <summary>
/// The fields of a test class as the record's <c>class</c> section shows them. Generated code adds each one in
/// declaration order. Nothing is written until the record is built.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestClassState
{
    private readonly List<ClassMember> _members = [];
    private readonly List<string> _notReadable = [];

    internal TestClassState()
    {
    }

    /// <summary>The members that have a value, in the order they were added.</summary>
    internal IReadOnlyList<ClassMember> Members => _members;

    /// <summary>The names of the members that are null or default, in the order they were added.</summary>
    internal List<string> Defaults { get; } = [];

    /// <summary>The names of the members that generated code cannot read.</summary>
    internal IReadOnlyList<string> NotReadable => _notReadable;

    /// <summary>The mocks the members hold, by member name, for the record's <c>mocks</c> section.</summary>
    internal List<(string Name, Type Type, object Mock)> Mocks { get; } = [];

    /// <summary>Adds an instance field or auto-property.</summary>
    /// <typeparam name="T">The declared type of the member.</typeparam>
    /// <param name="name">The name of the member, or of a primary constructor parameter.</param>
    /// <param name="value">The value of the member.</param>
    public void Field<T>(string name, T value) => Add(name, value, shared: false);

    /// <summary>Adds a static field or auto-property, which the record marks as shared.</summary>
    /// <typeparam name="T">The declared type of the member.</typeparam>
    /// <param name="name">The name of the member.</param>
    /// <param name="value">The value of the member.</param>
    public void Shared<T>(string name, T value) => Add(name, value, shared: true);

    /// <summary>Names a member that generated code cannot read, such as a primary constructor parameter of a class that is not <c>partial</c>.</summary>
    /// <param name="name">The name of the member.</param>
    public void NotRead(string name) => _notReadable.Add(name);

    private void Add<T>(string name, T value, bool shared)
    {
        var shown = shared ? name + " (shared)" : name;
        if (IsDefault(value))
        {
            Defaults.Add(shown);
            return;
        }

        if (value is IMock or Delegate { Target: IMock })
        {
            Mocks.Add((name, typeof(T), value));
        }

        _members.Add(new ClassMember<T>(shown, name, value, value is IMock or Delegate { Target: IMock }));
    }

    private static bool IsDefault<T>(T value)
    {
        if (value is null)
        {
            return true;
        }

        try
        {
            return EqualityComparer<T>.Default.Equals(value, default!);
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>One member of the class state with a value.</summary>
internal abstract class ClassMember(string shown, string name, bool isMock)
{
    /// <summary>The name as the record shows it, with <c>(shared)</c> after a static member.</summary>
    public string Shown { get; } = shown;

    /// <summary>The member's name, which a <c>$ref</c> to an object inside its value names.</summary>
    public string Name { get; } = name;

    public bool IsMock { get; } = isMock;

    /// <summary>The short name of the member's declared type.</summary>
    public abstract string TypeName { get; }

    /// <summary>The value as the record writes it, with the writer for the member's declared type.</summary>
    public abstract IReadOnlyList<string> Lines(RecordValues values, int width);
}

internal sealed class ClassMember<T>(string shown, string name, T value, bool isMock) : ClassMember(shown, name, isMock)
{
    public override string TypeName => TestRuntime.ShortName(typeof(T));

    public override IReadOnlyList<string> Lines(RecordValues values, int width) => values.Lines(value, width, Name);
}

/// <summary>
/// What the runner read for the record when the test body failed, before it disposed the test class: the values
/// of the record, which later sections share, and the <c>history</c>, <c>tracked</c> and <c>class</c> sections.
/// </summary>
internal sealed class TestState(RecordValues values)
{
    public RecordValues Values { get; } = values;

    public List<FailureRecord.Section> Sections { get; } = [];

    /// <summary>The mocks the test class's fields hold, for the <c>mocks</c> section.</summary>
    public List<(string Name, Type Type, object Mock)> Mocks { get; } = [];
}
