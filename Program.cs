using LicenseApi.Services;
using LicenseApi.Hubs;
using LicenseApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddControllers();
builder.Services.AddScoped<LicenseService>();
builder.Services.AddScoped<JobService>();
builder.Services.AddScoped<RosterService>();
builder.Services.AddScoped<WardService>();
builder.Services.AddScoped<AssetService>();
builder.Services.AddScoped<EmergencyService>();
builder.Services.AddScoped<MachineRegistrationService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<ConfigurationService>();
builder.Services.AddSingleton<DatabaseBackupService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DatabaseBackupService>());
builder.Services.AddSignalR();
builder.Services.AddHostedService<JobStatusBackgroundService>();

// Add CORS - SignalR requires a specific origin when using AllowCredentials
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowVueApp",
        policy => policy.SetIsOriginAllowed(_ => true) // Allow any origin but allow credentials
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials());
});

var app = builder.Build();

app.UseRouting();

// Use CORS
app.UseCors("AllowVueApp");

// Add Setup and Maintenance checks
app.UseSetupCheck();
app.UseMaintenanceCheck();

app.MapControllers();
app.MapHub<NotificationHub>("/notificationHub");

// Initialize database components only if configured
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrEmpty(connectionString) && !connectionString.Contains("TO_BE_CONFIGURED"))
{
    try 
    {
        using (var scope = app.Services.CreateScope())
        {
            var machineRegService = scope.ServiceProvider.GetRequiredService<MachineRegistrationService>();
            await machineRegService.EnsureTableExistsAsync();

            var auditLogService = scope.ServiceProvider.GetRequiredService<AuditLogService>();
            await auditLogService.EnsureTableExistsAsync();

            // Initialize License/Department system
            using var conn = new MySql.Data.MySqlClient.MySqlConnection(connectionString);
            await conn.OpenAsync();
            await LicenseService.ReconstructDepartmentRegistryAsync(conn);
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Startup] Database initialization skipped or failed: {ex.Message}");
    }
}
else 
{
    Console.WriteLine("[Startup] System is not yet configured. Database initialization skipped.");
}

app.Run();
