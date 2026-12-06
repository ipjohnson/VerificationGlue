using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Answers the calls that the app sends through the clients of its <see cref="IHttpClientFactory"/>, for one
/// test, and records them. A test takes it as a parameter, and the app's calls then reach it and not the
/// network. A call that no setup matches throws <see cref="InvalidOperationException"/> to the app, and the
/// test fails when it ends with the method and the URL of each such call.
/// </summary>
public sealed class OutboundHttp
{
    private readonly string _appName;
    private readonly List<OutboundSetup> _setups = [];
    private readonly List<OutboundRequest> _requests = [];

    internal OutboundHttp(string appName, bool appStarted)
    {
        _appName = appName;
        AppStarted = appStarted;
    }

    /// <summary>A copy of the calls the app sent, in the order they arrived, whether a setup matched them or not.</summary>
    public IReadOnlyList<OutboundRequest> Requests
    {
        get
        {
            lock (_requests)
            {
                return _requests.ToArray();
            }
        }
    }

    /// <summary>False until the app has started. A call before then was sent while the app started.</summary>
    internal bool AppStarted { get; set; }

    /// <summary>Starts a setup for GET calls to <paramref name="url"/>.</summary>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Get(string url) => Send(HttpMethod.Get, url);

    /// <summary>Starts a setup for POST calls to <paramref name="url"/>.</summary>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Post(string url) => Send(HttpMethod.Post, url);

    /// <summary>Starts a setup for PUT calls to <paramref name="url"/>.</summary>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Put(string url) => Send(HttpMethod.Put, url);

    /// <summary>Starts a setup for PATCH calls to <paramref name="url"/>.</summary>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Patch(string url) => Send(HttpMethod.Patch, url);

    /// <summary>Starts a setup for DELETE calls to <paramref name="url"/>.</summary>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Delete(string url) => Send(HttpMethod.Delete, url);

    /// <summary>Starts a setup for calls with <paramref name="method"/> to <paramref name="url"/>.</summary>
    /// <param name="method">The method of the call.</param>
    /// <param name="url">An absolute URL, or a path that starts with <c>/</c> and matches on any host. <c>*</c> matches any text within one path segment.</param>
    public OutboundSetup Send(HttpMethod method, string url)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(url);
        return Add(new OutboundSetup(method, OutboundUrl.Parse(url)));
    }

    /// <summary>Starts a setup that matches every call.</summary>
    public OutboundSetup AnyRequest() => Add(new OutboundSetup(null, null));

    private OutboundSetup Add(OutboundSetup setup)
    {
        lock (_setups)
        {
            _setups.Add(setup);
        }

        return setup;
    }

    /// <summary>
    /// Records the call and answers it with the last setup that matches it. The body is read first, because
    /// the app may dispose the request after the call and a streamed content can be read once.
    /// </summary>
    internal async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string clientName, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var record = new OutboundRequest(request, clientName, body, whileAppStarted: !AppStarted);
        lock (_requests)
        {
            _requests.Add(record);
        }

        OutboundSetup[] setups;
        lock (_setups)
        {
            setups = [.. _setups];
        }

        var setup = Array.FindLast(setups, candidate => candidate.Matches(record));
        if (setup is null)
        {
            record.HasNoSetup = true;
            throw new InvalidOperationException($"No setup of OutboundHttp matches {record.Describe()}.");
        }

        record.Matched = true;
        var response = setup.Respond(record, request);
        record.StatusCode = response.StatusCode;
        return response;
    }

    /// <summary>The failure that lists each call that no setup matched, with the setups, or null.</summary>
    internal InvalidOperationException? CheckAtTestEnd()
    {
        OutboundRequest[] unmatched;
        lock (_requests)
        {
            unmatched = [.. _requests.Where(request => request.HasNoSetup)];
        }

        if (unmatched.Length == 0)
        {
            return null;
        }

        OutboundSetup[] setups;
        lock (_setups)
        {
            setups = [.. _setups];
        }

        var message = new StringBuilder()
            .Append(_appName).Append(" sent ").Append(unmatched.Length).Append(unmatched.Length == 1 ? " request" : " requests")
            .Append(" that no setup of OutboundHttp matches:");
        foreach (var request in unmatched)
        {
            message.Append("\n  ").Append(request.Describe());
        }

        if (setups.Length == 0)
        {
            message.Append("\nThe test made no setup.");
        }
        else
        {
            message.Append("\nThe setups are:");
            foreach (var setup in setups)
            {
                message.Append("\n  ").Append(setup.Describe());
            }
        }

        return new InvalidOperationException(message.ToString());
    }
}

