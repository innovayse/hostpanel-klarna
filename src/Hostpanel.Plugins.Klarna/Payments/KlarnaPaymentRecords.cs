using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// Keeps <see cref="KlarnaPaymentRecord"/> values in the plugin wide store the host gives the plugin: one key by Hosted
/// Payment Page session id and one by order number, both hashed so any id fits the store's key rules. Records expire
/// after <see cref="TimeToLive"/> when the store supports expiry, so the store stays within its key quota.
/// </summary>
internal sealed class KlarnaPaymentRecords
{
    /// <summary>The prefix of a record by session.</summary>
    private const string SessionPrefix = "hpp:";

    /// <summary>The prefix of the session id by order number.</summary>
    private const string OrderPrefix = "ord:";

    /// <summary>The prefix of a handled callback event.</summary>
    private const string EventPrefix = "evt:";

    /// <summary>How long a record is kept: the longest time to live the host allows.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromDays(30);

    /// <summary>How long a handled callback event id is remembered.</summary>
    private static readonly TimeSpan EventTimeToLive = TimeSpan.FromDays(1);

    /// <summary>The plugin wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes a new instance of the <see cref="KlarnaPaymentRecords"/> class.</summary>
    /// <param name="store">The plugin wide store.</param>
    public KlarnaPaymentRecords(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Saves a record under its session id and its order number.</summary>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when both keys are written.</returns>
    public async Task SaveAsync(KlarnaPaymentRecord record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);

        // The record by session is written first: an order key never points at a session that has no record.
        await WriteAsync(SessionKey(record.HppSessionId), JsonSerializer.Serialize(record), TimeToLive, ct);
        await WriteAsync(OrderKey(record.OrderNumber), record.HppSessionId, TimeToLive, ct);
    }

    /// <summary>Finds the record of a session.</summary>
    /// <param name="hppSessionId">The Hosted Payment Page session id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when there is none or it cannot be read.</returns>
    public async Task<KlarnaPaymentRecord?> FindBySessionAsync(string hppSessionId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hppSessionId);

        var json = await _store.GetAsync(SessionKey(hppSessionId), ct);
        if (json is null)
        {
            return null;
        }

        try
        {
            var record = JsonSerializer.Deserialize<KlarnaPaymentRecord>(json);

            // A record whose id differs from the key it was found under is not trusted.
            return record is not null && string.Equals(record.HppSessionId, hppSessionId, StringComparison.Ordinal) ? record : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Finds the record of the latest session created for an order number.</summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when there is none.</returns>
    public Task<KlarnaPaymentRecord?> FindByOrderNumberAsync(string orderNumber, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);
        return FindByOrderHashAsync(KlarnaHash.Of(orderNumber), ct);
    }

    /// <summary>
    /// Finds the record of the latest session created for an order number, given the hash of the order number, which is
    /// what the status callback address carries.
    /// </summary>
    /// <param name="orderHash">The <see cref="KlarnaHash"/> of the order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when the hash is malformed or there is no record.</returns>
    public async Task<KlarnaPaymentRecord?> FindByOrderHashAsync(string? orderHash, CancellationToken ct)
    {
        if (!KlarnaHash.IsHash(orderHash))
        {
            return null;
        }

        var sessionId = await _store.GetAsync(OrderPrefix + orderHash, ct);
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        var record = await FindBySessionAsync(sessionId, ct);
        return record is not null && string.Equals(KlarnaHash.Of(record.OrderNumber), orderHash, StringComparison.Ordinal)
            ? record
            : null;
    }

    /// <summary>
    /// Marks a callback event handled. With a store that supports it, exactly one caller gets <see langword="true"/>
    /// for an event id. With an older store two concurrent callers may both pass, which is safe, because handling an
    /// event only asks the host to read the order.
    /// </summary>
    /// <param name="eventId">The event id Klarna sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the event was not handled before.</returns>
    public async Task<bool> MarkEventOnceAsync(string eventId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);

        var key = EventPrefix + KlarnaHash.Of(eventId);
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, "1", EventTimeToLive, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, "1", ct);
        return true;
    }

    /// <summary>Forgets a handled callback event, so a retry of it is handled again.</summary>
    /// <param name="eventId">The event id Klarna sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mark is removed.</returns>
    public async Task ForgetEventAsync(string eventId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        await _store.RemoveAsync(EventPrefix + KlarnaHash.Of(eventId), ct);
    }

    /// <summary>Builds the key of a record by session.</summary>
    /// <param name="hppSessionId">The session id.</param>
    /// <returns>The key.</returns>
    private static string SessionKey(string hppSessionId)
    {
        return SessionPrefix + KlarnaHash.Of(hppSessionId);
    }

    /// <summary>Builds the key of a session id by order number.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The key.</returns>
    private static string OrderKey(string orderNumber)
    {
        return OrderPrefix + KlarnaHash.Of(orderNumber);
    }

    /// <summary>Writes a value, with an expiry when the store supports one.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="timeToLive">How long to keep it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the value is written.</returns>
    private Task WriteAsync(string key, string value, TimeSpan timeToLive, CancellationToken ct)
    {
        return _store is IPluginStoreAdvanced advanced
            ? advanced.SetAsync(key, value, timeToLive, ct)
            : _store.SetAsync(key, value, ct);
    }
}
