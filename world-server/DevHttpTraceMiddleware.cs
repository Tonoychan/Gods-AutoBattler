using System.Diagnostics;
using System.Text;

/// <summary>Local dev: log every HTTP request/response (bodies truncated; Bearer tokens redacted).</summary>
sealed class DevHttpTraceMiddleware(RequestDelegate next, ILogger<DevHttpTraceMiddleware> log, IConfiguration config)
{
    const int MaxLoggedChars = 16_384;

    readonly bool _logHealth = config.GetValue("DevHttpTraceIncludeHealth", false);

    public async Task InvokeAsync(HttpContext context)
    {
        var req = context.Request;
        if (!_logHealth && string.Equals(req.Path.Value, "/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var sw = Stopwatch.StartNew();
        string reqBody = await ReadRequestBodyAsync(req);

        var originalBody = context.Response.Body;
        await using var capture = new MemoryStream();
        context.Response.Body = capture;

        try
        {
            await next(context);
        }
        finally
        {
            sw.Stop();
            capture.Position = 0;
            string respBody = await new StreamReader(capture, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true)
                .ReadToEndAsync();
            capture.Position = 0;
            await capture.CopyToAsync(originalBody);
            context.Response.Body = originalBody;

            string auth = req.Headers.Authorization.ToString();
            if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                auth = "Bearer [redacted]";

            string? player = context.User?.FindFirst("sub")?.Value;
            log.LogInformation(
                "── {Method} {Path}{Query} → {Status} ({Ms}ms) player={Player}\n  Authorization: {Auth}\n  Request: {RequestBody}\n  Response: {ResponseBody}",
                req.Method,
                req.Path,
                req.QueryString,
                context.Response.StatusCode,
                sw.ElapsedMilliseconds,
                player ?? "(anonymous)",
                string.IsNullOrEmpty(auth) ? "(none)" : auth,
                Truncate(reqBody),
                Truncate(respBody));
        }
    }

    static async Task<string> ReadRequestBodyAsync(HttpRequest req)
    {
        if (req.ContentLength is 0 or null) return "";
        if (!req.Body.CanRead) return "";
        req.EnableBuffering();
        req.Body.Position = 0;
        using var reader = new StreamReader(req.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        string text = await reader.ReadToEndAsync();
        req.Body.Position = 0;
        return text;
    }

    static string Truncate(string s)
    {
        if (string.IsNullOrEmpty(s)) return "(empty)";
        if (s.Length <= MaxLoggedChars) return s;
        return s[..MaxLoggedChars] + $"... (+{s.Length - MaxLoggedChars} chars)";
    }
}