/// <summary>
/// One setup of <see cref="OutboundHttp"/>: the calls it matches and the responses it gives. Calls take the
/// responses in order, and the last one repeats. A setup with no response answers <c>200 OK</c> with no body.
/// When several setups match a call, the last one the test added wins.
/// </summary>
public sealed class OutboundSetup
{
    private static readonly Func<OutboundRequest, HttpRequestMessage, HttpResponseMessage> s_ok =
        static (_, request) => new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request };

    private readonly HttpMethod? _method;
    private readonly OutboundUrl? _url;
    private readonly List<(string Text, Func<OutboundRequest, bool> Predicate)> _conditions = [];
    private readonly List<Func<OutboundRequest, HttpRequestMessage, HttpResponseMessage>> _responses = [];
    private string? _client;
    private int _calls;

    internal OutboundSetup(HttpMethod? method, OutboundUrl? url)
    {
        _method = method;
        _url = url;
    }

    /// <summary>Matches only the calls of the client with this name in the factory.</summary>
    /// <param name="name">The client's name, as <c>AddHttpClient(name)</c> registers it.</param>
    public OutboundSetup ForClient(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _client = name;
        return this;
    }

    /// <summary>
    /// Matches only the calls of the typed client <typeparamref name="TClient"/>, whose name is the name of
    /// the type without its namespace, as <c>AddHttpClient&lt;TClient&gt;()</c> names it.
    /// </summary>
    /// <typeparam name="TClient">The typed client.</typeparam>
    public OutboundSetup ForClient<TClient>() => ForClient(typeof(TClient).Name);

    /// <summary>Matches only the calls whose request or content has the header with this value.</summary>
    /// <param name="name">The header's name, without case.</param>
    /// <param name="value">One value of the header, or all of its values joined with <c>", "</c>.</param>
    public OutboundSetup WithHeader(string name, string value) =>
        Where($"the header {name}: {value}", request =>
            request.Headers.TryGetValue(name, out var values) && (values.Contains(value) || string.Join(", ", values) == value));

    /// <summary>Matches only the calls whose body is this text.</summary>
    /// <param name="text">The body, read with the charset of its content type or UTF-8.</param>
    public OutboundSetup WithBody(string text) => Where($"the body {text}", request => request.Text == text);

    /// <summary>Matches only the calls whose body reads as <typeparamref name="T"/> and for which <paramref name="predicate"/> returns true.</summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <param name="predicate">The condition on the body.</param>
    [RequiresUnreferencedCode(OutboundJson.Reflection)]
    [RequiresDynamicCode(OutboundJson.Reflection)]
    public OutboundSetup WithJson<T>(Func<T, bool> predicate) => WithJson(OutboundJson.TypeInfo<T>(), predicate);

    /// <summary>Matches only the calls whose body reads as <typeparamref name="T"/> and for which <paramref name="predicate"/> returns true.</summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <param name="typeInfo">The metadata of <typeparamref name="T"/>, such as from a <c>JsonSerializerContext</c>.</param>
    /// <param name="predicate">The condition on the body.</param>
    public OutboundSetup WithJson<T>(JsonTypeInfo<T> typeInfo, Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        ArgumentNullException.ThrowIfNull(predicate);
        return Where($"a JSON body of {typeof(T).Name}", request => request.TryJson(typeInfo, out var value) && predicate(value));
    }

    /// <summary>Matches only the calls for which <paramref name="predicate"/> returns true.</summary>
    /// <param name="predicate">The condition on the record of the call.</param>
    public OutboundSetup When(Func<OutboundRequest, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Where("a condition", predicate);
    }

    /// <summary>Answers with <paramref name="status"/> and no body.</summary>
    /// <param name="status">The status of the response.</param>
    public OutboundSetup Returns(HttpStatusCode status) =>
        Respond((_, request) => new HttpResponseMessage(status) { RequestMessage = request });

    /// <summary>Answers with <paramref name="status"/> and <paramref name="content"/> as text.</summary>
    /// <param name="status">The status of the response.</param>
    /// <param name="content">The body.</param>
    /// <param name="mediaType">The media type of the body. Its charset is UTF-8.</param>
    public OutboundSetup Returns(HttpStatusCode status, string content, string mediaType = "text/plain")
    {
        ArgumentNullException.ThrowIfNull(content);
        return Respond((_, request) => new HttpResponseMessage(status)
        {
            RequestMessage = request,
            Content = new StringContent(content, Encoding.UTF8, mediaType),
        });
    }

    /// <summary>Answers with <paramref name="value"/> as JSON, with the options of <see cref="JsonSerializerDefaults.Web"/>.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value of the body.</param>
    /// <param name="status">The status of the response.</param>
    [RequiresUnreferencedCode(OutboundJson.Reflection)]
    [RequiresDynamicCode(OutboundJson.Reflection)]
    public OutboundSetup ReturnsJson<T>(T value, HttpStatusCode status = HttpStatusCode.OK) =>
        ReturnsJson(value, OutboundJson.TypeInfo<T>(), status);

    /// <summary>Answers with <paramref name="value"/> as JSON.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value of the body.</param>
    /// <param name="typeInfo">The metadata of <typeparamref name="T"/>, such as from a <c>JsonSerializerContext</c>.</param>
    /// <param name="status">The status of the response.</param>
    public OutboundSetup ReturnsJson<T>(T value, JsonTypeInfo<T> typeInfo, HttpStatusCode status = HttpStatusCode.OK)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        var json = JsonSerializer.SerializeToUtf8Bytes(value, typeInfo);
        return Respond((_, request) =>
        {
            var content = new ByteArrayContent(json);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            return new HttpResponseMessage(status) { RequestMessage = request, Content = content };
        });
    }

    /// <summary>Answers each call with the message that <paramref name="respond"/> creates for it.</summary>
    /// <param name="respond">Creates a new response for the record of a call.</param>
    public OutboundSetup Returns(Func<OutboundRequest, HttpResponseMessage> respond)
    {
        ArgumentNullException.ThrowIfNull(respond);
        return Respond((record, request) =>
        {
            var response = respond(record);
            response.RequestMessage ??= request;
            return response;
        });
    }

    /// <summary>Makes the call throw <paramref name="exception"/>, as when the network fails.</summary>
    /// <param name="exception">The exception, such as an <see cref="HttpRequestException"/>.</param>
    public OutboundSetup Throws(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Respond((_, _) => throw exception);
    }

    internal bool Matches(OutboundRequest request)
    {
        if ((_method is not null && _method != request.Method)
            || (_url is not null && !_url.Matches(request.Uri))
            || (_client is not null && _client != request.ClientName))
        {
            return false;
        }

        (string Text, Func<OutboundRequest, bool> Predicate)[] conditions;
        lock (_conditions)
        {
            conditions = [.. _conditions];
        }

        return conditions.All(condition => condition.Predicate(request));
    }

    internal HttpResponseMessage Respond(OutboundRequest record, HttpRequestMessage request)
    {
        Func<OutboundRequest, HttpRequestMessage, HttpResponseMessage> respond;
        lock (_responses)
        {
            respond = _responses.Count == 0 ? s_ok : _responses[Math.Min(_calls, _responses.Count - 1)];
            _calls++;
        }

        return respond(record, request);
    }

    /// <summary>The method, the URL, the client and the conditions, as a failure lists the setup.</summary>
    internal string Describe()
    {
        var text = new StringBuilder();
        if (_method is null && _url is null)
        {
            text.Append("any request");
        }
        else
        {
            text.Append(_method?.Method ?? "any method").Append(' ').Append(_url?.Text ?? "any URL");
        }

        if (_client is not null)
        {
            text.Append(" from the client ").Append(_client);
        }

        lock (_conditions)
        {
            foreach (var condition in _conditions)
            {
                text.Append(" with ").Append(condition.Text);
            }
        }

        return text.ToString();
    }

    private OutboundSetup Where(string text, Func<OutboundRequest, bool> predicate)
    {
        lock (_conditions)
        {
            _conditions.Add((text, predicate));
        }

        return this;
    }

    private OutboundSetup Respond(Func<OutboundRequest, HttpRequestMessage, HttpResponseMessage> respond)
    {
        lock (_responses)
        {
            _responses.Add(respond);
        }

        return this;
    }
}

