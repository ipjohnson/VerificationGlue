using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

[assembly: Fixture<Fixture.AssemblyServer>]

namespace Fixture;

/// <summary>
/// Writes the start and disposal of the assembly fixtures only when <c>VG_FIXTURE_FIXTURES</c> is set,
/// because they run in every run of the fixture and other specs compare whole logs.
/// </summary>
public static class AssemblyFixtureLog
{
    private static readonly bool s_enabled = Environment.GetEnvironmentVariable("VG_FIXTURE_FIXTURES") is not null;

    public static void Write(string line)
    {
        if (s_enabled)
        {
            Log.Write(line);
        }
    }
}

/// <summary>
/// Starts once for the assembly, when the first selected test starts. No static field holds it: a
/// bootstrap reads it from the scope of the container it builds.
/// </summary>
public sealed class AssemblyServer : ITestFixture<AssemblyServer>
{
    private AssemblyServer(string name) => Name = name;

    public string Name { get; }

    public static ValueTask<AssemblyServer> StartAsync(TestFixtureContext context)
    {
        AssemblyFixtureLog.Write("assembly server started");
        return new(new AssemblyServer("server_" + context.InstanceName));
    }

    public ValueTask DisposeAsync()
    {
        AssemblyFixtureLog.Write("assembly server disposed");
        return default;
    }
}

public sealed class ServerClient(string server)
{
    public string Server { get; } = server;
}

/// <summary>Reads the <see cref="AssemblyServer"/> from the scope of the container it builds.</summary>
public sealed class ServerBootstrap : ITestContainerBootstrap
{
    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        var server = context.Scope.GetValue<AssemblyServer>();
        return new(new FixtureContainer(context.Uid, null, [.. context.Overrides, new TestOverride(typeof(ServerClient), new ServerClient(server.Name), null)]));
    }
}

[Container<ServerBootstrap>]
public partial class AssemblyFixtureTests
{
    [VerifyTest]
    public void First_reads_the_assembly_server(ServerClient client, AssemblyServer server)
    {
        Log.Write($"First_reads_the_assembly_server read {server.Name}");
        Verify(client.Server == server.Name);
    }

    [VerifyTest]
    public void Second_reads_the_assembly_server(ServerClient client, AssemblyServer server)
    {
        Log.Write($"Second_reads_the_assembly_server read {server.Name}");
        Verify(client.Server == server.Name);
    }
}

[Container<ServerBootstrap>]
public partial class OtherAssemblyFixtureTests
{
    [VerifyTest]
    public void Other_class_reads_the_assembly_server(ServerClient client, AssemblyServer server)
    {
        Log.Write($"Other_class_reads_the_assembly_server read {server.Name}");
        Verify(client.Server == server.Name);
    }
}

/// <summary>A database on the <see cref="AssemblyServer"/>, which it reads because the assembly declares the server first.</summary>
public sealed class ClassDatabase : ITestFixture<ClassDatabase>
{
    private readonly string _owner;

    private ClassDatabase(string owner, string connectionString)
    {
        _owner = owner;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static ValueTask<ClassDatabase> StartAsync(TestFixtureContext context)
    {
        var server = context.Scope.GetValue<AssemblyServer>();
        Log.Write($"class database started on {context.Scope.Uid}");
        return new(new ClassDatabase(context.Scope.Uid, $"Server={server.Name};Database=db_{context.InstanceName}"));
    }

    public void Configure(TestScope scope) => scope.AddSetting("ConnectionStrings:Shop", ConnectionString);

    public ValueTask DisposeAsync()
    {
        Log.Write($"class database disposed: {_owner}");
        return default;
    }
}

/// <summary>The settings that a <see cref="SettingsBootstrap"/> container received, the last value of each key.</summary>
public sealed class ShopSettings(IReadOnlyDictionary<string, string?> values)
{
    public string? this[string key] => values.GetValueOrDefault(key);
}

/// <summary>A bootstrap that reads settings and returns them as <see cref="ShopSettings"/>.</summary>
public sealed class SettingsBootstrap : ITestContainerBootstrap, IReadsTestSettings, ISupportsChildOverrides
{
    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in context.Settings)
        {
            values[setting.Key] = setting.Value;
        }

