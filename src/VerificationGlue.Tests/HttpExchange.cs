using System;
using System.Collections.Generic;
using System.Net.Http;

namespace VerificationGlue.Tests;

/// <summary>
/// A test container whose <see cref="HttpClient"/> records each request it sends. The failure record of a
/// failed test lists them in its <c>http</c> section. The record reads the bodies only when the test failed.
/// </summary>
public interface IRecordsHttpExchanges
{
    /// <summary>The requests the container's client sent, in the order they were sent.</summary>
    IReadOnlyList<HttpExchange> HttpExchanges { get; }
}

/// <summary>One request that a test's <see cref="HttpClient"/> sent, and its response or the exception it threw.</summary>
/// <param name="request">The request.</param>
public sealed class HttpExchange(HttpRequestMessage request)
{
    /// <summary>The request.</summary>
    public HttpRequestMessage Request { get; } = request;

    /// <summary>The response, or null when the request threw or has not returned.</summary>
    public HttpResponseMessage? Response { get; set; }

    /// <summary>The exception that sending the request threw, or null.</summary>
    public Exception? Exception { get; set; }
}
