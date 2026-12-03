namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// The status values of a Hosted Payment Page session, from the <c>SessionResponseV1.status</c> enum of the HPP API and
/// the status callback documentation (which adds <c>TIMEOUT</c>).
/// </summary>
internal static class KlarnaHppStatus
{
    /// <summary>The session was created and the payer has not opened it yet.</summary>
    public const string Waiting = "WAITING";

    /// <summary>The payer pressed back.</summary>
    public const string Back = "BACK";

    /// <summary>The payer is on the page.</summary>
    public const string InProgress = "IN_PROGRESS";

    /// <summary>The payer is going through a manual identification check.</summary>
    public const string ManualIdCheck = "MANUAL_ID_CHECK";

    /// <summary>The payment finished; with <c>CAPTURE_ORDER</c> the order is placed and captured.</summary>
    public const string Completed = "COMPLETED";

    /// <summary>The payer cancelled.</summary>
    public const string Cancelled = "CANCELLED";

    /// <summary>The payment failed.</summary>
    public const string Failed = "FAILED";

    /// <summary>The merchant disabled the session.</summary>
    public const string Disabled = "DISABLED";

    /// <summary>The session ended in an error.</summary>
    public const string Error = "ERROR";

    /// <summary>The session expired.</summary>
    public const string Timeout = "TIMEOUT";
}
