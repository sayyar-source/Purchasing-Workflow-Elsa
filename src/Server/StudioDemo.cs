using System.Text.Json;
using System.Threading.RateLimiting;

namespace SatinAlma;

// Demo Studio has no publishing, execution, deletion or identity administration endpoints.
internal static class StudioDemo
{
    private static readonly FixedWindowRateLimiter Login = new(new()
    {
        PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
    });

    public static async Task Filtre(HttpContext c, RequestDelegate next)
    {
        var r = c.Request;
        var path = r.Path.Value?.TrimEnd('/').ToLowerInvariant();
        if (HttpMethods.IsGet(r.Method) &&
            (path is "/elsa/api/features/installed" or "/elsa/api/workflow-definitions" ||
             path?.StartsWith("/elsa/api/descriptors/") == true ||
             path?.StartsWith("/elsa/api/workflow-definitions/by-definition-id/") == true ||
             path?.StartsWith("/elsa/api/workflow-definitions/validation/") == true))
        {
            await next(c);
            return;
        }
        if (HttpMethods.IsPost(r.Method))
        {
            if (path == "/elsa/api/identity/login")
            {
                using var lease = Login.AttemptAcquire();
                if (!lease.IsAcquired) { c.Response.StatusCode = 429; return; }
                await next(c);
                return;
            }
            if (path is "/elsa/api/identity/refresh-token" or "/elsa/api/identity/logout")
            {
                await next(c);
                return;
            }
            if (path == "/elsa/api/workflow-definitions" && r.HasJsonContentType()
                && r.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                && await IsDraft(r))
            {
                await next(c);
                return;
            }
        }
        c.Response.StatusCode = 403;
    }

    private static async Task<bool> IsDraft(HttpRequest request)
    {
        request.EnableBuffering(32768, 2097152);
        try
        {
            using var json = await JsonDocument.ParseAsync(request.Body, cancellationToken: request.HttpContext.RequestAborted);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("model", out var model)
                || model.ValueKind != JsonValueKind.Object) return false;
            foreach (var field in root.EnumerateObject())
                if (field.Name != "model" && (field.Name != "publish" ||
                    field.Value.ValueKind is not (JsonValueKind.False or JsonValueKind.Null))) return false;
            return root.EnumerateObject().Count(f => f.Name == "model") == 1 &&
                model.EnumerateObject().All(f => !f.Name.Equals("isPublished", StringComparison.OrdinalIgnoreCase)
                    || f.Value.ValueKind == JsonValueKind.False) && !request.QueryString.HasValue;
        }
        catch (Exception ex) when (ex is JsonException or IOException) { return false; }
        finally { request.Body.Position = 0; }
    }
}