/// <summary>
/// One call that the app sent to <see cref="OutboundHttp"/>. It holds a copy of the request's headers and
/// body, read when the call arrived, so the app may dispose the request.
/// </summary>
public sealed class OutboundRequest
{
    private readonly string? _charset;

    internal OutboundRequest(HttpRequestMessage request, string clientName, byte[] body, bool whileAppStarted)
    {
        Method = request.Method;
        Uri = request.RequestUri!;
        ClientName = clientName;
        Body = body;
        WhileAppStarted = whileAppStarted;
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
        {
            headers[header.Key] = header.Value.ToArray();
        }

        if (request.Content is { } content)
        {
            foreach (var header in content.Headers)
            {
                headers[header.Key] = header.Value.ToArray();
            }

            _charset = content.Headers.ContentType?.CharSet;
        }

        Headers = headers;
    }

    /// <summary>The method.</summary>
    public HttpMethod Method { get; }

    /// <summary>The absolute URL, after the client's <see cref="HttpClient.BaseAddress"/>.</summary>
    public Uri Uri { get; }

    /// <summary>The name of the client in the factory. A typed client's name is the name of its type without the namespace.</summary>
    public string ClientName { get; }

    /// <summary>The headers of the request and of its content, by name without case.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Headers { get; }

    /// <summary>The bytes of the content, or an empty array when the request had none.</summary>
    public byte[] Body { get; }

