using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace VerificationGlue.Mocks;

/// <summary>Checks the order of calls across mocks.</summary>
public static class Received
{
    /// <summary>
    /// Checks that the mocks received the calls <paramref name="calls"/> makes, in that order. The
    /// calls in the block are not made. Only the received calls that match one of them are compared,
    /// so other calls to those mocks and calls to other mocks do not matter. Property reads are left out.
    /// </summary>
    /// <exception cref="ReceivedCallsException">The matching calls were received in another order, or more or fewer of them were received.</exception>
    public static void InOrder(Action calls)
    {
        var expected = MockContext.BeginInOrder();
        try
        {
            calls();
        }
        finally
        {
            MockContext.EndInOrder();
        }

        expected.Check();
    }

    /// <summary>
    /// Checks that the mocks received the calls <paramref name="calls"/> makes, in that order, for a
    /// block that awaits its mock calls. It follows the same rules as <see cref="InOrder(Action)"/>.
    /// </summary>
    /// <exception cref="ReceivedCallsException">The matching calls were received in another order, or more or fewer of them were received.</exception>
    public static void InOrder(Func<Task> calls)
    {
        var expected = MockContext.BeginInOrder();
        try
        {
            calls().GetAwaiter().GetResult();
        }
        finally
        {
            MockContext.EndInOrder();
        }

        expected.Check();
    }
}

/// <summary>The expected calls of one <see cref="Received.InOrder(Action)"/> block, in the order the block made them.</summary>
internal sealed class InOrderCalls
{
    private readonly List<(MockAdapter Adapter, CallSpec Spec)> _expected = [];

    public void Add(MockAdapter adapter, CallSpec spec)
    {
        lock (_expected)
        {
            _expected.Add((adapter, spec));
        }
    }

    /// <summary>
    /// Compares the expected calls with the received calls of the same mocks that match one of them,
    /// ordered by <see cref="CallRecord.Sequence"/>.
    /// </summary>
    public void Check()
    {
        CallCheckReports.Ran();
        (MockAdapter Adapter, CallSpec Spec)[] expected;
        lock (_expected)
        {
            expected = _expected.ToArray();
        }

        var adapters = new List<MockAdapter>();
        foreach (var (adapter, _) in expected)
        {
            if (!adapters.Exists(known => ReferenceEquals(known, adapter)))
            {
                adapters.Add(adapter);
            }
        }

        var received = new List<(MockAdapter Adapter, CallRecord Call)>();
        foreach (var adapter in adapters)
        {
            foreach (var call in adapter.ReceivedCalls())
            {
                if (!MockAdapter.IsGetter(call.MemberName) && Array.Exists(expected, e => ReferenceEquals(e.Adapter, adapter) && e.Spec.Matches(call)))
                {
                    received.Add((adapter, call));
                }
            }
        }

        received.Sort((x, y) => x.Call.Sequence.CompareTo(y.Call.Sequence));

        if (received.Count == expected.Length && Matches(expected, received))
        {
            return;
        }

        throw new ReceivedCallsException(Message(expected, received, adapters));
    }

    private static bool Matches((MockAdapter Adapter, CallSpec Spec)[] expected, List<(MockAdapter Adapter, CallRecord Call)> received)
    {
        for (var i = 0; i < expected.Length; i++)
        {
            if (!ReferenceEquals(expected[i].Adapter, received[i].Adapter) || !expected[i].Spec.Matches(received[i].Call))
            {
                return false;
            }
        }

        return true;
    }

    private static string Message(
        (MockAdapter Adapter, CallSpec Spec)[] expected,
        List<(MockAdapter Adapter, CallRecord Call)> received,
        List<MockAdapter> adapters)
    {
        var names = Names(adapters);
        var message = new StringBuilder("Expected these calls in this order:");
        for (var i = 0; i < expected.Length; i++)
        {
            message.Append("\n  ").Append(i + 1).Append(". ").Append(names[expected[i].Adapter]).Append('.').Append(expected[i].Spec);
        }

        if (received.Count == 0)
        {
            message.Append("\nReceived none of these calls.");
            return message.ToString();
        }

        message.Append("\nReceived the calls that match them in this order:");
        for (var i = 0; i < received.Count && i < MockAdapter.ListedCallLimit; i++)
        {
            message.Append("\n  ").Append(i + 1).Append(". ").Append(names[received[i].Adapter]).Append('.').Append(received[i].Call);
        }

        if (received.Count > MockAdapter.ListedCallLimit)
        {
            message.Append("\n  and ").Append(received.Count - MockAdapter.ListedCallLimit).Append(" more");
        }

        return message.ToString();
    }

    /// <summary>The mock class name of each mock, with a number after it when two mocks in the check share one.</summary>
    private static Dictionary<MockAdapter, string> Names(List<MockAdapter> adapters)
    {
        var names = new Dictionary<MockAdapter, string>(ReferenceEqualityComparer.Instance);
        foreach (var adapter in adapters)
        {
            var shared = adapters.FindAll(other => other.MockName == adapter.MockName);
            names[adapter] = shared.Count == 1 ? adapter.MockName : adapter.MockName + "#" + (shared.IndexOf(adapter) + 1);
        }

        return names;
    }
}
