namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>
/// Klarna answer bodies with the members and values of the Klarna API references: <c>merchant_session</c> of the
/// Klarna Payments API, <c>SessionCreationResponseV1</c> and <c>SessionResponseV1</c> of the Hosted Payment Page API,
/// <c>Order</c> and <c>ErrorMessageDto</c> of the Order Management API, and the status callback body of the HPP status
/// callback guide. Ids are sample values in the shape the references show.
/// </summary>
public static class KlarnaReplies
{
    /// <summary>The Klarna Payments session id the replies use.</summary>
    public const string PaymentSessionId = "068df369-13a7-4d47-a564-62f8408bb760";

    /// <summary>The Hosted Payment Page session id the replies use.</summary>
    public const string HppSessionId = "8f2c4a5e-1f3b-4c7d-9e2a-6b5d4c3b2a10";

    /// <summary>The Klarna order id the replies use.</summary>
    public const string OrderId = "f3392f8b-6116-4073-ab96-e330819e2c07";

    /// <summary>The order number the tests pay.</summary>
    public const string OrderNumber = "INV-1001-A1";

    /// <summary>The amount the tests pay, in minor units.</summary>
    public const long Amount = 12_500;

    /// <summary>The redirect address of the created page.</summary>
    public const string RedirectUrl = "https://pay.playground.klarna.com/eu/hpp/payments/8f2c4a5e";

    /// <summary>The answer of <c>POST /payments/v1/sessions</c>.</summary>
    public static string PaymentSessionCreated =>
        $$"""
        {
          "session_id": "{{PaymentSessionId}}",
          "client_token": "eyJhbGciOiJSUzI1NiJ9.sample",
          "payment_method_categories": [
            { "identifier": "klarna", "name": "Pay with Klarna", "asset_urls": { "descriptive": "https://x.klarnacdn.net/d.svg", "standard": "https://x.klarnacdn.net/s.svg" } }
          ]
        }
        """;

    /// <summary>The answer of <c>POST /hpp/v1/sessions</c>.</summary>
    public static string HppSessionCreated =>
        $$"""
        {
          "session_id": "{{HppSessionId}}",
          "redirect_url": "{{RedirectUrl}}",
          "session_url": "https://api.playground.klarna.com/hpp/v1/sessions/{{HppSessionId}}",
          "distribution_url": "https://api.playground.klarna.com/hpp/v1/sessions/{{HppSessionId}}/distribution",
          "qr_code_url": "https://pay.playground.klarna.com/eu/hpp/payments/8f2c4a5e/qr",
          "expires_at": "2026-12-04T10:00:00Z"
        }
        """;

    /// <summary>An answer of <c>GET /hpp/v1/sessions/{id}</c> in a status other than completed.</summary>
    /// <param name="status">The session status.</param>
    /// <returns>The body.</returns>
    public static string HppSession(string status) =>
        $$"""
        {
          "session_id": "{{HppSessionId}}",
          "status": "{{status}}",
          "updated_at": "2026-12-02T10:05:00Z",
          "expires_at": "2026-12-04T10:00:00Z"
        }
        """;

    /// <summary>An answer of <c>GET /hpp/v1/sessions/{id}</c> for a completed session in <c>CAPTURE_ORDER</c> mode.</summary>
    public static string HppSessionCompleted =>
        $$"""
        {
          "session_id": "{{HppSessionId}}",
          "status": "COMPLETED",
          "order_id": "{{OrderId}}",
          "klarna_reference": "K4MADNY-1",
          "updated_at": "2026-12-02T10:06:00Z",
          "expires_at": "2026-12-04T10:00:00Z"
        }
        """;

    /// <summary>An answer of <c>GET /ordermanagement/v1/orders/{id}</c>.</summary>
    /// <param name="status">The order status.</param>
    /// <param name="fraudStatus">The fraud status.</param>
    /// <param name="amount">The order and captured amount.</param>
    /// <param name="currency">The purchase currency.</param>
    /// <param name="reference">The <c>merchant_reference1</c>.</param>
    /// <param name="refundedAmount">The refunded total.</param>
    /// <param name="refundsJson">The JSON array of refunds.</param>
    /// <returns>The body.</returns>
    public static string Order(
        string status = "CAPTURED",
        string fraudStatus = "ACCEPTED",
        long amount = Amount,
        string currency = "SEK",
        string reference = OrderNumber,
        long refundedAmount = 0,
        string refundsJson = "[]") =>
        $$"""
        {
          "order_id": "{{OrderId}}",
          "status": "{{status}}",
          "fraud_status": "{{fraudStatus}}",
          "order_amount": {{amount}},
          "original_order_amount": {{amount}},
          "captured_amount": {{(status is "CAPTURED" or "CLOSED" ? amount : 0)}},
          "refunded_amount": {{refundedAmount}},
          "remaining_authorized_amount": 0,
          "purchase_currency": "{{currency}}",
          "purchase_country": "SE",
          "locale": "en-SE",
          "merchant_reference1": "{{reference}}",
          "klarna_reference": "K4MADNY-1",
          "refunds": {{refundsJson}}
        }
        """;

    /// <summary>An <c>ErrorMessageDto</c> body.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The body.</returns>
    public static string Error(string code) =>
        $$"""
        {
          "error_code": "{{code}}",
          "error_messages": [ "A message that must never be copied into a log." ],
          "correlation_id": "6a9b1cb1-73a3-4936-a030-481ba4bb203b"
        }
        """;

    /// <summary>A status callback body.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="sessionId">The session id in the body.</param>
    /// <returns>The body.</returns>
    public static string StatusCallback(string eventId, string sessionId = HppSessionId) =>
        $$"""
        {
          "event_id": "{{eventId}}",
          "session": {
            "session_id": "{{sessionId}}",
            "status": "COMPLETED",
            "order_id": "{{OrderId}}",
            "klarna_reference": "K4MADNY-1",
            "updated_at": "2026-12-02T10:06:00Z",
            "expires_at": "2026-12-04T10:00:00Z"
          }
        }
        """;
}
