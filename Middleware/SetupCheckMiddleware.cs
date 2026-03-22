using LicenseApi.Services;

namespace LicenseApi.Middleware
{
    public class SetupCheckMiddleware
    {
        private readonly RequestDelegate _next;

        public SetupCheckMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, ConfigurationService configService)
        {
            var path = context.Request.Path.Value?.ToLower();

            // Allow access to setup-related endpoints
            if (path != null && (path.Contains("/api/setup") || path.Contains("/setup")))
            {
                await _next(context);
                return;
            }

            // Check if setup is completed
            var setupCompleted = await configService.IsSetupCompleted();

            if (!setupCompleted)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Setup Required",
                    message = "The system has not been configured yet. Please complete the setup wizard.",
                    setupRequired = true
                });
                return;
            }

            await _next(context);
        }
    }

    public static class SetupCheckMiddlewareExtensions
    {
        public static IApplicationBuilder UseSetupCheck(this IApplicationBuilder builder)
        {
            return builder.UseMiddleware<SetupCheckMiddleware>();
        }
    }
}
