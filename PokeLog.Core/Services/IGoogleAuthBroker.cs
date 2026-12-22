namespace PokeLog.Services;

/// <summary>
/// Authorization code returned by the platform browser OAuth callback.
/// </summary>
public sealed record GoogleAuthCodeResult(string Code, string State, string RedirectUri);

/// <summary>
/// Platform broker that opens Google's OAuth 2.0 consent page in the system browser
/// and captures the authorization code redirect.
/// </summary>
public interface IGoogleAuthBroker
{
    Task<GoogleAuthCodeResult> AuthorizeAsync(
        Func<string, Uri> buildAuthorizationUri,
        CancellationToken ct = default);
}
