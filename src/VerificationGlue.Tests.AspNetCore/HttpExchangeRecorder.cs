using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Adds one <see cref="HttpExchange"/> for each request the client sends, before it sends it. It reads no
/// body, so a test that passes pays one list entry for each request. The failure record reads the bodies.
/// </summary>
internal sealed class HttpExchangeRecorder : DelegatingHandler
{
    private readonly List<HttpExchange> _exchanges = [];

    /// <summary>A copy of the exchanges, in the order the requests were sent.</summary>
    public IReadOnlyList<HttpExchange> Exchanges
    {
        get
        {
            lock (_exchanges)
            {
                return _exchanges.ToArray();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var exchange = new HttpExchange(request);
        lock (_exchanges)
        {
            _exchanges.Add(exchange);
        }

        try
        {
            return exchange.Response = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception thrown)
        {
            exchange.Exception = thrown;
            throw;
        }
    }
}
