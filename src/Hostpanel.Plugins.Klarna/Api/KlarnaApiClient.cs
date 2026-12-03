using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hostpanel.Plugins.Klarna.Api.Wire;
using Hostpanel.Plugins.Klarna.Configuration;
using Hostpanel.Sdk.Plugins.Http;

namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>
/// The Klarna REST calls this plugin makes, and nothing else. Every call goes to the one origin chosen from the settings,
/// carries the account's basic credentials only there, does not follow a redirect, checks where the answer came from and
/// reads the body within a size and time limit. Endpoints and fields follow the Klarna Payments, Hosted Payment Page and
/// Order Management API references.
/// </summary>
internal sealed class KlarnaApiClient
{
    /// <summary>The most bytes of an answer read; Klarna answers are a few kilobytes.</summary>
    private const int MaxBodyBytes = 256 * 1024;

    /// <summary>The longest id accepted in a path segment.</summary>
    private const int MaxIdLength = 255;

    /// <summary>The header Klarna reads the idempotency key of a write from.</summary>
    private const string IdempotencyHeader = "Klarna-Idempotency-Key";

    /// <summary>The header of a created refund that carries its id.</summary>
    private const string RefundIdHeader = "Refund-Id";

    /// <summary>The user agent sent with every call; it names no installation.</summary>
    private const string UserAgent = "Hostpanel-Klarna-Plugin/1.0";

    /// <summary>The deadline of one request, and again of reading its body.</summary>
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Hands out the host's HTTP client for this plugin.</summary>
    private readonly IHttpClientFactory _clients;

    /// <summary>The Klarna origin every call goes to, with a trailing slash.</summary>
    private readonly Uri _origin;

    /// <summary>The precomputed basic authorization header value.</summary>
    private readonly AuthenticationHeaderValue _authorization;

    /// <summary>Sends with deadlines and reads bounded bodies.</summary>
    private readonly PluginHttp _http;

