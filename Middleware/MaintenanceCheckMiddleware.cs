using LicenseApi.Services;

namespace LicenseApi.Middleware
{
    public class MaintenanceCheckMiddleware
    {
        private readonly RequestDelegate _next;

        public MaintenanceCheckMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, ConfigurationService configService)
        {
            var path = context.Request.Path.Value?.ToLower();

            // Allow access to maintenance-related endpoints and auth
            if (path != null && (
                path.Contains("/api/maintenance") || 
                path.Contains("/api/setup") ||
                path.Contains("/api/license/login") ||
                path.Contains("/api/license/register") ||
                path.Contains("/api/license/machine-status") ||
                path.Contains("/maintenance")))
            {
                await _next(context);
                return;
            }

            // Check if maintenance mode is enabled
            var maintenanceStatus = await configService.GetMaintenanceStatus();

            if (maintenanceStatus != null && maintenanceStatus.IsEnabled)
            {
                // Check for admin bypass via roles
                var role = context.Request.Headers["X-Role"].ToString();
                
                if (role != "Super")
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "Maintenance Mode",
                        message = maintenanceStatus.Message,
                        maintenanceMode = true,
                        scheduledEnd = maintenanceStatus.ScheduledEnd
                    });
                    return;
                }
            }

            await _next(context);
        }
    }

    public static class MaintenanceCheckMiddlewareExtensions
    {
        public static IApplicationBuilder UseMaintenanceCheck(this IApplicationBuilder builder)
        {
            return builder.UseMiddleware<MaintenanceCheckMiddleware>();
        }
    }
}