        return new(new FixtureContainer(context.Uid, null, [.. context.Overrides, new TestOverride(typeof(ShopSettings), new ShopSettings(values), null)]));
    }
}

/// <summary>Adds a setting to each test scope.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TestSettingAttribute(string key, string value) : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Test)
        {
            scope.AddSetting(key, value);
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}

[Container<SettingsBootstrap>]
[Fixture<ClassDatabase>]
[LogScopes]
public partial class ClassFixtureTests
{
    [VerifyTest]
    public void Reads_the_class_database_setting(ShopSettings settings, ClassDatabase database)
    {
        Log.Write($"Reads_the_class_database_setting read {database.ConnectionString}");
        Verify(settings["ConnectionStrings:Shop"] == database.ConnectionString);
    }

    [VerifyTest]
    [TestSetting("ConnectionStrings:Shop", "test")]
    public void A_test_setting_replaces_the_class_setting(ShopSettings settings, ClassDatabase database)
    {
        Log.Write($"A_test_setting_replaces_the_class_setting read {database.ConnectionString}");
        Verify(settings["ConnectionStrings:Shop"] == "test");
    }
}

[Container<SettingsBootstrap>(Scope = ContainerScope.Class)]
[Fixture<ClassDatabase>]
public partial class SharedSettingsTests
{
    [VerifyTest]
    public void The_class_container_reads_the_class_setting(ShopSettings settings, ClassDatabase database) =>
        Verify(settings["ConnectionStrings:Shop"] == database.ConnectionString);

    [VerifyTest]
    [TestSetting("ConnectionStrings:Shop", "test")]
    public void Fails_when_a_test_setting_meets_a_shared_container(ShopSettings settings) =>
        Log.Write("Fails_when_a_test_setting_meets_a_shared_container ran");
}

[Container<FixtureBootstrap>]
[Fixture<ClassDatabase>]
public partial class UnreadSettingsTests
{
    [VerifyTest]
    public void Fails_when_its_container_reads_no_settings(OrderService service) =>
        Log.Write("Fails_when_its_container_reads_no_settings ran");
}

/// <summary>A clock that the classes that name it share, and that each class registers as an override.</summary>
public sealed class SharedClock : ITestFixture<SharedClock>, IClock
{
    public DateTime Now => new(2002, 2, 2);

    public static ValueTask<SharedClock> StartAsync(TestFixtureContext context)
    {
        AssemblyFixtureLog.Write("shared clock started");
        return new(new SharedClock());
    }

    public void Configure(TestScope scope) => scope.AddOverride<IClock>(this);

    public ValueTask DisposeAsync()
    {
        AssemblyFixtureLog.Write("shared clock disposed");
        return default;
    }
}

[Container<FixtureBootstrap>]
[Fixture<SharedClock>(Scope = TestScopeKind.Assembly)]
public partial class LazyFixtureTests
{
    [VerifyTest]
    public void First_class_gets_the_shared_clock(OrderService service, SharedClock clock) =>
        Verify(ReferenceEquals(service.Clock, clock));
}

[Container<FixtureBootstrap>]
[Fixture<SharedClock>(Scope = TestScopeKind.Assembly)]
public partial class OtherLazyFixtureTests
{
    [VerifyTest]
    public void Second_class_gets_the_same_clock(OrderService service, SharedClock clock) =>
        Verify(ReferenceEquals(service.Clock, clock));
}

public sealed class TestDatabase : ITestFixture<TestDatabase>
{
    private TestDatabase(string name) => Name = name;

    public string Name { get; }

    public static ValueTask<TestDatabase> StartAsync(TestFixtureContext context)
    {
        var database = new TestDatabase("test_" + context.InstanceName);
        Log.Write($"test database {database.Name} started for {context.Scope.Uid}");
        return new(database);
    }

