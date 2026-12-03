using System.Net;

namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>
/// Klarna answered, but not with what the call needs: a refusal, an unexpected status or a body that cannot be read.
/// The message names the operation and the status only. Klarna's own error messages are never copied, because they can
/// repeat what was sent; the error code and correlation id are kept, as they are what Klarna support asks for.
/// </summary>
public sealed class KlarnaApiException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="KlarnaApiException"/> class.</summary>
    /// <param name="operation">A short name of the call, for example <c>read order</c>.</param>
    /// <param name="status">The HTTP status Klarna answered, or <see langword="null"/> when the body was the problem.</param>
    /// <param name="errorCode">Klarna's error code, or <see langword="null"/>.</param>
    /// <param name="correlationId">Klarna's correlation id, or <see langword="null"/>.</param>
    public KlarnaApiException(string operation, HttpStatusCode? status, string? errorCode, string? correlationId)
        : base(BuildMessage(operation, status, errorCode, correlationId))
    {
        Status = status;
        ErrorCode = errorCode;
        CorrelationId = correlationId;
    }

    /// <summary>Gets the HTTP status Klarna answered, or <see langword="null"/> when the body was the problem.</summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Gets Klarna's error code, or <see langword="null"/>.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets Klarna's correlation id, or <see langword="null"/>.</summary>
    public string? CorrelationId { get; }

    /// <summary>Gets whether the failure is on Klarna's side or in between, so asking again later may succeed.</summary>
    public bool IsTransient => Status is null || (int)Status.Value >= 500 || Status == HttpStatusCode.TooManyRequests;

    /// <summary>Builds the message from values that carry no secret and no payer data.</summary>
    /// <param name="operation">The call.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <param name="errorCode">The error code, or <see langword="null"/>.</param>
    /// <param name="correlationId">The correlation id, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, HttpStatusCode? status, string? errorCode, string? correlationId)
    {
        var statusText = status is null ? "an unreadable answer" : $"status {(int)status.Value}";
        return $"Klarna {operation} failed with {statusText} (error code '{Clean(errorCode)}', correlation id '{Clean(correlationId)}').";
    }

    /// <summary>Keeps a code short and printable, so a hostile answer cannot inject text into a log line.</summary>
    /// <param name="value">The value Klarna sent.</param>
    /// <returns>The value restricted to letters, digits, <c>-</c> and <c>_</c>, at most 64 characters; <c>none</c> when empty.</returns>
    private static string Clean(string? value)
    {
        const int MaxLength = 64;
        if (string.IsNullOrEmpty(value))
        {
            return "none";
        }

        var kept = new string(value.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').Take(MaxLength).ToArray());
        return kept.Length == 0 ? "none" : kept;
    }
}
