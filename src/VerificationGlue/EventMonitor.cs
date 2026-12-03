using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace VerificationGlue;

/// <summary>One raise of an event that an <see cref="EventMonitor{TArgs}"/> recorded.</summary>
/// <typeparam name="TArgs">The type of the event's arguments.</typeparam>
/// <param name="Sender">The sender the publisher passed, or null for an event without one.</param>
/// <param name="Args">The arguments the publisher passed.</param>
public sealed record EventDelivery<TArgs>(object? Sender, TArgs Args);

/// <summary>
/// Records each raise of one event of a real object, from the <c>MonitorEvent</c> call that
/// subscribes it until <see cref="Dispose"/> removes the handler. Create one with
/// <c>using var placed = MonitorEvent&lt;OrderPlaced&gt;(h =&gt; shop.OrderPlaced += h, h =&gt; shop.OrderPlaced -= h);</c>
/// </summary>
/// <remarks>
/// <see cref="NotRaised"/>, <see cref="RaisedOnce(string, int)"/> and <see cref="Raised"/> throw a
/// <see cref="VerifyException"/> that names the event and lists each raise. They throw inside a
/// <see cref="VerifyScope"/> too. The raises stay readable after <see cref="Dispose"/>. A raise
/// from any thread is recorded.
/// </remarks>
/// <typeparam name="TArgs">The type of the event's arguments.</typeparam>
public sealed class EventMonitor<TArgs> : IDisposable
{
    private const int MaxListedRaises = 10;

    private readonly object _gate = new();
    private readonly List<EventDelivery<TArgs>> _deliveries = new();
    private Action? _detach;
    private bool _disposed;

    private EventMonitor(string eventName)
    {
        EventName = eventName;
    }

    /// <summary>The event, as the subscribe lambda names it, such as <c>shop.OrderPlaced</c>.</summary>
    public string EventName { get; }

