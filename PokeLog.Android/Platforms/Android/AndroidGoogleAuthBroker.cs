using PokeLog.Services;

namespace PokeLog.Android.Services;

/// <summary>
/// Android OAuth 2.0 broker: starts a local <c>127.0.0.1</c> loopback listener, opens Google sign-in
/// in Chrome Custom Tabs, and redirects back into PokéLog via <c>pokelog://oauth-done</c>.
/// </summary>
public sealed class AndroidGoogleAuthBroker : IGoogleAuthBroker
{
    internal const string ReturnDeepLink = "pokelog://oauth-done";
    private static readonly TimeSpan SignInTimeout = TimeSpan.FromMinutes(3);

    public async Task<GoogleAuthCodeResult> AuthorizeAsync(
        Func<string, Uri> buildAuthorizationUri,
        CancellationToken ct = default)
    {
        using var server = new LoopbackOAuthServer();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(SignInTimeout);

        Uri authUri = buildAuthorizationUri(server.RedirectUri);

        // Start accepting before launching Custom Tabs so fast redirects cannot race.
        var callbackTask = server.WaitForCallbackAsync(ReturnDeepLink, timeoutCts.Token);

        await MainThread.InvokeOnMainThreadAsync(() =>
            Browser.Default.OpenAsync(authUri, BrowserLaunchMode.SystemPreferred)).ConfigureAwait(false);

        return await callbackTask.ConfigureAwait(false);
    }
}
