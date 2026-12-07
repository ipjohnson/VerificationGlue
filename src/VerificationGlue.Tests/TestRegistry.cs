using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace VerificationGlue.Tests;

/// <summary>
/// The tests of the running assembly. Generated module initializers add them before <c>Main</c>
/// runs, so discovery does no scanning.
/// </summary>
public static class TestRegistry
{
    // Each entry is a TestDescriptor or a RegisteredClass, in registration order.
    private static readonly List<object> s_entries = [];
    private static readonly object s_lock = new();

    /// <summary>Adds a test. Generated code calls this.</summary>
    /// <param name="test">The test to add.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Add(TestDescriptor test)
    {
        lock (s_lock)
        {
            s_entries.Add(test);
        }
    }

    /// <summary>
    /// Adds the tests of a class. Generated code calls this. It keeps <paramref name="info"/> and
    /// <paramref name="hooks"/>, and <see cref="Tests"/> creates their descriptors when it is first read.
    /// </summary>
    /// <param name="info">The class, its methods and their rows.</param>
    /// <param name="hooks">The class's code.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void AddClass(TestClassInfo info, TestClassHooks hooks)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(hooks);
        lock (s_lock)
        {
            s_entries.Add(new RegisteredClass(info, hooks));
        }
    }

    /// <summary>Sets the factory of the assembly's attributes. Generated code calls this.</summary>
    /// <param name="create">Creates the attributes of the test assembly.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void SetAssemblyAttributes(Func<IReadOnlyList<Attribute>> create) => CreateAssemblyAttributes = create;

    /// <summary>Creates the attributes of the test assembly. The runner calls it inside the assembly scope.</summary>
    internal static Func<IReadOnlyList<Attribute>> CreateAssemblyAttributes { get; private set; } = static () => [];

    /// <summary>
    /// The registered tests, in registration order. A class added with <see cref="AddClass"/> gives one test
    /// for each method, class row and row.
    /// </summary>
    public static IReadOnlyList<TestDescriptor> Tests
    {
        get
        {
            lock (s_lock)
            {
                var tests = new List<TestDescriptor>(s_entries.Count);
                foreach (var entry in s_entries)
                {
                    if (entry is TestDescriptor test)
                    {
                        tests.Add(test);
                    }
                    else
                    {
                        var registered = (RegisteredClass)entry;
                        tests.AddRange(registered.Tests ??= registered.Info.CreateDescriptors(registered.Hooks));
                    }
                }

                return tests.ToArray();
            }
        }
    }

    private sealed class RegisteredClass(TestClassInfo info, TestClassHooks hooks)
    {
        public TestClassInfo Info { get; } = info;

        public TestClassHooks Hooks { get; } = hooks;

        public List<TestDescriptor>? Tests { get; set; }
    }
}
