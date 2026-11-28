using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace N_m3u8DL_RE.Common.Util;

public static class CurlFallback
{
    private const long MaxBodyBytes = 32 * 1024 * 1024;
    private const string ResponseMetadata =
        "%{stderr}%{response_code}\n%{content_type}\n%header{location}\n%header{content-range}\n%header{content-encoding}\n";

    public static bool TryParseOrigin(string value, out Uri? origin)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out origin) &&
            (origin.Scheme == "https" || (origin.Scheme == "http" && origin.IsLoopback)) &&
            origin.AbsolutePath == "/" && origin.Query.Length == 0 && origin.Fragment.Length == 0 &&
            origin.UserInfo.Length == 0)
            return true;

        origin = null;
        return false;
    }

    internal static bool IsSameOrigin(Uri origin, Uri target) =>
        origin.Scheme == target.Scheme && origin.IdnHost.Equals(target.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        origin.Port == target.Port && target.UserInfo.Length == 0;

    internal static bool ShouldRetry(Uri? origin, HttpRequestMessage request, HttpStatusCode status) =>
        origin != null && request.Method == HttpMethod.Get && status == HttpStatusCode.Forbidden &&
        request.RequestUri is { IsAbsoluteUri: true } target && IsSameOrigin(origin, target);

    internal static async Task<HttpResponseMessage> GetAsync(HttpRequestMessage request, string? cookieHeader,
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var maxTime = TimeSpan.FromSeconds(30);
        var budget = timeout != Timeout.InfiniteTimeSpan && timeout < maxTime ? timeout : maxTime;
        deadline.CancelAfter(budget);
        var token = deadline.Token;

        var uri = request.RequestUri!;
        using var config = new StringWriter(CultureInfo.InvariantCulture);
        WriteOption(config, "url", uri.AbsoluteUri);
        foreach (var header in request.Headers.NonValidated)
        {
            foreach (var value in header.Value)
                WriteOption(config, "header", value.Length == 0 ? $"{header.Key};" : $"{header.Key}: {value}");
        }
        if (!string.IsNullOrEmpty(cookieHeader))
            WriteOption(config, "header", $"Cookie: {cookieHeader}");

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "curl.exe") : "curl",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
            },
        };
        foreach (var argument in new[] { "-q", "--silent", "--globoff", "--fail", "--compressed", "--noproxy", "*",
                     "--proto", "=http,https", "--max-time", budget.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                     "--max-filesize", MaxBodyBytes.ToString(CultureInfo.InvariantCulture),
                     "--write-out", ResponseMetadata, "--config", "-" })
            process.StartInfo.ArgumentList.Add(argument);

        FileStream? body = new FileStream(Path.GetTempFileName(), FileMode.Open, FileAccess.ReadWrite, FileShare.None,
            16 * 1024, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        Task<string>? metadata = null;
        try
        {
            process.Start();
            metadata = process.StandardError.ReadToEndAsync();
            await SendConfigAsync(process, config.ToString(), token);
            await CopyBodyAsync(process.StandardOutput.BaseStream, body, token);
            await process.WaitForExitAsync(token);
            var details = (await metadata).Split('\n', StringSplitOptions.TrimEntries);
            if (process.ExitCode != 0)
                throw new HttpRequestException($"curl exited with code {process.ExitCode}.");

            body.Position = 0;
            var response = CreateResponse(request, details, body);
            body = null;
            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("curl exceeded its response timeout.");
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException)
        {
            throw new HttpRequestException("curl could not start or transfer its response.", ex);
        }
        finally
        {
            if (body != null)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                {
                    // The process may have already exited or failed to start.
                }
                await body.DisposeAsync();
                if (metadata != null)
                {
                    try { await metadata; }
                    catch (IOException) { }
                }
            }
        }
    }

    private static void WriteOption(TextWriter config, string option, string value)
    {
        if (value.Any(character => char.IsControl(character) && character != '\t'))
            throw new HttpRequestException("curl cannot send a header containing control characters.");
        var escaped = value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        config.WriteLine($"{option} = \"{escaped}\"");
    }

    private static async Task SendConfigAsync(Process process, string config, CancellationToken token)
    {
        using var input = process.StandardInput;
        await input.WriteAsync(config.AsMemory(), token);
        await input.FlushAsync(token);
    }

    private static async Task CopyBodyAsync(Stream input, Stream output, CancellationToken token)
    {
        var buffer = new byte[16 * 1024];
        int bytes;
        while ((bytes = await input.ReadAsync(buffer, token)) > 0)
        {
            if (output.Length + bytes > MaxBodyBytes)
                throw new HttpRequestException("curl response exceeded the 32 MiB limit.");
            await output.WriteAsync(buffer.AsMemory(0, bytes), token);
        }
    }

    private static HttpResponseMessage CreateResponse(HttpRequestMessage request, string[] details, FileStream body)
    {
        if (details.Length < 6 || !int.TryParse(details[0], CultureInfo.InvariantCulture, out var status))
            throw new HttpRequestException("curl returned invalid response metadata.");

        Uri? redirect = null;
        if (status is 301 or 302 or 303 or 307 or 308)
        {
            if (details[2].Length == 0 || !Uri.TryCreate(request.RequestUri, details[2], out redirect) ||
                !IsSameOrigin(request.RequestUri!, redirect))
                throw new HttpRequestException("curl returned a missing or cross-origin redirect.");
        }
        else if (status is < 200 or >= 300)
        {
            throw new HttpRequestException($"curl returned HTTP {status}.");
        }

        ContentRangeHeaderValue.TryParse(details[3], out var contentRange);
        if (redirect == null && request.Headers.Range is { } range &&
            !MatchesRange(range, status, contentRange, details[4], body.Length))
            throw new HttpRequestException("curl returned an unexpected byte range.");

        var response = new HttpResponseMessage((HttpStatusCode)status)
        {
            RequestMessage = request,
            Content = new StreamContent(body),
        };
        response.Headers.Location = redirect;
        response.Content.Headers.ContentLength = body.Length;
        if (MediaTypeHeaderValue.TryParse(details[1], out var contentType))
            response.Content.Headers.ContentType = contentType;
        response.Content.Headers.ContentRange = contentRange;
        return response;
    }

    internal static bool MatchesRange(RangeHeaderValue range, int status, ContentRangeHeaderValue? returned,
        string encoding, long bytes)
    {
        if (range.Ranges.Count != 1 || range.Unit != "bytes" || status != 206 ||
            returned?.Unit != "bytes" || returned.From is not long first || returned.To is not long last ||
            last < first || last - first != bytes - 1 ||
            (encoding.Length != 0 && !encoding.Equals("identity", StringComparison.OrdinalIgnoreCase)))
            return false;

        var requested = range.Ranges.Single();
        if (requested.From is long start)
            return first == start && (requested.To is long end ? last == end : returned.Length - 1 == last);

        return requested.To is long suffix && returned.Length is long length &&
               last == length - 1 && first == Math.Max(0, length - suffix);
    }
}

