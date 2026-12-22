using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PokeLog.Services;

/// <summary>Minimal loopback listener on <c>http://127.0.0.1:&lt;port&gt;/</c> for Google OAuth 2.0 PKCE redirects.</summary>
public sealed class LoopbackOAuthServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public string RedirectUri { get; }

    public LoopbackOAuthServer()
    {
        _listener.Start();
        RedirectUri = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
    }

    public async Task<GoogleAuthCodeResult> WaitForCallbackAsync(string? returnAppDeepLink = null, CancellationToken ct = default)
    {
        using var _ = ct.Register(Dispose);

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false); }
            catch (Exception) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }

            using (client)
            using (var stream = client.GetStream())
            using (var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true))
            {
                string? requestLine = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(requestLine)) continue;

                string[] parts = requestLine.Split(' ');
                if (parts.Length < 2) continue;

                int q = parts[1].IndexOf('?');
                string path = q >= 0 ? parts[1][..q] : parts[1];
                if (path is not ("/" or "/callback"))
                {
                    await WriteHtmlAsync(stream, "404 Not Found", "Not Found", ct).ConfigureAwait(false);
                    continue;
                }

                var query = ParseQuery(q >= 0 ? parts[1][(q + 1)..] : string.Empty);
                if (query.TryGetValue("error", out string? err) && !string.IsNullOrWhiteSpace(err))
                {
                    string desc = query.TryGetValue("error_description", out string? d) && !string.IsNullOrWhiteSpace(d) ? d : err;
                    await WriteHtmlAsync(stream, "200 OK", Html("Sign-in cancelled", desc, returnAppDeepLink), ct).ConfigureAwait(false);
                    throw new InvalidOperationException($"Google sign-in failed: {desc}");
                }

                if (!query.TryGetValue("code", out string? code) || string.IsNullOrWhiteSpace(code))
                {
                    await WriteHtmlAsync(stream, "400 Bad Request", Html("Missing code", "Please try signing in again.", returnAppDeepLink), ct).ConfigureAwait(false);
                    continue;
                }

                await WriteHtmlAsync(stream, "200 OK", Html("Signed in to PokéLog", "You can close this tab and return to PokéLog.", returnAppDeepLink), ct).ConfigureAwait(false);
                return new GoogleAuthCodeResult(code, query.GetValueOrDefault("state", string.Empty), RedirectUri);
            }
        }
    }

    private static async Task WriteHtmlAsync(NetworkStream stream, string status, string body, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body);
        byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(head, ct).ConfigureAwait(false);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static Dictionary<string, string> ParseQuery(string query) =>
        query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .ToDictionary(
                kv => Uri.UnescapeDataString(kv[0].Replace('+', ' ')),
                kv => kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : string.Empty,
                StringComparer.Ordinal);

    private static string Html(string title, string msg, string? deepLink)
    {
        string redirect = string.IsNullOrWhiteSpace(deepLink) ? "" : $"<meta http-equiv=\"refresh\" content=\"0;url={WebUtility.HtmlEncode(deepLink)}\">";
        string link = string.IsNullOrWhiteSpace(deepLink) ? "" : $"<p><a href=\"{WebUtility.HtmlEncode(deepLink)}\" style=\"color:#F5B041\">Return to PokéLog</a></p>";
        return $"<!DOCTYPE html><html><head><meta charset=\"utf-8\">{redirect}<title>{WebUtility.HtmlEncode(title)}</title></head>" +
               $"<body style=\"background:#0E1116;color:#F0F4F8;font-family:sans-serif;text-align:center;padding:40px\">" +
               $"<h2 style=\"color:#F5B041\">{WebUtility.HtmlEncode(title)}</h2><p>{WebUtility.HtmlEncode(msg)}</p>{link}</body></html>";
    }

    public void Dispose()
    {
        try { _listener.Stop(); } catch { }
    }
}
