[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ShapeCase")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Hardening.Specs")]

namespace Friend;

internal interface IFriendOnly
{
    int Count();
}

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

public abstract class FriendAbstract
{
    internal FriendAbstract()
    {
    }

    public abstract int Visible();

    internal abstract int Hidden();

    protected internal abstract int Shared();
}