    /// <summary>The body read with the charset of its content type, or UTF-8.</summary>
    public string Text => Charset(_charset).GetString(Body);

    /// <summary>The status that the setup answered, or null when no setup matched or the call threw.</summary>
    public HttpStatusCode? StatusCode { get; internal set; }

    /// <summary>Whether a setup matched the call.</summary>
    public bool Matched { get; internal set; }

    /// <summary>True when no setup matched, so the test fails. False while the call is matched.</summary>
    internal bool HasNoSetup { get; set; }

    internal bool WhileAppStarted { get; }

    /// <summary>The body read as <typeparamref name="T"/>, with the options of <see cref="JsonSerializerDefaults.Web"/>.</summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    [RequiresUnreferencedCode(OutboundJson.Reflection)]
    [RequiresDynamicCode(OutboundJson.Reflection)]
    public T? Json<T>() => Json(OutboundJson.TypeInfo<T>());

    /// <summary>The body read as <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <param name="typeInfo">The metadata of <typeparamref name="T"/>, such as from a <c>JsonSerializerContext</c>.</param>
    public T? Json<T>(JsonTypeInfo<T> typeInfo) => JsonSerializer.Deserialize(Body, typeInfo);

    /// <summary>The method and the URL.</summary>
    public override string ToString() => $"{Method} {Uri}";

    internal bool TryJson<T>(JsonTypeInfo<T> typeInfo, [MaybeNullWhen(false)] out T value)
    {
        try
        {
            value = JsonSerializer.Deserialize(Body, typeInfo);
            return value is not null;
        }
        catch (JsonException)
        {
            value = default;
            return false;
        }
    }

    /// <summary>The method, the URL and the client, as a failure lists the call.</summary>
    internal string Describe() =>
        $"{Method} {Uri} from {(ClientName.Length == 0 ? "the default client" : "the client " + ClientName)}{(WhileAppStarted ? " while the app started" : "")}";

