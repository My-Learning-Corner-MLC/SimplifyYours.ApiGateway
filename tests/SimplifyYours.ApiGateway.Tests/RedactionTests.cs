using SimplifyYours.ApiGateway.Observability;

namespace SimplifyYours.ApiGateway.Tests;

public class RedactionTests
{
    // ── Header redaction ──────────────────────────────────────────────────

    [Theory]
    [InlineData("Authorization", "Bearer abc123")]
    [InlineData("Cookie", "session=xyz")]
    [InlineData("X-Api-Key", "secret-key")]
    [InlineData("X-Api-Token", "secret-token")]
    [InlineData("Proxy-Authorization", "Basic dXNlcjpwYXNz")]
    [InlineData("Set-Cookie", "id=abc; HttpOnly")]
    public void RedactHeaderValue_SensitiveHeader_ReturnsPlaceholder(string header, string value)
    {
        var result = SensitiveDataRedactor.RedactHeaderValue(header, value);
        Assert.Equal(SensitiveDataRedactor.Placeholder, result);
    }

    [Theory]
    [InlineData("Content-Type", "application/json")]
    [InlineData("Accept", "text/html")]
    [InlineData("X-Correlation-Id", "abc123")]
    public void RedactHeaderValue_NonSensitiveHeader_ReturnsOriginalValue(string header, string value)
    {
        var result = SensitiveDataRedactor.RedactHeaderValue(header, value);
        Assert.Equal(value, result);
    }

    [Theory]
    [InlineData("authorization")]
    [InlineData("AUTHORIZATION")]
    [InlineData("Authorization")]
    public void IsSensitiveHeader_CaseInsensitive(string header)
    {
        Assert.True(SensitiveDataRedactor.IsSensitiveHeader(header));
    }

    // ── Query string redaction ────────────────────────────────────────────

    [Theory]
    [InlineData("?code=SECRET_AUTH_CODE")]
    [InlineData("?token=bearer-token-value")]
    [InlineData("?access_token=my-access-token")]
    [InlineData("?id_token=my-id-token")]
    [InlineData("?refresh_token=my-refresh-token")]
    [InlineData("?client_secret=my-client-secret")]
    [InlineData("?code_challenge=my-challenge")]
    [InlineData("?password=supersecret")]
    [InlineData("?state=random-state-value")]
    public void RedactQueryString_SensitiveParam_IsRedacted(string queryString)
    {
        var result = SensitiveDataRedactor.RedactQueryString(queryString);
        Assert.Contains(SensitiveDataRedactor.Placeholder, result);
        Assert.DoesNotContain("SECRET", result);
    }

    [Fact]
    public void RedactQueryString_NonSensitiveParams_ArePreserved()
    {
        var result = SensitiveDataRedactor.RedactQueryString("?page=1&sort=asc&filter=active");
        Assert.Contains("page=1", result);
        Assert.Contains("sort=asc", result);
        Assert.Contains("filter=active", result);
    }

    [Fact]
    public void RedactQueryString_MixedParams_RedactsSensitivePreservesRest()
    {
        var result = SensitiveDataRedactor.RedactQueryString("?page=2&code=SECRET&sort=desc");
        Assert.Contains("page=2", result);
        Assert.Contains("sort=desc", result);
        Assert.Contains(SensitiveDataRedactor.Placeholder, result);
        Assert.DoesNotContain("SECRET", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void RedactQueryString_NullOrEmpty_ReturnsEmpty(string? queryString)
    {
        var result = SensitiveDataRedactor.RedactQueryString(queryString);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RedactQueryString_NoQueryString_ReturnsEmpty()
    {
        var result = SensitiveDataRedactor.RedactQueryString("?");
        Assert.True(result == string.Empty || result == "?");
    }
}
