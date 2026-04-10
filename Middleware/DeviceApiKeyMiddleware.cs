using IotPlatform.Api.Services;

namespace IotPlatform.Api.Middleware;

/// <summary>
/// Validates "X-Api-Key: {key}" on requests to /api/data/ingest*.
/// Sets HttpContext.Items["ValidatedDeviceAuthKey"] so the controller can
/// reference the resolved key without a second DB call.
/// </summary>
public class DeviceApiKeyMiddleware
{
    private readonly RequestDelegate _next;

    // Paths that require device API key authentication
    private static readonly string[] ProtectedPrefixes =
        ["/api/data/ingest"];

    public DeviceApiKeyMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx, IDeviceAuthKeyService keyService)
    {
        var path = ctx.Request.Path.Value ?? "";

        bool isProtected = ProtectedPrefixes.Any(p =>
            path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        if (!isProtected)
        {
            await _next(ctx);
            return;
        }

        // Accept key from header OR query-string (some embedded devices can't set headers)
        var rawKey = ctx.Request.Headers["X-Api-Key"].FirstOrDefault()
                  ?? ctx.Request.Query["apiKey"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "Missing API key. Provide X-Api-Key header or ?apiKey= query parameter."
            });
            return;
        }

        var validatedKey = await keyService.ValidateKeyAsync(rawKey);

        if (validatedKey == null)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "Invalid or revoked API key."
            });
            return;
        }

        if (!validatedKey.Device.IsActive)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "Device is disabled. Contact your administrator."
            });
            return;
        }

        // Pass the resolved key to the controller
        ctx.Items["ValidatedDeviceAuthKey"] = validatedKey;

        await _next(ctx);
    }
}

// Extension method for clean registration in Program.cs
public static class DeviceApiKeyMiddlewareExtensions
{
    public static IApplicationBuilder UseDeviceApiKeyAuth(this IApplicationBuilder app)
        => app.UseMiddleware<DeviceApiKeyMiddleware>();
}
