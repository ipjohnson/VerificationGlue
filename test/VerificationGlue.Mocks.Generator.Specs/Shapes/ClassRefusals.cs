// case: mocks-shape-0020
// layer: shape
// origin: mocks.md, Class mocks: classes the generator refuses with VGM0001, and the hidden members of one it mocks
// expect: VGM0001
// library: Libraries/Stranger.cs

namespace Shapes.ClassRefusals;

public record Record
{
    public virtual int Value() => 0;
}

public class PrivateConstructor
{
    private PrivateConstructor()
    {
    }

    public virtual int Value() => 0;
}

public class RefConstructor
{
    public RefConstructor(ref int counter)
    {
    }

    public virtual int Value() => 0;
}

public delegate void Handler();

public class MockTargets
{
    public Record? Record;
    public PrivateConstructor? PrivateConstructor;
    public RefConstructor? RefConstructor;
    public Handler? Handler;
    public System.DayOfWeek Day;

    // Refused: the internal abstract member cannot be overridden outside its assembly.
    public Stranger.HiddenAbstract? HiddenAbstract;

    // Refused: the only constructor is internal to its assembly.
    public Stranger.InternalConstructorOnly? InternalConstructorOnly;

    // Mocked: the internal virtual member and the internal setter keep their base behaviour.
    public Stranger.HiddenVirtual? HiddenVirtual;
}
