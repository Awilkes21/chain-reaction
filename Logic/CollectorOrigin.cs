using System.Net;

namespace Circuit;

// Packaging, the desktop sender and Lab must agree on the exact destination.
// No credentials, path, query or fragment can be carried in the configured URL.
public static class CollectorOrigin
{
    public static bool TryParse(string? text, out Uri origin)
    {
        origin = null!;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 300 ||
            !Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") ||
            uri.UserInfo.Length != 0 || uri.Port == 0 ||
            uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6) ||
            text.Any(c => !char.IsAscii(c) || char.IsWhiteSpace(c) || char.IsControl(c)) ||
            text.IndexOfAny(['@', '?', '#', '%', '\\']) >= 0) return false;

        var authority = text[(uri.Scheme.Length + 3)..];
        if (authority.EndsWith('/')) authority = authority[..^1];
        if (authority.Contains('/')) return false;
        if (uri.Scheme == "http" && uri.Host != "localhost" &&
            !(IPAddress.TryParse(uri.Host, out var address) && IPAddress.IsLoopback(address))) return false;

        origin = uri;
        return true;
    }
}
