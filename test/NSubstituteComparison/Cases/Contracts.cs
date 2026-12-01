namespace NSubstituteComparison.Cases;

public interface ICalculator
{
    int Add(int a, int b);

    int Divide(int a, int b);

    string? Describe(string? text);

    int Sum(params int[] values);

    int Count(int[] values);

    bool TryParse(string text, out int value);

    int Scale(ref int value);

    void Reset();

    int Mode { get; set; }

    Task<int> ComputeAsync(int value);

    Task<string> NameAsync();

    ValueTask<int> CountAsync();

    Task SaveAsync();

    ValueTask FlushAsync();
}

public interface INotifier
{
    void Notify(int id);
}

public interface IConverter
{
    string Convert<T>(T value);
}

public interface ICatalog
{
    int[] Ids { get; }

    string[] Find(string text);

    IEnumerable<string> Names();

    IReadOnlyList<int> Prices();

    IList<string> List(int page);

    List<string> Tags { get; }

    IDictionary<string, int> Stock { get; }

    IAsyncEnumerable<string> StreamAsync();

    Task<int[]> IdsAsync();
}
