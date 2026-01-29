using LicenseApi.Services;
using LicenseApi.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddControllers();
builder.Services.AddScoped<LicenseService>();
builder.Services.AddScoped<JobService>();
builder.Services.AddSignalR();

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

app.MapControllers();
app.MapHub<NotificationHub>("/notificationHub");

app.Run();