    private static Encoding Charset(string? charset)
    {
        if (charset is null)
        {
            return Encoding.UTF8;
        }

        try
        {
            return Encoding.GetEncoding(charset.Trim('"'));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }
}

/// <summary>The options of the JSON members that take no <see cref="JsonTypeInfo{T}"/>.</summary>
internal static class OutboundJson
{
    public const string Reflection = "Reads and writes JSON with reflection. Under Native AOT, pass the JsonTypeInfo<T> of a JsonSerializerContext.";

    private static JsonSerializerOptions? s_options;

    [RequiresUnreferencedCode(Reflection)]
    [RequiresDynamicCode(Reflection)]
    public static JsonTypeInfo<T> TypeInfo<T>()
    {
        var options = s_options;
        if (options is null)
        {
            options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
            options.MakeReadOnly();
            s_options = options;
        }

        return (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
    }
}

/// <summary>
/// The URL of a setup. An absolute URL matches the scheme, the host, the port and the path. A path that
/// starts with <c>/</c> matches on any host. <c>*</c> matches any text within one path segment. Each
/// parameter of the setup's query must be in the call's query with the same value.
/// </summary>
internal sealed class OutboundUrl
{
    private readonly string? _scheme;
    private readonly string? _host;
    private readonly int _port;
    private readonly string[] _segments;
    private readonly KeyValuePair<string, string>[] _query;

    private OutboundUrl(string text, string? scheme, string? host, int port, string pathAndQuery)
    {
        Text = text;
        _scheme = scheme;
        _host = host;
        _port = port;
        var mark = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        _segments = (mark < 0 ? pathAndQuery : pathAndQuery[..mark]).Split('/');
        _query = mark < 0 ? [] : Query(pathAndQuery[mark..]);
    }

    /// <summary>The URL as the test wrote it.</summary>
    public string Text { get; }

    public static OutboundUrl Parse(string url)
    {
        if (url.StartsWith('/'))
        {
            return new OutboundUrl(url, null, null, 0, new Uri(new Uri("http://localhost"), url).PathAndQuery);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException($"The URL '{url}' is not absolute and does not start with /.", nameof(url));
        }

        return new OutboundUrl(url, uri.Scheme, uri.Host, uri.Port, uri.PathAndQuery);
    }

    public bool Matches(Uri uri)
    {
        if (!uri.IsAbsoluteUri)
        {
            return false;
        }

        if (_host is not null
            && (!string.Equals(uri.Scheme, _scheme, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(uri.Host, _host, StringComparison.OrdinalIgnoreCase)
                || uri.Port != _port))
        {
            return false;
        }

        var segments = uri.AbsolutePath.Split('/');
        if (segments.Length != _segments.Length)
        {
            return false;
        }

        for (var i = 0; i < segments.Length; i++)
        {
            if (!Wildcard(_segments[i], segments[i]))
            {
                return false;
            }
        }

        if (_query.Length == 0)
        {
            return true;
        }

        var query = Query(uri.Query);
        return _query.All(query.Contains);
    }

    private static bool Wildcard(string pattern, string text)
    {
        if (!pattern.Contains('*', StringComparison.Ordinal))
        {
            return pattern == text;
        }

        var parts = pattern.Split('*');
        if (!text.StartsWith(parts[0], StringComparison.Ordinal))
        {
            return false;
        }

        var at = parts[0].Length;
        for (var i = 1; i < parts.Length - 1; i++)
        {
            var found = text.IndexOf(parts[i], at, StringComparison.Ordinal);
            if (found < 0)
            {
                return false;
            }

            at = found + parts[i].Length;
        }

        return text.Length - at >= parts[^1].Length && text.EndsWith(parts[^1], StringComparison.Ordinal);
    }

    private static KeyValuePair<string, string>[] Query(string query) =>
        [.. query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair =>
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            return equals < 0
                ? new KeyValuePair<string, string>(Unescape(pair), "")
                : new KeyValuePair<string, string>(Unescape(pair[..equals]), Unescape(pair[(equals + 1)..]));
        })];

    private static string Unescape(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));
}
