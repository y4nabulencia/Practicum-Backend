using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using LicenseApi.Services;

namespace LicenseApi.Services
{
    public class JobStatusBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<JobStatusBackgroundService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromHours(1);

        public JobStatusBackgroundService(IServiceProvider serviceProvider, ILogger<JobStatusBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("JobStatusBackgroundService is starting.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var configService = scope.ServiceProvider.GetRequiredService<ConfigurationService>();
                        if (!await configService.IsSetupCompleted())
                        {
                            _logger.LogInformation("System not configured. Skipping job status sync.");
                            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                            continue;
                        }

                        _logger.LogInformation("JobStatusBackgroundService is scanning for status updates.");
                        var jobService = scope.ServiceProvider.GetRequiredService<JobService>();
                        await jobService.SyncJobStatusesAsync();
                    }
                    _logger.LogInformation("JobStatusBackgroundService sync completed successfully.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while syncing job statuses in background.");
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }

            _logger.LogInformation("JobStatusBackgroundService is stopping.");
        }
    }
}
