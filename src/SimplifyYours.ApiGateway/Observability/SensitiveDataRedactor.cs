using Microsoft.AspNetCore.WebUtilities;

namespace SimplifyYours.ApiGateway.Observability;

internal static class SensitiveDataRedactor
{
    internal const string Placeholder = "***REDACTED***";

    private static readonly HashSet<string> SensitiveHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Proxy-Authorization",
        "Cookie",
        "Set-Cookie",
        "X-Api-Key",
        "X-Api-Token"
    };

    private static readonly HashSet<string> SensitiveQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "code",
        "token",
        "access_token",
        "id_token",
        "refresh_token",
        "client_secret",
        "code_challenge",
        "password",
        "state"
    };

    internal static bool IsSensitiveHeader(string headerName) =>
        SensitiveHeaders.Contains(headerName);

    internal static string RedactHeaderValue(string headerName, string value) =>
        IsSensitiveHeader(headerName) ? Placeholder : value;

    internal static string RedactQueryString(string? queryString)
    {
        if (string.IsNullOrEmpty(queryString))
            return string.Empty;

        var parsed = QueryHelpers.ParseQuery(queryString.TrimStart('?'));
        var redacted = parsed.ToDictionary(
            kvp => kvp.Key,
            kvp => SensitiveQueryKeys.Contains(kvp.Key)
                ? Placeholder
                : kvp.Value.ToString());

        return QueryString.Create(redacted.Select(kvp =>
            new KeyValuePair<string, string?>(kvp.Key, kvp.Value))).ToString();
    }
}
