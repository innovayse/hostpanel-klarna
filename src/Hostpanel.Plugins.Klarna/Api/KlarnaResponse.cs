using System.Net;

namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>What one Klarna call answered: the status, the bounded body and the one header this plugin reads.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body, read within the size limit; empty when there is none.</param>
/// <param name="RefundId">The <c>Refund-Id</c> header of a created refund, or <see langword="null"/>.</param>
internal sealed record KlarnaResponse(HttpStatusCode Status, byte[] Body, string? RefundId)
{
    /// <summary>Gets whether the status is a success (2xx).</summary>
    public bool IsSuccess => (int)Status is >= 200 and <= 299;
}
