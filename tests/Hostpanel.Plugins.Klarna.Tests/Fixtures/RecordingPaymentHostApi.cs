using Hostpanel.Sdk.Plugins.Host;

namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>A host API with the payment capability that records the gateway orders the plugin asked it to read.</summary>
public sealed class RecordingPaymentHostApi : IPluginHostPaymentApi
{
    /// <summary>Gets the gateway order ids of the requests, in the order they arrived.</summary>
    public List<string> Requested { get; } = [];

    /// <inheritdoc />
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <summary>Gets or sets how many of the next requests fail before the host takes one.</summary>
    public int FailNext { get; set; }

    /// <inheritdoc />
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        if (FailNext > 0)
        {
            FailNext--;
            throw new InvalidOperationException("The host is not available.");
        }

        Requested.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
