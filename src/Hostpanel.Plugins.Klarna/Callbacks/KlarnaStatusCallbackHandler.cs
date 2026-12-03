using System.Net;
using System.Text.Json;
using Hostpanel.Plugins.Klarna.Api;
using Hostpanel.Plugins.Klarna.Api.Wire;
using Hostpanel.Plugins.Klarna.Payments;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Microsoft.Extensions.Logging;

namespace Hostpanel.Plugins.Klarna.Callbacks;

/// <summary>
/// Answers Klarna's Hosted Payment Page status callback. Klarna does not sign it, so it is only a hint: the handler
/// checks the one-time token of the session and that the session in the body is the one the token was issued for, and
/// then asks the host to read the order, which runs <c>GetStatusAsync</c> against the Klarna API. Nothing in the body is
/// ever used to mark a payment paid. A repeated event is acknowledged without asking again.
/// </summary>
internal sealed class KlarnaStatusCallbackHandler
{
    /// <summary>The longest event id accepted.</summary>
    private const int MaxEventIdLength = 255;

    /// <summary>The media type of the acknowledgement.</summary>
    private const string PlainText = "text/plain; charset=utf-8";

    /// <summary>The problem code of a callback whose token, order or session does not check out.</summary>
    private const string RejectedCode = "callback_rejected";

    /// <summary>The problem code of a body that cannot be read.</summary>
    private const string InvalidBodyCode = "callback_invalid";

    /// <summary>The problem code of a route this plugin does not serve.</summary>
    private const string UnknownRouteCode = "route_not_found";

    /// <summary>The payment records the token and session are checked against.</summary>
    private readonly KlarnaPaymentRecords _records;

    /// <summary>Where refused callbacks are noted, without their values.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="KlarnaStatusCallbackHandler"/> class.</summary>
    /// <param name="records">The payment records.</param>
    /// <param name="logger">The plugin's logger.</param>
    public KlarnaStatusCallbackHandler(KlarnaPaymentRecords records, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(logger);

        _records = records;
        _logger = logger;
    }

    /// <summary>Answers one call routed to the plugin.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post
            || !string.Equals(call.Route, KlarnaSessionFactory.StatusCallbackRoute, StringComparison.Ordinal))
        {
            return PluginReply.Problem((int)HttpStatusCode.NotFound, UnknownRouteCode);
        }

        var record = await _records.FindByOrderHashAsync(Single(call, KlarnaSessionFactory.OrderQueryName), ct);
        var token = Single(call, KlarnaSessionFactory.TokenQueryName);
        if (record?.CallbackTokenHash is null || !KlarnaCallbackToken.IsWellFormed(token) || token is null
            || !KlarnaHash.Matches(token, record.CallbackTokenHash))
        {
            _logger.LogWarning("Klarna status callback refused: unknown order or wrong token");
            return PluginReply.Problem((int)HttpStatusCode.Forbidden, RejectedCode);
        }

        var body = ReadBody(call.Body);
        if (body?.Session?.SessionId is null || string.IsNullOrWhiteSpace(body.EventId) || body.EventId.Length > MaxEventIdLength)
        {
            return PluginReply.Problem((int)HttpStatusCode.BadRequest, InvalidBodyCode);
        }

        if (!string.Equals(body.Session.SessionId, record.HppSessionId, StringComparison.Ordinal))
        {
            // A valid token for another session: someone replays one session's token against another.
            _logger.LogWarning("Klarna status callback refused: the session does not match the order");
            return PluginReply.Problem((int)HttpStatusCode.Forbidden, RejectedCode);
        }

        if (await _records.MarkEventOnceAsync(body.EventId, ct) && call.Host is IPluginHostPaymentApi payments)
        {
            try
            {
                await payments.RequestOrderReadAsync(record.HppSessionId, ct);
            }
            catch
            {
                // The read was not requested: forget the event so Klarna's retry of this callback is not swallowed as a repeat.
                await _records.ForgetEventAsync(body.EventId, CancellationToken.None);
                throw;
            }
        }

        return PluginReply.Raw((int)HttpStatusCode.OK, ReadOnlyMemory<byte>.Empty, PlainText);
    }

    /// <summary>Reads the one value of a query parameter.</summary>
    /// <param name="call">The call.</param>
    /// <param name="name">The parameter name.</param>
    /// <returns>The value, or <see langword="null"/> when it is missing or repeated.</returns>
    private static string? Single(PluginCall call, string name)
    {
        return call.Query.TryGetValue(name, out var values) && values.Count == 1 ? values[0] : null;
    }

    /// <summary>Reads the callback body.</summary>
    /// <param name="body">The bytes the host passed, already within its size cap.</param>
    /// <returns>The body, or <see langword="null"/> when it is not valid JSON of the expected shape.</returns>
    private static KlarnaStatusCallbackBody? ReadBody(ReadOnlyMemory<byte> body)
    {
        if (body.IsEmpty)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<KlarnaStatusCallbackBody>(body.Span, KlarnaJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
