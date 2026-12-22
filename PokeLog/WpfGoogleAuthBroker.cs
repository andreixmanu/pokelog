using System.Diagnostics;
using PokeLog.Services;

namespace PokeLog.Desktop.Services;

/// <summary>
/// Windows OAuth 2.0 broker: starts a loopback listener on <c>127.0.0.1</c> and launches the default browser.
/// </summary>
public sealed class WpfGoogleAuthBroker : IGoogleAuthBroker
{
    private static readonly TimeSpan SignInTimeout = TimeSpan.FromMinutes(3);

    public async Task<GoogleAuthCodeResult> AuthorizeAsync(
        Func<string, Uri> buildAuthorizationUri,
        CancellationToken ct = default)
    {
        using var server = new LoopbackOAuthServer();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(SignInTimeout);

        Uri authUri = buildAuthorizationUri(server.RedirectUri);
        Process.Start(new ProcessStartInfo(authUri.AbsoluteUri)
        {
            UseShellExecute = true,
        });

        return await server.WaitForCallbackAsync(returnAppDeepLink: null, timeoutCts.Token).ConfigureAwait(false);
    }
}