    /// <summary>Initializes a new instance of the <see cref="KlarnaApiClient"/> class.</summary>
    /// <param name="clients">Hands out the host's HTTP client named after the plugin id.</param>
    /// <param name="origin">The Klarna origin, with a trailing slash.</param>
    /// <param name="settings">The account settings with the credentials.</param>
    /// <param name="timeProvider">The clock of the deadlines.</param>
    public KlarnaApiClient(IHttpClientFactory clients, Uri origin, KlarnaSettings settings, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _clients = clients;
        _origin = origin;
        _http = new PluginHttp(timeProvider);
        var credential = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.Username}:{settings.Password}"));
        _authorization = new AuthenticationHeaderValue("Basic", credential);
    }

    /// <summary>Builds the absolute address of a Klarna Payments session, as the Hosted Payment Page expects it.</summary>
    /// <param name="sessionId">The Klarna Payments session id.</param>
    /// <returns>The address <c>{origin}payments/v1/sessions/{id}</c>.</returns>
    public string PaymentSessionAddress(string sessionId)
    {
        return new Uri(_origin, "payments/v1/sessions/" + Segment(sessionId)).AbsoluteUri;
    }

    /// <summary>Creates a Klarna Payments session (<c>POST /payments/v1/sessions</c>).</summary>
    /// <param name="body">The session.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created session id.</returns>
    /// <exception cref="KlarnaApiException">Klarna refused the session or answered without an id.</exception>
    public async Task<string> CreatePaymentSessionAsync(KlarnaPaymentSessionCreate body, CancellationToken ct)
    {
        const string Operation = "create payment session";
        var response = await SendAsync(HttpMethod.Post, "payments/v1/sessions", body, null, ct);
        var created = ReadSuccess<KlarnaPaymentSessionCreated>(response, Operation);
        return RequireId(created.SessionId, Operation);
    }

    /// <summary>Creates a Hosted Payment Page session (<c>POST /hpp/v1/sessions</c>).</summary>
    /// <param name="body">The session.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created session with its id and redirect address.</returns>
    /// <exception cref="KlarnaApiException">Klarna refused the session or answered without an id or address.</exception>
    public async Task<KlarnaHostedPage> CreateHppSessionAsync(KlarnaHppSessionCreate body, CancellationToken ct)
    {
        const string Operation = "create hosted payment page session";
        var response = await SendAsync(HttpMethod.Post, "hpp/v1/sessions", body, null, ct);
        var created = ReadSuccess<KlarnaHppSessionCreated>(response, Operation);
        var sessionId = RequireId(created.SessionId, Operation);
        if (created.RedirectUrl is not { } redirect || !KlarnaAddress.IsHttps(redirect))
        {
            // The host sends the payer there, so only a plain https address is passed on.
            throw new KlarnaApiException(Operation, null, null, null);
        }

        return new KlarnaHostedPage(sessionId, redirect);
    }

    /// <summary>Reads a Hosted Payment Page session (<c>GET /hpp/v1/sessions/{id}</c>).</summary>
    /// <param name="sessionId">The session id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or <see langword="null"/> when Klarna does not know it (404).</returns>
    /// <exception cref="KlarnaApiException">Klarna answered with another failure or an unreadable body.</exception>
    public async Task<KlarnaHppSession?> GetHppSessionAsync(string sessionId, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Get, "hpp/v1/sessions/" + Segment(sessionId), null, null, ct);
        return response.Status == HttpStatusCode.NotFound
            ? null
            : ReadSuccess<KlarnaHppSession>(response, "read hosted payment page session");
    }

    /// <summary>Disables a Hosted Payment Page session (<c>DELETE /hpp/v1/sessions/{id}</c>).</summary>
    /// <param name="sessionId">The session id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="false"/> when Klarna does not know the session (404); <see langword="true"/> otherwise.</returns>
    /// <exception cref="KlarnaApiException">Klarna refused to disable the session.</exception>
    public async Task<bool> DisableHppSessionAsync(string sessionId, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Delete, "hpp/v1/sessions/" + Segment(sessionId), null, null, ct);
        if (response.Status == HttpStatusCode.NotFound)
        {
            return false;
        }

        EnsureSuccess(response, "disable hosted payment page session");
        return true;
    }

    /// <summary>Reads an order (<c>GET /ordermanagement/v1/orders/{id}</c>).</summary>
    /// <param name="orderId">The Klarna order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or <see langword="null"/> when Klarna does not know it (404).</returns>
    /// <exception cref="KlarnaApiException">Klarna answered with another failure or an unreadable body.</exception>
    public async Task<KlarnaOrder?> GetOrderAsync(string orderId, CancellationToken ct)
    {
        var response = await SendAsync(HttpMethod.Get, "ordermanagement/v1/orders/" + Segment(orderId), null, null, ct);
        return response.Status == HttpStatusCode.NotFound ? null : ReadSuccess<KlarnaOrder>(response, "read order");
    }

    /// <summary>Refunds part or all of a captured order (<c>POST /ordermanagement/v1/orders/{id}/refunds</c>).</summary>
    /// <param name="orderId">The Klarna order id.</param>
    /// <param name="body">The refund.</param>
    /// <param name="idempotencyKey">The key Klarna de-duplicates a retried refund by.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The <c>Refund-Id</c> header of the created refund, or <see langword="null"/> when Klarna sent none.</returns>
    /// <exception cref="KlarnaApiException">Klarna refused the refund.</exception>
    public async Task<string?> CreateRefundAsync(string orderId, KlarnaRefundCreate body, string idempotencyKey, CancellationToken ct)
    {
        var path = "ordermanagement/v1/orders/" + Segment(orderId) + "/refunds";
        var response = await SendAsync(HttpMethod.Post, path, body, idempotencyKey, ct);
        EnsureSuccess(response, "refund order");
        return response.RefundId;
    }

    /// <summary>Checks an id that goes into a path and escapes it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The escaped segment.</returns>
    /// <exception cref="ArgumentException">The id is empty, too long or holds a control character.</exception>
    private static string Segment(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > MaxIdLength || id.Any(char.IsControl))
        {
            throw new ArgumentException("The Klarna id is not valid.", nameof(id));
        }

        return Uri.EscapeDataString(id);
    }

    /// <summary>Checks that an answer carried an id.</summary>
    /// <param name="id">The id Klarna answered.</param>
    /// <param name="operation">The call, for the failure.</param>
    /// <returns>The id.</returns>
    /// <exception cref="KlarnaApiException">The id is missing or too long.</exception>
    private static string RequireId(string? id, string operation)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > MaxIdLength || id.Any(char.IsControl))
        {
            throw new KlarnaApiException(operation, null, null, null);
        }

        return id;
    }

    /// <summary>Throws for an answer that is not a success.</summary>
    /// <param name="response">The answer.</param>
    /// <param name="operation">The call, for the failure.</param>
    /// <exception cref="KlarnaApiException">The status is not 2xx.</exception>
    private static void EnsureSuccess(KlarnaResponse response, string operation)
    {
        if (response.IsSuccess)
        {
            return;
        }

        KlarnaErrorMessage? error = null;
        try
        {
            error = response.Body.Length == 0 ? null : JsonSerializer.Deserialize<KlarnaErrorMessage>(response.Body, KlarnaJson.Options);
        }
        catch (JsonException)
        {
            // An error body that is not JSON still fails the call; only its codes would have been kept.
        }

        throw new KlarnaApiException(operation, response.Status, error?.ErrorCode, error?.CorrelationId);
    }

    /// <summary>Reads the body of a successful answer.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="response">The answer.</param>
    /// <param name="operation">The call, for the failure.</param>
    /// <returns>The body.</returns>
    /// <exception cref="KlarnaApiException">The status is not 2xx or the body cannot be read.</exception>
    private static T ReadSuccess<T>(KlarnaResponse response, string operation)
        where T : class
    {
        EnsureSuccess(response, operation);
        try
        {
            return JsonSerializer.Deserialize<T>(response.Body, KlarnaJson.Options)
                ?? throw new KlarnaApiException(operation, null, null, null);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so it is not carried on.
            throw new KlarnaApiException(operation, null, null, null);
        }
    }

    /// <summary>Sends one call and reads its answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path relative to the origin, already escaped.</param>
    /// <param name="body">The JSON body, or <see langword="null"/>.</param>
    /// <param name="idempotencyKey">The idempotency key, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="PluginHttpException">The call could not be made, timed out, was too large or came from elsewhere.</exception>
    private async Task<KlarnaResponse> SendAsync(HttpMethod method, string path, object? body, string? idempotencyKey, CancellationToken ct)
    {
        var address = new Uri(_origin, path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Authorization = _authorization;
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd(UserAgent);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyHeader, idempotencyKey);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: KlarnaJson.Options);
        }

        using var client = _clients.CreateClient(KlarnaSettingKeys.PluginId);
        using var response = await _http.SendAsync(client, request, CallTimeout, ct);
        PluginHttp.EnsureFinalHost(response, _origin);
        var bytes = await _http.ReadBoundedAsync(response, MaxBodyBytes, CallTimeout, ct);
        var refundId = response.Headers.TryGetValues(RefundIdHeader, out var values) ? values.FirstOrDefault() : null;
        return new KlarnaResponse(response.StatusCode, bytes, refundId);
    }
}
