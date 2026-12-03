namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>A created Hosted Payment Page session whose id and redirect address have been checked.</summary>
/// <param name="SessionId">The Hosted Payment Page session id.</param>
/// <param name="RedirectUrl">The absolute <c>https</c> address the payer is sent to.</param>
internal sealed record KlarnaHostedPage(string SessionId, string RedirectUrl);
