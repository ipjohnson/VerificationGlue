// case: mocks-shape-0019
// layer: shape
// origin: mocks.md, Class mocks: the members a class mock overrides and the constructors it repeats
// expect: pass
// library: Libraries/Friend.cs

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Shapes.Classes;

public abstract class Everything
{
    private readonly int[] _slots = new int[4];

    protected Everything(int seed, string? name, params int[] extra)
    {
    }

    protected Everything(in DateTime when, ref readonly int count)
    {
    }

    public Everything(Everything copy)
    {
    }

    private Everything()
    {
    }

    // Left out: a mock cannot pass an argument array to a ref or out parameter.
    protected Everything(ref int counter)
    {
    }

    public virtual int Property { get; set; }

    public virtual int ReadOnly => 0;

    public virtual int InitOnly { get; init; }

    public virtual int ProtectedSetter { get; protected set; }

    public virtual int ProtectedGetter { protected get; set; }

    public virtual int PrivateSetter { get; private set; }

    public abstract string AbstractProperty { get; set; }

    public virtual int this[int index]
    {
        get => 0;
        set { }
    }

    public abstract int this[string key] { get; }

    public virtual event EventHandler? Changed;

    public abstract event EventHandler<int>? Counted;

    public abstract int Abstract(int value);

    public virtual void Void()
    {
    }

    public virtual bool TryGet(string key, out int value)
    {
        value = 0;
        return false;
    }

    public virtual void Swap(ref int a, in int b, ref readonly int c)
    {
    }

    public virtual ref int Slot(int index) => ref _slots[index];

    public virtual ref readonly int ReadSlot(int index) => ref _slots[index];

    public virtual T Echo<T>(T value) => value;

    public virtual T? Constrained<T>(T value)
        where T : class => value;

    public virtual TStruct Valued<TStruct>(TStruct value)
        where TStruct : struct => value;

    public virtual Task Run() => Task.CompletedTask;

    public virtual Task<int> Count() => Task.FromResult(0);

    public virtual ValueTask<string> Name() => new("x");

    public virtual IReadOnlyList<int> Ids() => [];

    // The override passes a copy of the span to the adapter, and the base member gets the caller's span.
    public virtual int Parse(ReadOnlySpan<char> text) => text.Length;

    protected abstract int ProtectedAbstract(int value);

    protected virtual int ProtectedVirtual() => 0;

    protected internal virtual int ProtectedInternal() => 0;

    internal virtual int Internal() => 0;

    private protected virtual int PrivateProtected() => 0;

    // Kept: a mock does not override the members of object.
    public override string ToString() => "kept";

    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    public override int GetHashCode() => 0;

    public int NotVirtual() => 0;

    public static int Static() => 0;
}

public class Root
{
    public virtual int Overridden() => 0;

    public virtual int Hidden() => 0;

    public virtual int SealedLater() => 0;

    public virtual int NameHidden() => 0;

    public virtual int Generic<T>(T value) => 0;
}

public class Middle : Root
{
    public int NameHidden;

    public override int Overridden() => 1;

    public new virtual int Hidden() => 1;

    public sealed override int SealedLater() => 1;
}

public class Repository<T>
    where T : class
{
    public Repository(T seed)
    {
    }

    public virtual T? Find(int id) => null;

    public virtual IEnumerable<T> All() => [];
}

public class WithRequired
{
    public required string Name { get; set; }

    public virtual required int Size { get; set; }

    public virtual int Value() => 0;
}

public class ObsoleteConstructor
{
    [Obsolete("Use the parameterless constructor.", true)]
    public ObsoleteConstructor(int value)
    {
    }

    public ObsoleteConstructor()
    {
    }

    public virtual int Value() => 0;
}

public abstract class WithProtectedTypes
{
    // Left out: the mock's public constructor cannot name the protected Token.
    protected WithProtectedTypes(Token token)
    {
    }

    protected WithProtectedTypes()
    {
    }

    protected abstract Token Make(Token input);

    protected class Token
    {
    }
}

public class MockTargets
{
    public Everything? Everything;
    public Middle? Middle;
    public Repository<string>? Repository;
    public WithRequired? WithRequired;
    public ObsoleteConstructor? ObsoleteConstructor;
    public WithProtectedTypes? WithProtectedTypes;
    public Friend.FriendAbstract? FriendAbstract;
    public System.IO.Stream? Stream;
    public System.Net.Http.HttpMessageHandler? Handler;
    public Exception? Exception;
}
