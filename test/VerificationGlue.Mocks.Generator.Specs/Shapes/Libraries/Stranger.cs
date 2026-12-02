namespace Stranger;

public interface IPartlyInternal
{
    int Visible();
    internal int Hidden();
}

public interface IInternalDefault
{
    int Visible();
    internal int Hidden() => 0;
}

public abstract class HiddenAbstract
{
    public abstract int Visible();

    internal abstract int Hidden();
}

public class HiddenVirtual
{
    public HiddenVirtual()
    {
    }

    internal HiddenVirtual(int seed)
    {
    }

    public virtual int Mixed { get; internal set; }

    public virtual int Visible() => 1;

    internal virtual int Hidden() => 0;

    protected internal virtual int Shared() => 2;
}

public class InternalConstructorOnly
{
    internal InternalConstructorOnly()
    {
    }

    public virtual int Value() => 0;
}