    public ValueTask DisposeAsync()
    {
        Log.Write($"test database {Name} disposed");
        return default;
    }
}

[Container<FixtureBootstrap>]
[Fixture<TestDatabase>(Scope = TestScopeKind.Test)]
public partial class TestFixtureTests
{
    [VerifyTest]
    public void First_gets_its_own_database(OrderService service, TestDatabase database) =>
        Log.Write($"First_gets_its_own_database used {database.Name}");

    [VerifyTest]
    public void Second_gets_its_own_database(OrderService service, TestDatabase database) =>
        Log.Write($"Second_gets_its_own_database used {database.Name}");
}

[Container<FixtureBootstrap>]
[Fixture<TestDatabase>(Scope = TestScopeKind.Test)]
public partial class RetriedFixtureTests
{
    [VerifyTest]
    [Retry(1)]
    public void Gets_a_new_test_fixture_on_each_attempt(OrderService service, TestDatabase database, TestContext context)
    {
        Log.Write($"Gets_a_new_test_fixture_on_each_attempt attempt {context.Attempt} used {database.Name}");
        Verify(context.Attempt == 2);
    }
}

public sealed class BrokenServer : ITestFixture<BrokenServer>
{
    public static ValueTask<BrokenServer> StartAsync(TestFixtureContext context)
    {
        Log.Write("broken server start");
        throw new InvalidOperationException("The server failed to start.");
    }

    public ValueTask DisposeAsync() => default;
}

[Fixture<BrokenServer>(Scope = TestScopeKind.Assembly)]
public partial class BrokenFixtureTests
{
    [VerifyTest]
    public void Fails_when_its_fixture_fails() => Log.Write("Fails_when_its_fixture_fails ran");
}

[Fixture<BrokenServer>(Scope = TestScopeKind.Assembly)]
public partial class OtherBrokenFixtureTests
{
    [VerifyTest]
    public void Fails_with_the_kept_failure() => Log.Write("Fails_with_the_kept_failure ran");
}

public sealed class MissingServer : ITestFixture<MissingServer>
{
    public static ValueTask<MissingServer> StartAsync(TestFixtureContext context)
    {
        Skip.Test("The server is not installed.");
        return default;
    }

    public ValueTask DisposeAsync() => default;
}

[Fixture<MissingServer>]
public partial class SkippedFixtureTests
{
    [VerifyTest]
    public void Is_skipped_when_its_fixture_skips() => Log.Write("Is_skipped_when_its_fixture_skips ran");
}

public sealed record Color(string Name);

/// <summary>Holds a <see cref="Color"/> on each class scope, and logs what a second value for the same type does.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ClassColorAttribute(string name) : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Class)
        {
            scope.SetValue(new Color(name));
            try
            {
                scope.SetValue(new Color("again"));
            }
            catch (InvalidOperationException failure)
            {
                Log.Write("second SetValue: " + failure.Message);
            }
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}

[ClassColor("blue")]
public partial class ScopeValueTests
{
    [VerifyTest]
    public void A_test_scope_reads_the_class_value_and_its_own_wins(TestContext context)
    {
        Verify(context.Scope.GetValue<Color>().Name == "blue");
        Verify(!context.Scope.TryGetValue<Color>(out _, "other"));

        context.Scope.SetValue(new Color("red"));

        Verify(context.Scope.GetValue<Color>().Name == "red");
        Verify(context.Scope.Parent!.GetValue<Color>().Name == "blue");
    }

    [VerifyTest]
    public void Settings_are_closed_once_the_test_runs(TestContext context)
    {
        var message = "";
        try
        {
            context.Scope.AddSetting("Late", "value");
        }
        catch (InvalidOperationException failure)
        {
            message = failure.Message;
        }

        Verify(message.StartsWith("Overrides and settings must be added before the scope's containers are built", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void GetValue_names_the_type_it_did_not_find(TestContext context) => context.Scope.GetValue<Uri>();
}
