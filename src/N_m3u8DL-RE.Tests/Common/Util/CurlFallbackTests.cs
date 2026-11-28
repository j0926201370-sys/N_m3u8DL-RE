using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using N_m3u8DL_RE.Common.Util;

namespace N_m3u8DL_RE.Tests.Common.Util;

public class CurlFallbackTests
{
    [Theory]
    [InlineData("https://media.example", true)]
    [InlineData("http://127.0.0.1:8080", true)]
    [InlineData("http://media.example", false)]
    [InlineData("https://media.example/path", false)]
    [InlineData("https://media.example?token=x", false)]
    [InlineData("https://media.example#fragment", false)]
    [InlineData("https://user@media.example", false)]
    [InlineData("file:///C:/", false)]
    public void OriginConfigurationRequiresAnExplicitNetworkOrigin(string value, bool accepted)
    {
        Assert.Equal(accepted, CurlFallback.TryParseOrigin(value, out var origin));
        Assert.Equal(accepted, origin != null);
    }

    [Theory]
    [InlineData("https://MEDIA.example:443/index.m3u8", "GET", 403, true)]
    [InlineData("https://media.example:443/index.m3u8", "GET", 200, false)]
    [InlineData("https://media.example:443/index.m3u8", "GET", 404, false)]
    [InlineData("https://media.example:443/index.m3u8", "POST", 403, false)]
    [InlineData("https://media.example:444/index.m3u8", "GET", 403, false)]
    [InlineData("https://other.media.example/index.m3u8", "GET", 403, false)]
    [InlineData("https://media.example.evil/index.m3u8", "GET", 403, false)]
    [InlineData("https://user@media.example/index.m3u8", "GET", 403, false)]
    [InlineData("http://media.example/index.m3u8", "GET", 403, false)]
    public void RetryRequiresGetForbiddenAndExactOrigin(string target, string method, int status, bool expected)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), target);
        Assert.Equal(expected, CurlFallback.ShouldRetry(new Uri("https://media.example"), request, (HttpStatusCode)status));
        Assert.False(CurlFallback.ShouldRetry(null, request, (HttpStatusCode)status));
    }

    [Theory]
    [InlineData("bytes=10-19", 206, "bytes 10-19/100", "", 10, true)]
    [InlineData("bytes=10-19", 200, "bytes 10-19/100", "", 10, false)]
    [InlineData("bytes=10-19", 206, "bytes 11-20/100", "", 10, false)]
    [InlineData("bytes=10-19", 206, "bytes 10-19/100", "", 9, false)]
    [InlineData("bytes=10-19", 206, "bytes 10-19/100", "gzip", 10, false)]
    [InlineData("bytes=90-", 206, "bytes 90-99/100", "", 10, true)]
    [InlineData("bytes=-10", 206, "bytes 90-99/100", "", 10, true)]
    public void SegmentBodyMustMatchTheRequestedRange(string request, int status, string response,
        string encoding, int length, bool expected)
    {
        Assert.Equal(expected, CurlFallback.MatchesRange(RangeHeaderValue.Parse(request), status,
            ContentRangeHeaderValue.Parse(response), encoding, length));
    }

    [Fact]
    public async Task TransportPreservesHeadersAndRejectsCurlErrors()
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(Path.Combine(Environment.SystemDirectory, "curl.exe")))
            return;

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build();
        server.Run(async context =>
        {
            if (context.Request.Headers.Referer != "http://fixture.test/" ||
                context.Request.Headers.UserAgent != "Fixture/1.0" ||
                context.Request.Headers["X-Fixture"] != "quoted \"text\" \\ slash")
            {
                context.Response.StatusCode = 400;
                return;
            }

            switch (context.Request.Path.Value)
            {
                case "/denied":
                    context.Response.StatusCode = 403;
                    break;
                case "/redirect":
                    context.Response.Redirect("/ok");
                    break;
                case "/cross-origin":
                    context.Response.Redirect("http://localhost:1/other");
                    break;
                case "/slow":
                    await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
                    break;
                default:
                    context.Response.ContentType = "application/vnd.apple.mpegurl";
                    await context.Response.WriteAsync("#EXTM3U\n", context.RequestAborted);
                    break;
            }
        });
        await server.StartAsync(deadline.Token);
        var origin = new Uri(server.Urls.Single());

        HttpRequestMessage Request(string path)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, path));
            request.Headers.Referrer = new Uri("http://fixture.test/");
            request.Headers.UserAgent.ParseAdd("Fixture/1.0");
            request.Headers.TryAddWithoutValidation("X-Fixture", "quoted \"text\" \\ slash");
            return request;
        }

        using var success = Request("/ok");
        using var response = await CurlFallback.GetAsync(success, null, TimeSpan.FromSeconds(5), deadline.Token);
        Assert.Equal("#EXTM3U\n", await response.Content.ReadAsStringAsync(deadline.Token));

        using var redirect = Request("/redirect");
        using var redirectResponse = await CurlFallback.GetAsync(redirect, null, TimeSpan.FromSeconds(5), deadline.Token);
        Assert.Equal(HttpStatusCode.Found, redirectResponse.StatusCode);
        Assert.Equal(new Uri(origin, "/ok"), redirectResponse.Headers.Location);

        using var denied = Request("/denied");
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() =>
            CurlFallback.GetAsync(denied, null, TimeSpan.FromSeconds(5), deadline.Token));
        Assert.Contains("code 22", failure.Message);

        using var crossOrigin = Request("/cross-origin");
        var crossOriginFailure = await Assert.ThrowsAsync<HttpRequestException>(() =>
            CurlFallback.GetAsync(crossOrigin, null, TimeSpan.FromSeconds(5), deadline.Token));
        Assert.Contains("cross-origin", crossOriginFailure.Message);

        using var slow = Request("/slow");
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            CurlFallback.GetAsync(slow, null, TimeSpan.FromMilliseconds(300), deadline.Token));

        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        canceled.CancelAfter(TimeSpan.FromMilliseconds(300));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CurlFallback.GetAsync(slow, null, TimeSpan.FromSeconds(5), canceled.Token));
    }
}