    /// <summary>The number of raises recorded so far.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _deliveries.Count;
            }
        }
    }

    /// <summary>A copy of the raises recorded so far, in the order the publisher raised them.</summary>
    public IReadOnlyList<EventDelivery<TArgs>> Deliveries => Snapshot();

    /// <summary>A copy of the arguments of the raises recorded so far, in the order the publisher raised them.</summary>
    public IReadOnlyList<TArgs> Args => ArgsOf(Snapshot());

    /// <summary>Throws a <see cref="VerifyException"/> that lists the raises when the event was raised.</summary>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public void NotRaised(
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var deliveries = Snapshot();
        if (deliveries.Length != 0)
        {
            throw Failure(nameof(NotRaised), EventName, "expected no raise, but found " + Raises(deliveries.Length), deliveries, file, line);
        }
    }

    /// <summary>
    /// Returns the arguments of the only raise. Throws a <see cref="VerifyException"/> that lists the
    /// raises when the event was raised no times or more than once.
    /// </summary>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public TArgs RaisedOnce(
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var deliveries = Snapshot();
        if (deliveries.Length == 1)
        {
            return deliveries[0].Args;
        }

        throw Failure(nameof(RaisedOnce), EventName, "expected 1 raise, but found " + Raises(deliveries.Length), deliveries, file, line);
    }

    /// <summary>
    /// Returns the arguments of the only raise whose arguments match <paramref name="predicate"/>.
    /// Throws a <see cref="VerifyException"/> that lists every raise when none or more than one match.
    /// </summary>
    /// <param name="predicate">The test the arguments of each raise are matched with.</param>
    /// <param name="predicateExpression">The source text of <paramref name="predicate"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public TArgs RaisedOnce(
        Func<TArgs, bool> predicate,
        [CallerArgumentExpression(nameof(predicate))] string? predicateExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var deliveries = Snapshot();
        var matches = 0;
        var match = default(TArgs)!;
        foreach (var delivery in deliveries)
        {
            if (predicate(delivery.Args) && matches++ == 0)
            {
                match = delivery.Args;
            }
        }

        if (matches == 1)
        {
            return match;
        }

        var expression = predicateExpression is null ? EventName : EventName + ", " + predicateExpression;
        var message = "expected 1 matching raise, but found " + matches.ToString(CultureInfo.InvariantCulture) + " of " + Raises(deliveries.Length);
        throw Failure(nameof(RaisedOnce), expression, message, deliveries, file, line);
    }

    /// <summary>
    /// Returns the arguments of the raises in the order the publisher raised them. Throws a
    /// <see cref="VerifyException"/> that lists the raises when the event was not raised exactly
    /// <paramref name="times"/> times.
    /// </summary>
    /// <param name="times">The number of raises the event must have.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public IReadOnlyList<TArgs> Raised(
        int times,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(times);

        var deliveries = Snapshot();
        if (deliveries.Length == times)
        {
            return ArgsOf(deliveries);
        }

        throw Failure(nameof(Raised), EventName, "expected " + Raises(times) + ", but found " + Raises(deliveries.Length), deliveries, file, line);
    }

    /// <summary>
    /// Removes the handler from the event. A raise after this call is not recorded, also when the
    /// unsubscribe lambda did not remove the handler. A second call does nothing.
    /// </summary>
    public void Dispose()
    {
        Action? detach;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            detach = _detach;
            _detach = null;
        }

        detach?.Invoke();
    }

    /// <summary>The event and its raises, such as <c>shop.OrderPlaced, 1 raise: [0] OrderPlaced { Id = 7 } from Shop</c>.</summary>
    public override string ToString()
    {
        var deliveries = Snapshot();
        var text = new StringBuilder(EventName).Append(", ");
        if (deliveries.Length == 0)
        {
            return text.Append("no raises").ToString();
        }

        text.Append(Raises(deliveries.Length)).Append(": ");
        for (var index = 0; index < deliveries.Length && index < MaxListedRaises; index++)
        {
            text.Append(index == 0 ? "" : ", ").Append(Describe(index, deliveries[index]));
        }

        return deliveries.Length > MaxListedRaises ? text.Append(", …").ToString() : text.ToString();
    }

    internal static EventMonitor<TArgs> Start<THandler>(
        Func<EventHandler<TArgs>, THandler> adapt,
        Action<THandler> subscribe,
        Action<THandler> unsubscribe,
        string? subscribeExpression,
        string? unsubscribeExpression)
        where THandler : Delegate
    {
        ArgumentNullException.ThrowIfNull(adapt);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);

        // An unsubscribe lambda copied from the subscribe lambda compiles, and its Dispose would add
        // a second handler instead of removing the first.
        if (unsubscribeExpression is not null && unsubscribeExpression.Contains("+=", StringComparison.Ordinal) && !unsubscribeExpression.Contains("-=", StringComparison.Ordinal))
        {
            throw new ArgumentException($"The unsubscribe lambda adds the handler: {unsubscribeExpression}. Remove it with -=.", nameof(unsubscribe));
        }

        var monitor = new EventMonitor<TArgs>(NameOf(subscribeExpression));
        var handler = adapt(monitor.OnRaised) ?? throw new ArgumentException("The adapt lambda returned null.", nameof(adapt));
        monitor._detach = () => unsubscribe(handler);
        subscribe(handler);
        return monitor;
    }

    /// <summary>The event that a lambda such as <c>h =&gt; shop.OrderPlaced += h</c> subscribes to, or the whole text when it has another form.</summary>
    internal static string NameOf(string? subscribeExpression)
    {
        if (subscribeExpression is null || subscribeExpression.Trim().Length == 0)
        {
            return "event";
        }

        var text = subscribeExpression.Trim();
        var arrow = text.IndexOf("=>", StringComparison.Ordinal);
        var body = arrow < 0 ? text : text.Substring(arrow + 2);
        var add = body.IndexOf("+=", StringComparison.Ordinal);
        if (add < 0)
        {
            return text;
        }

        var name = body.Substring(0, add).Trim().TrimStart('{').Trim();
        return name.Length == 0 ? text : name;
    }

    private void OnRaised(object? sender, TArgs args)
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                _deliveries.Add(new EventDelivery<TArgs>(sender, args));
            }
        }
    }

    private EventDelivery<TArgs>[] Snapshot()
    {
        lock (_gate)
        {
            return _deliveries.ToArray();
        }
    }

    private static TArgs[] ArgsOf(EventDelivery<TArgs>[] deliveries) =>
        Array.ConvertAll(deliveries, delivery => delivery.Args);

    private static VerifyException Failure(string kind, string expression, string message, EventDelivery<TArgs>[] deliveries, string? file, int line)
    {
        string? listed = null;
        if (deliveries.Length > 0)
        {
            var text = new StringBuilder();
            for (var index = 0; index < deliveries.Length && index < MaxListedRaises; index++)
            {
                text.Append(index == 0 ? "  " : "\n    ").Append(Describe(index, deliveries[index]));
            }

            if (deliveries.Length > MaxListedRaises)
            {
                text.Append("\n    …");
            }

            listed = text.ToString();
        }

        return new VerifyException(VerifyFailure.Compose(kind, expression, message, listed, null, VerifyFailure.FileName(file), line));
    }

    private static string Describe(int index, EventDelivery<TArgs> delivery)
    {
        var text = "[" + index.ToString(CultureInfo.InvariantCulture) + "] " + Format(delivery.Args);
        return delivery.Sender is null ? text : text + " from " + Format(delivery.Sender);
    }

    /// <summary>
    /// The value as a failure shows it. <see cref="PropertyChangedEventArgs"/> shows its property
    /// name. A value whose type has no <c>ToString</c> of its own shows its type name without the namespace.
    /// </summary>
    private static string Format(object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case PropertyChangedEventArgs changed:
                return VerifyFailure.TypeName(value.GetType()) + " { PropertyName = " + VerifyFailureBuilder.Format(changed.PropertyName) + " }";
        }

        var text = VerifyFailureBuilder.Format(value);
        var type = value.GetType();
        return text == type.ToString() ? VerifyFailure.TypeName(type) : text;
    }

    private static string Raises(int count) =>
        count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " raise" : " raises");
}
