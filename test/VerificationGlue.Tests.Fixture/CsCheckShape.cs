namespace CsCheck;

// The shape of CsCheck's Gen and Check.Sample, so NoCheckTests can call a property without the package.

public sealed class Gen<T>(Func<int, T> next)
{
    internal T Next(int seed) => next(seed);
}

public static class Gen
{
    public static readonly Gen<int> Int = new(seed => seed);
}

public static class Check
{
    public static void Sample<T>(this Gen<T> gen, Func<T, bool> predicate, long iter = 100)
    {
        for (var seed = 0; seed < iter; seed++)
        {
            var value = gen.Next(seed);
            if (!predicate(value))
            {
                throw new InvalidOperationException($"Sample failed for {value}.");
            }
        }
    }
}
