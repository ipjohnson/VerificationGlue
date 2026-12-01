// case: mocks-shape-0018
// layer: shape
// origin: mocks.md, auto-values: an empty array or collection for array and collection return types
// expect: pass

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Shapes.Collections;

public interface ICollections
{
    int[] Array();
    string?[]? NullableArray { get; }
    int[][] Jagged();
    int[,] Grid();
    IEnumerable<string> Enumerable();
    IReadOnlyCollection<int> ReadOnlyCollection();
    IReadOnlyList<int> ReadOnlyList { get; }
    ICollection<int> Collection();
    IList<string?> List { get; set; }
    List<int> ConcreteList();
    ISet<int> Set();
    IReadOnlySet<int> ReadOnlySet();
    HashSet<int> ConcreteSet();
    IDictionary<string, int> Dictionary();
    IReadOnlyDictionary<string?, int> ReadOnlyDictionary();
    Dictionary<string, List<int>> ConcreteDictionary();
    IAsyncEnumerable<string> Stream();
    Task<int[]> ArrayAsync();
    ValueTask<IReadOnlyList<string>> ListAsync();
    IList<int> this[int index] { get; }
    ref int[] Slot();
}

public interface IGenericCollections<TKey, TValue>
    where TValue : class
{
    IEnumerable<TValue> All();
    IDictionary<TKey, TValue> Index();
    IAsyncEnumerable<TValue> Stream();
    T[] Many<T>();
    IList<T> Generic<T>(T value);
    Task<ISet<T>> SetAsync<T>() where T : struct;
}

public interface IRefStructCollections
{
    // A collection of a ref struct, or of a type parameter that allows one, keeps default.
    IEnumerable<T> Spans<T>() where T : allows ref struct;
    IEnumerable<ReadOnlySpan<int>> ConcreteSpans();
    IAsyncEnumerable<T> StreamSpans<T>() where T : allows ref struct;
}
