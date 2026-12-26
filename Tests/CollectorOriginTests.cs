namespace Circuit.Tests;

public class CollectorOriginTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("file:///tmp/data")]
    [InlineData("https://user@beta.example")]
    [InlineData("https://beta.example/../")]
    [InlineData("http://localhost.example")]
    [InlineData("http://192.168.0.1")]
    [InlineData("https://example.org?secret")]
    [InlineData("https://example.org#host")]
    [InlineData("https://example.org/collector")]
    [InlineData("https://example.org:0")]
    [InlineData("http://localhost:1234/path")]
    [InlineData("https://example.org///")]
    [InlineData("https://exam ple.org")]
    public void RefusesNonOriginsAndInsecurePublicUrls(string? text) =>
        Assert.False(CollectorOrigin.TryParse(text, out _));

    [Theory]
    [InlineData("http://127.0.0.1:5088")]
    [InlineData("http://[::1]:1234/")]
    [InlineData("http://localhost:1234")]
    [InlineData("https://collector.example.org")]
    [InlineData("https://collector.example.org:8000/")]
    public void AcceptsOriginsOnly(string text)
    {
        Assert.True(CollectorOrigin.TryParse(text, out var uri));
        Assert.Equal("/", uri.AbsolutePath);
    }
}
